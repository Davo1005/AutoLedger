using System.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoLedger;

public sealed record PurchaseInput(string? StockId, decimal PurchaseAmount, string? PurchaseCurrency);
public sealed record CostInput(string? Category, decimal Amount, string? Currency, DateOnly? RateDate, Guid? RequestId);
public sealed record RateInput(string? Currency, DateOnly RateDate, decimal UnitsPerUsd, string? Source);
public sealed record SaleInput(decimal AmountUsd);
public sealed record PaymentInput(decimal AmountUsd, Guid RequestId);
public sealed record LedgerActor(string TenantId, string UserName, string Role)
{
    public bool CanSeeCosts => Role is "owner" or "accountant";
}

public sealed class LedgerService(LedgerDb db, TimeProvider time)
{
    public async Task<object> CreateAsync(LedgerActor actor, PurchaseInput input, CancellationToken ct)
    {
        var stock = LedgerRules.Stock(input.StockId);
        if (input.PurchaseCurrency?.ToUpperInvariant() != "USD")
        {
            throw new LedgerFailure(400, "unsupported_purchase_currency", "The purchase currency for this ledger must be USD.");
        }
        var vehicle = new Vehicle { TenantId = actor.TenantId, StockId = stock, PurchaseAmount = LedgerRules.Money(input.PurchaseAmount) };
        db.Vehicles.Add(vehicle);
        Record(actor, stock, "acquired");
        await db.SaveChangesAsync(ct);
        return Card(vehicle, actor);
    }

    public async Task<object> SaveRateAsync(LedgerActor actor, RateInput input, CancellationToken ct)
    {
        var source = input.Source?.Trim();
        if (input.Currency?.ToUpperInvariant() != "AMD" || input.RateDate == default || source is not { Length: >= 1 and <= 100 })
        {
            throw new LedgerFailure(400, "invalid_exchange_rate_input", "Supply AMD, a rate date and a source of up to 100 characters.");
        }
        var rate = new ExchangeRate { TenantId = actor.TenantId, Currency = "AMD", RateDate = input.RateDate,
            Source = source, UnitsPerUsd = LedgerRules.Rate(input.UnitsPerUsd) };
        db.Rates.Add(rate);
        Record(actor, "AMD/" + rate.RateDate.ToString("yyyy-MM-dd"), "rate-recorded");
        await db.SaveChangesAsync(ct);
        return new { rate.Currency, rate.RateDate, rate.Source, rate.UnitsPerUsd };
    }

    public async Task<object> ReadAsync(LedgerActor actor, string stockId, CancellationToken ct)
    {
        var stock = LedgerRules.Stock(stockId);
        // All components belong to the same committed database snapshot.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var vehicle = await db.Vehicles.AsNoTracking().AsSplitQuery().Include(v => v.Costs).Include(v => v.Sale)
            .Include(v => v.Receipts).Include(v => v.Reservation)
            .SingleOrDefaultAsync(v => v.TenantId == actor.TenantId && v.StockId == stock, ct) ?? throw MissingVehicle();
        var result = Card(vehicle, actor);
        await transaction.CommitAsync(ct);
        return result;
    }

