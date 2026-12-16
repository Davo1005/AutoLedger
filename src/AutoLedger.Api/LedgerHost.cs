using System.Globalization;
using System.Security.Claims;
using System.Text;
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

public static class LedgerHost
{
    public static async Task<WebApplication> CreateAsync(WebApplicationBuilder builder)
    {
        ConfigureServices(builder);
        var app = builder.Build();
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LedgerDb>();
            await db.Database.MigrateAsync();
            if (app.Environment.IsDevelopment() && app.Configuration["AutoLedger:DemoPassword"] is string password)
            {
                await DemoData.EnsureAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<Member>>(), password,
                    app.Configuration["AutoLedger:SalesPassword"], app.Configuration["AutoLedger:AccountantPassword"],
                    app.Configuration["AutoLedger:OtherOwnerPassword"]);
            }
        }
        ConfigurePipeline(app);
        LedgerEndpoints.Map(app);
        if (app.Environment.IsDevelopment()) LocalLifecycleEndpoints.Map(app);
        app.MapGet("/health", () => new { Status = "ok" });
        app.MapGet("/ready", async (LedgerDb db, CancellationToken ct) =>
            await db.Database.CanConnectAsync(ct) ? Results.Ok(new { Status = "ready" }) : Results.StatusCode(503));
        return app;
    }

    private static void ConfigureServices(WebApplicationBuilder builder)
    {
        var connection = builder.Configuration.GetConnectionString("AutoLedger") ??
            throw new InvalidOperationException("Configure ConnectionStrings__AutoLedger for the PostgreSQL database.");
        builder.Services.AddDbContext<LedgerDb>(options => options.UseNpgsql(connection));
        builder.Services.AddScoped<LedgerService>();
        builder.Services.AddScoped<VehicleImportService>();
        if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("AutoLedger:LocalIdleStop"))
        {
            builder.Services.AddSingleton<LocalPreviewLifetime>();
            builder.Services.AddHostedService(services => services.GetRequiredService<LocalPreviewLifetime>());
        }
        builder.Services.AddSingleton(TimeProvider.System);
        if (builder.Environment.IsDevelopment()) builder.Services.AddSingleton<LocalPageLeases>();
        var temporaryFixture = builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("AutoLedger:TemporaryFixture");
        var protection = builder.Services.AddDataProtection().SetApplicationName("AutoLedger/" + builder.Environment.EnvironmentName);
        if (temporaryFixture) protection.UseEphemeralDataProtectionProvider();
        builder.Services.AddSingleton<IPasswordHasher<Member>, PasswordHasher<Member>>();
        builder.Services.AddAuthentication("ledger").AddCookie("ledger", options =>
        {
            options.Cookie.Name = temporaryFixture ? "AutoLedger.Test.Session" : "AutoLedger.Session";
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromHours(4);
            options.SlidingExpiration = false;
            options.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
            options.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
        });
        builder.Services.AddAuthorization();
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = temporaryFixture ? "AutoLedger.Test.Csrf" : "AutoLedger.Csrf";
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        });
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = 429;
            options.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
        });
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 32_768);
    }

    private static void ConfigurePipeline(WebApplication app)
    {
        if (app.Services.GetService<LocalPreviewLifetime>() is { } preview)
        {
            app.Use(preview.Observe);
        }
        app.Use(async (ctx, next) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            try
            {
                await next();
            }
            catch (LedgerFailure failure)
            {
                await LedgerProblem.Create(failure.Status, failure.Code, detail: failure.Message).ExecuteAsync(ctx);
            }
            catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                await LedgerProblem.Create(409, "record_exists", title: "This record already exists.").ExecuteAsync(ctx);
            }
            catch (AntiforgeryValidationException)
            {
                await LedgerProblem.Create(400, "csrf_invalid", title: "Refresh the session and retry with its CSRF token.").ExecuteAsync(ctx);
            }
            catch (BadHttpRequestException failure) when (!ctx.Response.HasStarted)
            {
                await LedgerProblem.Create(failure.StatusCode, LedgerProblem.CodeForStatus(failure.StatusCode), detail: "The request could not be read.").ExecuteAsync(ctx);
            }
            catch (Exception failure) when (!ctx.Response.HasStarted && !ctx.RequestAborted.IsCancellationRequested)
            {
                app.Logger.LogError("Request {TraceId} failed with {ErrorType}.", ctx.TraceIdentifier, failure.GetType().Name);
                ctx.Response.Clear();
                await LedgerProblem.Create(500, "server_error", detail: "The operation could not be completed.").ExecuteAsync(ctx);
            }
        });
        app.UseStatusCodePages(async statusPage =>
        {
            var context = statusPage.HttpContext;
            if (context.Request.Path.StartsWithSegments("/api/v1"))
            {
                var status = context.Response.StatusCode;
                await LedgerProblem.Create(status, LedgerProblem.CodeForStatus(status)).ExecuteAsync(context);
            }
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.UseDefaultFiles();
        app.UseStaticFiles();
    }
}
