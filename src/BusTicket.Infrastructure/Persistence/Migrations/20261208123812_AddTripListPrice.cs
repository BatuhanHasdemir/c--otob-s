using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTripListPrice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ListPrice",
                table: "Trips",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trips_ListPriceAbovePrice",
                table: "Trips",
                sql: "\"ListPrice\" IS NULL OR \"ListPrice\" > \"Price\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Trips_ListPriceAbovePrice",
                table: "Trips");

            migrationBuilder.DropColumn(
                name: "ListPrice",
                table: "Trips");
        }
    }
}