    public async Task<object> RecordCostAsync(LedgerActor actor, string stockId, CostInput input, CancellationToken ct)
    {
        var currency = input.Currency?.ToUpperInvariant();
        if (currency is not ("AMD" or "USD") || input.Category is not ("Shipping" or "Repair" or "Other"))
        {
            throw new LedgerFailure(400, "invalid_expense", "Supply USD or AMD and a category of Shipping, Repair or Other.");
        }
        if (input.RequestId == Guid.Empty || (currency == "AMD" && input.RateDate is null or { DayNumber: 0 }))
        {
            throw new LedgerFailure(400, "invalid_expense_reference", "Use a valid request ID and select a dated rate for an AMD expense.");
        }
        LedgerRules.Money(input.Amount);
        return await ChangeAsync(actor, stockId, async vehicle =>
        {
            var existing = vehicle.Costs.SingleOrDefault(c => c.Id == input.RequestId);
            if (existing is not null)
            {
                if (existing.Amount != input.Amount || existing.Currency != currency || existing.Category != input.Category ||
                    (input.RateDate.HasValue && existing.RateDate != input.RateDate))
                {
                    throw new LedgerFailure(409, "expense_request_reused", "This expense request ID has already been used with other values.");
                }
                return;
            }
            EnsureUnsold(vehicle);
            var date = input.RateDate ?? DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
            var rate = currency == "USD" ? null : await db.Rates.SingleOrDefaultAsync(r => r.TenantId == actor.TenantId &&
                r.Currency == currency && r.RateDate == date, ct) ?? throw new LedgerFailure(400, "exchange_rate_missing", "Record the AMD rate for the selected date first.");
            vehicle.Costs.Add(new CostEntry { Id = input.RequestId ?? Guid.NewGuid(), TenantId = actor.TenantId, StockId = vehicle.StockId,
                Category = input.Category, Amount = input.Amount, Currency = currency, RateDate = date, RateSource = rate?.Source ?? "USD",
                UnitsPerUsd = rate?.UnitsPerUsd ?? 1m, AmountUsd = LedgerRules.ConvertToUsd(input.Amount, rate?.UnitsPerUsd ?? 1m) });
            Record(actor, vehicle.StockId, "expense-recorded");
        }, ct);
    }

    public Task<object> ReserveAsync(LedgerActor actor, string stockId, CancellationToken ct) =>
        ChangeAsync(actor, stockId, vehicle =>
        {
            EnsureUnsold(vehicle);
            if (vehicle.Reservation?.ExpiresUtc > time.GetUtcNow())
            {
                throw new LedgerFailure(409, "reservation_active", "This vehicle already has an active reservation.");
            }
            vehicle.Reservation ??= new Reservation { TenantId = actor.TenantId, StockId = vehicle.StockId };
            vehicle.Reservation.ExpiresUtc = time.GetUtcNow().AddHours(24);
            Record(actor, vehicle.StockId, "reserved");
            return Task.CompletedTask;
        }, ct);

    public Task<object> SellAsync(LedgerActor actor, string stockId, SaleInput input, CancellationToken ct) =>
        ChangeAsync(actor, stockId, vehicle =>
        {
            EnsureUnsold(vehicle);
            vehicle.Sale = new Sale { TenantId = actor.TenantId, StockId = vehicle.StockId,
                AmountUsd = LedgerRules.Money(input.AmountUsd), LandedCostUsd = LandedCost(vehicle) };
            CloseReservation(actor, vehicle, "reservation-closed-on-sale");
            Record(actor, vehicle.StockId, "sold");
            return Task.CompletedTask;
        }, ct);

    public Task<object> ReleaseAsync(LedgerActor actor, string stockId, CancellationToken ct) =>
        ChangeAsync(actor, stockId, vehicle =>
        {
            EnsureUnsold(vehicle);
            CloseReservation(actor, vehicle, "reservation-released");
            return Task.CompletedTask;
        }, ct);

    private void CloseReservation(LedgerActor actor, Vehicle vehicle, string operation)
    {
        var now = time.GetUtcNow();
        if (vehicle.Reservation is { } reservation && reservation.ExpiresUtc > now)
        {
            reservation.ExpiresUtc = now;
            Record(actor, vehicle.StockId, operation);
        }
    }

