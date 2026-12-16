using Microsoft.EntityFrameworkCore;

namespace AutoLedger;

public sealed class Vehicle
{
    public required string TenantId { get; set; }
    public required string StockId { get; set; }
    public decimal PurchaseAmount { get; set; }
    public List<CostEntry> Costs { get; } = [];
    public List<Receipt> Receipts { get; } = [];
    public Sale? Sale { get; set; }
    public Reservation? Reservation { get; set; }
}

public abstract class TenantRow
{
    public required string TenantId { get; set; }
}

public sealed class CostEntry : TenantRow
{
    public Guid Id { get; set; }
    public required string StockId { get; set; }
    public required string Category { get; set; }
    public required string Currency { get; set; }
    public decimal Amount { get; set; }
    public DateOnly RateDate { get; set; }
    public required string RateSource { get; set; }
    public decimal UnitsPerUsd { get; set; }
    public decimal AmountUsd { get; set; }
}

public sealed class ExchangeRate : TenantRow
{
    public required string Currency { get; set; }
    public DateOnly RateDate { get; set; }
    public required string Source { get; set; }
    public decimal UnitsPerUsd { get; set; }
}

public sealed class Sale : TenantRow
{
    public required string StockId { get; set; }
    public decimal AmountUsd { get; set; }
    public decimal LandedCostUsd { get; set; }
}

public sealed class Reservation : TenantRow
{
    public required string StockId { get; set; }
    public DateTimeOffset ExpiresUtc { get; set; }
}

public sealed class Receipt : TenantRow
{
    public required string StockId { get; set; }
    public Guid RequestId { get; set; }
    public decimal AmountUsd { get; set; }
}

public sealed class Lead : TenantRow
{
    public required string Name { get; set; }
}

public sealed class Member : TenantRow
{
    public required string UserName { get; set; }
    public required string Role { get; set; }
    public string PasswordHash { get; set; } = "";
}

public sealed class LedgerEvent : TenantRow
{
    public long Id { get; set; }
    public required string UserName { get; set; }
    public required string Subject { get; set; }
    public required string Operation { get; set; }
    public DateTimeOffset RecordedUtc { get; set; }
}

public sealed class LedgerDb(DbContextOptions<LedgerDb> options) : DbContext(options)
{
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<ExchangeRate> Rates => Set<ExchangeRate>();
    public DbSet<CostEntry> Costs => Set<CostEntry>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Lead> Leads => Set<Lead>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var vehicle = model.Entity<Vehicle>();
        vehicle.ToTable("Vehicles", table => table.HasCheckConstraint("positive_purchase", "\"PurchaseAmount\" > 0"));
        vehicle.HasKey(v => new { v.TenantId, v.StockId });
        vehicle.HasMany(v => v.Costs).WithOne().HasForeignKey(c => new { c.TenantId, c.StockId }).OnDelete(DeleteBehavior.Restrict);
        vehicle.HasMany(v => v.Receipts).WithOne().HasForeignKey(r => new { r.TenantId, r.StockId }).OnDelete(DeleteBehavior.Restrict);
        vehicle.HasOne(v => v.Sale).WithOne().HasForeignKey<Sale>(s => new { s.TenantId, s.StockId }).OnDelete(DeleteBehavior.Restrict);
        vehicle.HasOne(v => v.Reservation).WithOne().HasForeignKey<Reservation>(r => new { r.TenantId, r.StockId }).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Sale>().HasKey(s => new { s.TenantId, s.StockId });
        model.Entity<Reservation>().HasKey(r => new { r.TenantId, r.StockId });
        model.Entity<Receipt>().HasKey(r => new { r.TenantId, r.StockId, r.RequestId });
        model.Entity<Receipt>().HasOne<Sale>().WithMany().HasForeignKey(r => new { r.TenantId, r.StockId }).OnDelete(DeleteBehavior.Restrict);
        model.Entity<CostEntry>().HasKey(c => new { c.TenantId, c.StockId, c.Id });
        model.Entity<ExchangeRate>().HasKey(r => new { r.TenantId, r.Currency, r.RateDate });
        model.Entity<Member>().HasKey(m => m.UserName);
        model.Entity<Lead>().HasKey(l => new { l.TenantId, l.Name });
        model.Entity<LedgerEvent>().HasKey(e => e.Id);
        model.Entity<CostEntry>().ToTable(t => t.HasCheckConstraint("valid_cost", "\"Amount\" > 0 AND \"UnitsPerUsd\" > 0 AND \"AmountUsd\" = round(\"Amount\" / \"UnitsPerUsd\", 2)"));
        model.Entity<Sale>().ToTable(t => t.HasCheckConstraint("positive_sale", "\"AmountUsd\" > 0"));
        model.Entity<Receipt>().ToTable(t => t.HasCheckConstraint("positive_receipt", "\"AmountUsd\" > 0"));
        model.Entity<ExchangeRate>().ToTable(t => t.HasCheckConstraint("positive_rate", "\"UnitsPerUsd\" > 0"));
        foreach (var property in model.Model.GetEntityTypes().SelectMany(t => t.GetProperties()).Where(p => p.ClrType == typeof(decimal)))
        {
            property.SetPrecision(24);
            property.SetScale(property.Name == nameof(ExchangeRate.UnitsPerUsd) ? 8 : 2);
        }
    }
}
