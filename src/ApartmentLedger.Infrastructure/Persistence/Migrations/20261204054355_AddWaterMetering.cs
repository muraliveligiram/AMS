using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApartmentLedger.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWaterMetering : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WaterMeterReadings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FlatId = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    OpeningReading = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    ClosingReading = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaterMeterReadings", x => x.Id);
                    table.CheckConstraint("CK_WaterMeterReadings_Closing", "[ClosingReading] IS NULL OR [ClosingReading] >= [OpeningReading]");
                    table.CheckConstraint("CK_WaterMeterReadings_Month", "[Month] BETWEEN 1 AND 12");
                    table.CheckConstraint("CK_WaterMeterReadings_Opening", "[OpeningReading] >= 0");
                    table.ForeignKey(
                        name: "FK_WaterMeterReadings_Flats_FlatId",
                        column: x => x.FlatId,
                        principalTable: "Flats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WaterTankerPurchases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ApartmentId = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    TankerCount = table.Column<int>(type: "int", nullable: false),
                    PricePerTanker = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DeliveredOn = table.Column<DateOnly>(type: "date", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaterTankerPurchases", x => x.Id);
                    table.CheckConstraint("CK_WaterTankerPurchases_Count", "[TankerCount] > 0");
                    table.CheckConstraint("CK_WaterTankerPurchases_Month", "[Month] BETWEEN 1 AND 12");
                    table.CheckConstraint("CK_WaterTankerPurchases_Price", "[PricePerTanker] > 0");
                    table.ForeignKey(
                        name: "FK_WaterTankerPurchases_Apartments_ApartmentId",
                        column: x => x.ApartmentId,
                        principalTable: "Apartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WaterMeterReadings_FlatId_Year_Month",
                table: "WaterMeterReadings",
                columns: new[] { "FlatId", "Year", "Month" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_WaterTankerPurchases_ApartmentId_Year_Month",
                table: "WaterTankerPurchases",
                columns: new[] { "ApartmentId", "Year", "Month" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WaterMeterReadings");

            migrationBuilder.DropTable(
                name: "WaterTankerPurchases");
        }
    }
}