    public Task<object> PayAsync(LedgerActor actor, string stockId, PaymentInput input, CancellationToken ct) =>
        ChangeAsync(actor, stockId, vehicle =>
        {
            var amount = LedgerRules.Money(input.AmountUsd);
            if (input.RequestId == Guid.Empty)
            {
                throw new LedgerFailure(400, "payment_request_required", "Supply a request ID for the payment.");
            }
            var existing = vehicle.Receipts.SingleOrDefault(r => r.RequestId == input.RequestId);
            if (existing is not null)
            {
                if (existing.AmountUsd != amount)
                {
                    throw new LedgerFailure(409, "payment_request_reused", "This payment request ID already has a different amount.");
                }
                return Task.CompletedTask;
            }
            if (vehicle.Sale is null || amount > vehicle.Sale.AmountUsd - vehicle.Receipts.Sum(r => r.AmountUsd))
            {
                throw new LedgerFailure(409, "payment_outside_balance", "Record a sale first and enter a payment within its remaining balance.");
            }
            vehicle.Receipts.Add(new Receipt { TenantId = actor.TenantId, StockId = vehicle.StockId, RequestId = input.RequestId, AmountUsd = amount });
            Record(actor, vehicle.StockId, "payment-recorded");
            return Task.CompletedTask;
        }, ct);

    private async Task<object> ChangeAsync(LedgerActor actor, string id, Func<Vehicle, Task> change, CancellationToken ct)
    {
        var stock = LedgerRules.Stock(id);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Serialize sale, reservation, expense and payment requests on the same vehicle.
        var vehicle = await db.Vehicles.FromSqlInterpolated(
            $"SELECT * FROM \"Vehicles\" WHERE \"TenantId\" = {actor.TenantId} AND \"StockId\" = {stock} FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw MissingVehicle();
        var entry = db.Entry(vehicle);
        await entry.Reference(v => v.Sale).LoadAsync(ct);
        await entry.Reference(v => v.Reservation).LoadAsync(ct);
        await entry.Collection(v => v.Costs).LoadAsync(ct);
        await entry.Collection(v => v.Receipts).LoadAsync(ct);
        await change(vehicle);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Card(vehicle, actor);
    }

    private object Card(Vehicle v, LedgerActor actor)
    {
        var paid = v.Receipts.Sum(r => r.AmountUsd);
        var status = v.Sale is not null ? "Sold" : v.Reservation?.ExpiresUtc > time.GetUtcNow() ? "Reserved" : "InStock";
        var fields = new Dictionary<string, object?>
        {
            ["stockId"] = v.StockId, ["status"] = status, ["saleCount"] = v.Sale is null ? 0 : 1,
            ["paidUsd"] = paid, ["balanceDueUsd"] = (v.Sale?.AmountUsd ?? 0) - paid,
            ["sale"] = v.Sale is null ? null : new { v.Sale.AmountUsd },
            ["reservationExpiresUtc"] = status == "Reserved" ? v.Reservation!.ExpiresUtc : null
        };
        if (actor.CanSeeCosts)
        {
            fields["purchaseAmount"] = fields["purchaseUsd"] = v.PurchaseAmount;
            fields["purchaseCurrency"] = "USD";
            fields["landedCostUsd"] = LandedCost(v);
            fields["costs"] = v.Costs.OrderBy(c => c.RateDate).ThenBy(c => c.Id).Select(c => new
                { c.Id, c.Category, c.Amount, c.Currency, c.RateDate, c.RateSource, c.UnitsPerUsd, c.AmountUsd }).ToArray();
            if (v.Sale is not null)
            {
                fields["sale"] = new { v.Sale.AmountUsd, GrossProfitUsd = v.Sale.AmountUsd - v.Sale.LandedCostUsd };
            }
        }
        return fields;
    }

    private void Record(LedgerActor actor, string subject, string operation) =>
        db.Add(new LedgerEvent { TenantId = actor.TenantId, UserName = actor.UserName,
            Subject = subject, Operation = operation, RecordedUtc = time.GetUtcNow() });

    private static decimal LandedCost(Vehicle v) => v.PurchaseAmount + v.Costs.Sum(c => c.AmountUsd);
    private static LedgerFailure MissingVehicle() => new(404, "vehicle_not_found", "Vehicle not found.");
    private static void EnsureUnsold(Vehicle vehicle)
    {
        if (vehicle.Sale is not null)
        {
            throw new LedgerFailure(409, "vehicle_already_sold", "This vehicle has already been sold.");
        }
    }
}
