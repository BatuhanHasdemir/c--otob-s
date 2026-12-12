using Microsoft.EntityFrameworkCore.Migrations;

namespace BusTicket.Infrastructure.Persistence.Migrations;

public partial class AddConnectingLegFailure : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>("LegFailureJson", "ConnectingPurchases", type: "TEXT", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("LegFailureJson", "ConnectingPurchases");
}
