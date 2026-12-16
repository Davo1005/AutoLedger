using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AutoLedger.Api.Migrations
{
    /// <inheritdoc />
    public partial class InitialLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Leads",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Leads", x => new { x.TenantId, x.Name });
                });

            migrationBuilder.CreateTable(
                name: "LedgerEvent",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserName = table.Column<string>(type: "text", nullable: false),
                    Subject = table.Column<string>(type: "text", nullable: false),
                    Operation = table.Column<string>(type: "text", nullable: false),
                    RecordedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TenantId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LedgerEvent", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Members",
                columns: table => new
                {
                    UserName = table.Column<string>(type: "text", nullable: false),
                    Role = table.Column<string>(type: "text", nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: false),
                    TenantId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Members", x => x.UserName);
                });

            migrationBuilder.CreateTable(
                name: "Rates",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "text", nullable: false),
                    Currency = table.Column<string>(type: "text", nullable: false),
                    RateDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Source = table.Column<string>(type: "text", nullable: false),
                    UnitsPerUsd = table.Column<decimal>(type: "numeric(24,8)", precision: 24, scale: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rates", x => new { x.TenantId, x.Currency, x.RateDate });
                    table.CheckConstraint("positive_rate", "\"UnitsPerUsd\" > 0");
                });

            migrationBuilder.CreateTable(
                name: "Vehicles",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "text", nullable: false),
                    StockId = table.Column<string>(type: "text", nullable: false),
                    PurchaseAmount = table.Column<decimal>(type: "numeric(24,2)", precision: 24, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vehicles", x => new { x.TenantId, x.StockId });
                    table.CheckConstraint("positive_purchase", "\"PurchaseAmount\" > 0");
                });

            migrationBuilder.CreateTable(
                name: "Costs",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "text", nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StockId = table.Column<string>(type: "text", nullable: false),
                    Category = table.Column<string>(type: "text", nullable: false),
                    Currency = table.Column<string>(type: "text", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(24,2)", precision: 24, scale: 2, nullable: false),
                    RateDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RateSource = table.Column<string>(type: "text", nullable: false),
                    UnitsPerUsd = table.Column<decimal>(type: "numeric(24,8)", precision: 24, scale: 8, nullable: false),
                    AmountUsd = table.Column<decimal>(type: "numeric(24,2)", precision: 24, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Costs", x => new { x.TenantId, x.StockId, x.Id });
                    table.CheckConstraint("valid_cost", "\"Amount\" > 0 AND \"UnitsPerUsd\" > 0 AND \"AmountUsd\" = round(\"Amount\" / \"UnitsPerUsd\", 2)");
                    table.ForeignKey(
                        name: "FK_Costs_Vehicles_TenantId_StockId",
                        columns: x => new { x.TenantId, x.StockId },
                        principalTable: "Vehicles",
                        principalColumns: new[] { "TenantId", "StockId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Reservation",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "text", nullable: false),
                    StockId = table.Column<string>(type: "text", nullable: false),
                    ExpiresUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reservation", x => new { x.TenantId, x.StockId });
                    table.ForeignKey(
                        name: "FK_Reservation_Vehicles_TenantId_StockId",
                        columns: x => new { x.TenantId, x.StockId },
                        principalTable: "Vehicles",
                        principalColumns: new[] { "TenantId", "StockId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Sale",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "text", nullable: false),
                    StockId = table.Column<string>(type: "text", nullable: false),
                    AmountUsd = table.Column<decimal>(type: "numeric(24,2)", precision: 24, scale: 2, nullable: false),
                    LandedCostUsd = table.Column<decimal>(type: "numeric(24,2)", precision: 24, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sale", x => new { x.TenantId, x.StockId });
                    table.CheckConstraint("positive_sale", "\"AmountUsd\" > 0");
                    table.ForeignKey(
                        name: "FK_Sale_Vehicles_TenantId_StockId",
                        columns: x => new { x.TenantId, x.StockId },
                        principalTable: "Vehicles",
                        principalColumns: new[] { "TenantId", "StockId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Receipts",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "text", nullable: false),
                    StockId = table.Column<string>(type: "text", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    AmountUsd = table.Column<decimal>(type: "numeric(24,2)", precision: 24, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Receipts", x => new { x.TenantId, x.StockId, x.RequestId });
                    table.CheckConstraint("positive_receipt", "\"AmountUsd\" > 0");
                    table.ForeignKey(
                        name: "FK_Receipts_Sale_TenantId_StockId",
                        columns: x => new { x.TenantId, x.StockId },
                        principalTable: "Sale",
                        principalColumns: new[] { "TenantId", "StockId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Receipts_Vehicles_TenantId_StockId",
                        columns: x => new { x.TenantId, x.StockId },
                        principalTable: "Vehicles",
                        principalColumns: new[] { "TenantId", "StockId" },
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Costs");

            migrationBuilder.DropTable(
                name: "Leads");

            migrationBuilder.DropTable(
                name: "LedgerEvent");

            migrationBuilder.DropTable(
                name: "Members");

            migrationBuilder.DropTable(
                name: "Rates");

            migrationBuilder.DropTable(
                name: "Receipts");

            migrationBuilder.DropTable(
                name: "Reservation");

            migrationBuilder.DropTable(
                name: "Sale");

            migrationBuilder.DropTable(
                name: "Vehicles");
        }
    }
}
