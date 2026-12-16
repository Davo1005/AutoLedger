using Microsoft.EntityFrameworkCore;

namespace AutoLedger;

internal sealed class VehicleImportService(LedgerDb db, TimeProvider clock)
{
    internal async Task<VehicleImportResult> PreviewAsync(string tenant, VehicleImportInput input, CancellationToken ct)
    {
        var result = VehicleImportCsv.Parse(input.Csv);
        await FlagExistingAsync(tenant, result, ct);
        return result;
    }

    internal async Task<VehicleImportResult> CommitAsync(LedgerActor actor, VehicleImportInput input, CancellationToken ct)
    {
        var result = VehicleImportCsv.Parse(input.Csv);
        if (result.FileErrors.Length != 0) return result;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await FlagExistingAsync(actor.TenantId, result, ct);
        if (!result.Valid) return result;

        var ids = result.Rows.Select(row => row.NormalizedStock!).ToArray();
        var amounts = result.Rows.Select(row => row.Amount).ToArray();
        // Same insert order for overlapping batches. The unique key also arbitrates normal purchases.
        int inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Vehicles" ("TenantId", "StockId", "PurchaseAmount")
            SELECT {actor.TenantId}, item.stock_id, item.amount
            FROM unnest({ids}::text[], {amounts}::numeric[]) AS item(stock_id, amount)
            ORDER BY item.stock_id COLLATE "C"
            ON CONFLICT ("TenantId", "StockId") DO NOTHING
            """, ct);
        if (inserted != ids.Length)
        {
            // Remove every tentative insert before identifying the winning transaction's IDs.
            await transaction.RollbackAsync(ct);
            await FlagExistingAsync(actor.TenantId, result, ct);
            return result;
        }

        var now = clock.GetUtcNow();
        db.AddRange(ids.Select(id => new LedgerEvent { TenantId = actor.TenantId, UserName = actor.UserName,
            Subject = id, Operation = "acquired", RecordedUtc = now }));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result with { SavedCount = inserted };
    }

    private async Task FlagExistingAsync(string tenant, VehicleImportResult result, CancellationToken ct)
    {
        var ids = result.Rows.Select(row => row.NormalizedStock).OfType<string>().Distinct().ToArray();
        if (ids.Length == 0) return;
        var existing = await db.Vehicles.Where(v => v.TenantId == tenant && ids.Contains(v.StockId))
            .Select(v => v.StockId).ToHashSetAsync(ct);
        foreach (var row in result.Rows)
            if (row.NormalizedStock is { } id && existing.Contains(id)) row.Errors.Add("already_exists");
    }
}
