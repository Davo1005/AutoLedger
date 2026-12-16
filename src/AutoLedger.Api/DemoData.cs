using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace AutoLedger;

internal static class DemoData
{
    public static async Task EnsureAsync(LedgerDb db, IPasswordHasher<Member> hasher, string password, string? salesPassword, string? accountantPassword, string? otherOwnerPassword)
    {
        var passwords = new Dictionary<string, string>
        {
            ["owner"] = password,
            ["sales"] = salesPassword ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            ["accountant"] = accountantPassword ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(32))
        };
        var supplied = passwords.Values.Append(otherOwnerPassword).OfType<string>().ToArray();
        if (supplied.Any(value => value.Length is < 12 or > 256) || supplied.Distinct().Count() != supplied.Length)
        {
            throw new InvalidOperationException("Choose distinct fixture passwords of 12 to 256 characters per role.");
        }
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(130416001)");
        if (!await db.Members.AnyAsync(m => m.TenantId == "demo"))
        {
            foreach (var (role, rolePassword) in passwords)
            {
                var member = new Member { TenantId = "demo", UserName = role, Role = role };
                member.PasswordHash = hasher.HashPassword(member, rolePassword);
                db.Members.Add(member);
            }
            for (var i = 1; i <= 25; i++)
            {
                db.Vehicles.Add(new Vehicle { TenantId = "demo", StockId = $"AL-STOCK-{i:000}", PurchaseAmount = 6_500m + 250m * i });
            }
            for (var i = 1; i <= 15; i++)
            {
                db.Leads.Add(new Lead { TenantId = "demo", Name = $"Demo lead {i:00}" });
            }
        }
        if (otherOwnerPassword is not null && !await db.Members.AnyAsync(m => m.TenantId == "demo-other"))
        {
            var secondOwner = new Member { UserName = "other-owner", TenantId = "demo-other", Role = "owner" };
            secondOwner.PasswordHash = hasher.HashPassword(secondOwner, otherOwnerPassword);
            db.Members.Add(secondOwner);
            db.Vehicles.Add(new Vehicle { TenantId = "demo-other", StockId = "AL-OTHER-001", PurchaseAmount = 8500m });
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
