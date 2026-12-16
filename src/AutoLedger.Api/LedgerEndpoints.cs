using System.Security.Claims;
using System.Threading.RateLimiting;
using AutoLedger;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AutoLedger;

internal static class LedgerEndpoints
{
    public static void Map(WebApplication app)
    {
        var api = app.MapGroup("/api/v1");
        api.AddEndpointFilter(async (invocation, next) =>
        {
            var ctx = invocation.HttpContext;
            if (HttpMethods.IsPost(ctx.Request.Method))
            {
                if (ctx.Request.Headers.TryGetValue("Origin", out var header) &&
                    (!Uri.TryCreate(header.ToString(), UriKind.Absolute, out var origin) ||
                     !string.Equals(origin.GetLeftPart(UriPartial.Authority), $"{ctx.Request.Scheme}://{ctx.Request.Host}", StringComparison.OrdinalIgnoreCase)))
                {
                    return LedgerProblem.Create(403, "origin_forbidden", detail: "Use the application's own origin for this operation.");
                }
                await ctx.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(ctx);
            }
            return await next(invocation);
        });
        MapSession(api, app.Environment);
        MapLedger(api);
    }

    private static void MapSession(RouteGroupBuilder api, IWebHostEnvironment environment)
    {
        static object Session(HttpContext ctx, IAntiforgery csrf) => new
        {
            Authenticated = ctx.User.Identity?.IsAuthenticated == true,
            UserName = ctx.User.Identity?.Name, Role = ctx.User.FindFirstValue(ClaimTypes.Role),
            CsrfToken = csrf.GetAndStoreTokens(ctx).RequestToken
        };
        api.MapGet("/session", Session);
        api.MapPost("/login", async (LoginInput input, HttpContext ctx, LedgerDb db, IPasswordHasher<Member> hasher,
            IAntiforgery csrf, CancellationToken ct) =>
        {
            var name = input.UserName?.Trim().ToLowerInvariant();
            if (name is null || input.Password is not { Length: > 0 and <= 256 })
            {
                return LedgerProblem.Create(401, "invalid_credentials");
            }
            var member = await db.Members.AsNoTracking().SingleOrDefaultAsync(m => m.UserName == name, ct);
            if (member is null || (!environment.IsDevelopment() && member.TenantId is "demo" or "demo-other") ||
                hasher.VerifyHashedPassword(member, member.PasswordHash, input.Password) == PasswordVerificationResult.Failed)
            {
                return LedgerProblem.Create(401, "invalid_credentials");
            }
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, member.UserName),
                new Claim(ClaimTypes.Name, member.UserName), new Claim("tenant", member.TenantId),
                new Claim(ClaimTypes.Role, member.Role)], "ledger");
            ctx.User = new ClaimsPrincipal(identity);
            await ctx.SignInAsync("ledger", ctx.User);
            return Results.Ok(Session(ctx, csrf));
        }).RequireRateLimiting("login");
        api.MapPost("/logout", async (HttpContext ctx) =>
        {
            await ctx.SignOutAsync("ledger");
            return Results.NoContent();
        }).RequireAuthorization();
    }

    private static void MapLedger(RouteGroupBuilder api)
    {
        static LedgerActor Actor(HttpContext ctx) => new(ctx.User.FindFirstValue("tenant")!, ctx.User.Identity!.Name!, ctx.User.FindFirstValue(ClaimTypes.Role)!);
        var secured = api.MapGroup("").RequireAuthorization();
        var writers = secured.MapGroup("").RequireAuthorization(policy => policy.RequireRole("owner"));
        var imports = writers.MapGroup("/vehicle-imports").WithMetadata(
            new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(VehicleImportCsv.MaxJsonBytes));
        imports.MapPost("/preview", (VehicleImportInput input, HttpContext ctx, VehicleImportService service, CancellationToken ct) =>
            service.PreviewAsync(Actor(ctx).TenantId, input, ct));
        imports.MapPost("/commit", async (VehicleImportInput input, HttpContext ctx, VehicleImportService service, CancellationToken ct) =>
        {
            var result = await service.CommitAsync(Actor(ctx), input, ct);
            return Results.Json(result, statusCode: result.SavedCount == 0 ? 409 : 200);
        });
        var sales = secured.MapGroup("").RequireAuthorization(policy => policy.RequireRole("owner", "sales"));
        secured.MapGet("/vehicles/{stockId}", (string stockId, HttpContext ctx, LedgerService ledger, CancellationToken ct) =>
            ledger.ReadAsync(Actor(ctx), stockId, ct));
        secured.MapGet("/vehicles", async (int? offset, int? limit, HttpContext ctx, LedgerDb db, CancellationToken ct) =>
        {
            var tenant = Actor(ctx).TenantId;
            var rows = db.Vehicles.AsNoTracking().Where(v => v.TenantId == tenant);
            return new { Total = await rows.CountAsync(ct), Items = await rows.OrderBy(v => v.StockId).Skip(Math.Max(0, offset ?? 0))
                .Take(PageSize(limit)).Select(v => new { v.StockId, Status = v.Sale != null ? "Sold" :
                    v.Reservation != null && v.Reservation.ExpiresUtc > DateTimeOffset.UtcNow ? "Reserved" : "InStock" }).ToArrayAsync(ct) };
        });
        secured.MapGet("/leads", async (int? offset, int? limit, HttpContext ctx, LedgerDb db, CancellationToken ct) =>
        {
            var tenant = Actor(ctx).TenantId;
            var rows = db.Leads.AsNoTracking().Where(l => l.TenantId == tenant);
            return new { Total = await rows.CountAsync(ct), Items = await rows.OrderBy(l => l.Name).Skip(Math.Max(0, offset ?? 0))
                .Take(PageSize(limit)).Select(l => new { l.Name }).ToArrayAsync(ct) };
        });
        writers.MapPost("/vehicles", async (PurchaseInput input, HttpContext ctx, LedgerService ledger, CancellationToken ct) =>
            Results.Created($"/api/v1/vehicles/{Uri.EscapeDataString(LedgerRules.Stock(input.StockId))}", await ledger.CreateAsync(Actor(ctx), input, ct)));
        writers.MapPost("/exchange-rates", (RateInput input, HttpContext ctx, LedgerService ledger, CancellationToken ct) =>
            ledger.SaveRateAsync(Actor(ctx), input, ct));
        secured.MapGet("/exchange-rates", async (HttpContext ctx, LedgerDb db, CancellationToken ct) =>
        {
            var tenant = Actor(ctx).TenantId;
            return await db.Rates.AsNoTracking().Where(r => r.TenantId == tenant).OrderByDescending(r => r.RateDate).Take(100)
                .Select(r => new { r.Currency, r.RateDate, r.Source, r.UnitsPerUsd }).ToArrayAsync(ct);
        });
        writers.MapPost("/vehicles/{stockId}/costs", (string stockId, CostInput input, HttpContext ctx, LedgerService ledger, CancellationToken ct) =>
            ledger.RecordCostAsync(Actor(ctx), stockId, input, ct));
        sales.MapPost("/vehicles/{stockId}/reservations", (string stockId, HttpContext ctx, LedgerService ledger, CancellationToken ct) =>
            ledger.ReserveAsync(Actor(ctx), stockId, ct));
        sales.MapPost("/vehicles/{stockId}/reservations/release", (string stockId, HttpContext ctx, LedgerService ledger, CancellationToken ct) =>
            ledger.ReleaseAsync(Actor(ctx), stockId, ct));
        sales.MapPost("/vehicles/{stockId}/sales", (string stockId, SaleInput input, HttpContext ctx, LedgerService ledger, CancellationToken ct) =>
            ledger.SellAsync(Actor(ctx), stockId, input, ct));
        writers.MapPost("/vehicles/{stockId}/payments", (string stockId, PaymentInput input, HttpContext ctx, LedgerService ledger, CancellationToken ct) =>
            ledger.PayAsync(Actor(ctx), stockId, input, ct));
        secured.MapGet("/vehicles/{stockId}/export.csv", async (string stockId, HttpContext ctx, LedgerService ledger, CancellationToken ct) =>
        {
            var data = (IReadOnlyDictionary<string,object?>)await ledger.ReadAsync(Actor(ctx), stockId, ct);
            string? language = ctx.Request.Query.TryGetValue("language", out var selected) ? selected.ToString() : null;
            return VehicleSettlementCsv.Download(data, language, ctx.Response);
        }).RequireAuthorization(policy => policy.RequireRole("owner", "accountant"));
    }

    private static int PageSize(int? requested) =>
        requested is < 1 or > 100 ? throw new LedgerFailure(400, "invalid_page_limit", "Use a page limit between 1 and 100.") : requested ?? 100;
}

internal sealed record LoginInput(string? UserName, string? Password);
