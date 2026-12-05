using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApartmentLedger.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFlatExcludeWhenUnassigned : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "ExcludeWhenUnassignedFrom",
                table: "Flats",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExcludeWhenUnassignedFrom",
                table: "Flats");
        }
    }
}
