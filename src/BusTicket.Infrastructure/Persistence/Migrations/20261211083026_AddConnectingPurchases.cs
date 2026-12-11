using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddConnectingPurchases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConnectingPurchases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    RequestHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    State = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    FailureCode = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Total = table.Column<long>(type: "INTEGER", nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectingPurchases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConnectingPurchases_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConnectingPassengers",
                columns: table => new
                {
                    PurchaseId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    FullName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Gender = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    FirstSeat = table.Column<int>(type: "INTEGER", nullable: false),
                    SecondSeat = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectingPassengers", x => new { x.PurchaseId, x.Position });
                    table.ForeignKey(
                        name: "FK_ConnectingPassengers_ConnectingPurchases_PurchaseId",
                        column: x => x.PurchaseId,
                        principalTable: "ConnectingPurchases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConnectingPurchaseLegs",
                columns: table => new
                {
                    PurchaseId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    BookingId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AllocationPaymentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CompanyId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UnitPrice = table.Column<long>(type: "INTEGER", nullable: false),
                    OriginCityId = table.Column<int>(type: "INTEGER", nullable: false),
                    DestinationCityId = table.Column<int>(type: "INTEGER", nullable: false),
                    DepartureUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ArrivalUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectingPurchaseLegs", x => new { x.PurchaseId, x.Position });
                    table.CheckConstraint("CK_ConnectingPurchaseLeg_Position", "Position IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_ConnectingPurchaseLegs_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConnectingPurchaseLegs_Cities_DestinationCityId",
                        column: x => x.DestinationCityId,
                        principalTable: "Cities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConnectingPurchaseLegs_Cities_OriginCityId",
                        column: x => x.OriginCityId,
                        principalTable: "Cities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConnectingPurchaseLegs_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConnectingPurchaseLegs_ConnectingPurchases_PurchaseId",
                        column: x => x.PurchaseId,
                        principalTable: "ConnectingPurchases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConnectingPurchaseLegs_Payments_AllocationPaymentId",
                        column: x => x.AllocationPaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SimulatedPurchaseOperations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    BusinessKey = table.Column<Guid>(type: "TEXT", nullable: false),
                    PurchaseId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Amount = table.Column<long>(type: "INTEGER", nullable: false),
                    ChargeId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Succeeded = table.Column<bool>(type: "INTEGER", nullable: false),
                    Reference = table.Column<string>(type: "TEXT", nullable: true),
                    FailureCode = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SimulatedPurchaseOperations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SimulatedPurchaseOperations_ConnectingPurchases_PurchaseId",
                        column: x => x.PurchaseId,
                        principalTable: "ConnectingPurchases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SimulatedPurchaseOperations_SimulatedPurchaseOperations_ChargeId",
                        column: x => x.ChargeId,
                        principalTable: "SimulatedPurchaseOperations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConnectingPassengers_PurchaseId_FirstSeat",
                table: "ConnectingPassengers",
                columns: new[] { "PurchaseId", "FirstSeat" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConnectingPassengers_PurchaseId_SecondSeat",
                table: "ConnectingPassengers",
                columns: new[] { "PurchaseId", "SecondSeat" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConnectingPurchaseLegs_AllocationPaymentId",
                table: "ConnectingPurchaseLegs",
                column: "AllocationPaymentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConnectingPurchaseLegs_BookingId",
                table: "ConnectingPurchaseLegs",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConnectingPurchaseLegs_CompanyId",
                table: "ConnectingPurchaseLegs",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_ConnectingPurchaseLegs_DestinationCityId",
                table: "ConnectingPurchaseLegs",
                column: "DestinationCityId");

            migrationBuilder.CreateIndex(
                name: "IX_ConnectingPurchaseLegs_OriginCityId",
                table: "ConnectingPurchaseLegs",
                column: "OriginCityId");

            migrationBuilder.CreateIndex(
                name: "IX_ConnectingPurchases_State_ExpiresUtc",
                table: "ConnectingPurchases",
                columns: new[] { "State", "ExpiresUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ConnectingPurchases_UserId_Key",
                table: "ConnectingPurchases",
                columns: new[] { "UserId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SimulatedPurchaseOperations_ChargeId",
                table: "SimulatedPurchaseOperations",
                column: "ChargeId");

            migrationBuilder.CreateIndex(
                name: "IX_SimulatedPurchaseOperations_Kind_BusinessKey",
                table: "SimulatedPurchaseOperations",
                columns: new[] { "Kind", "BusinessKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SimulatedPurchaseOperations_PurchaseId",
                table: "SimulatedPurchaseOperations",
                column: "PurchaseId");

            migrationBuilder.CreateIndex(
                name: "IX_SimulatedPurchaseOperations_Reference",
                table: "SimulatedPurchaseOperations",
                column: "Reference",
                unique: true,
                filter: "Succeeded = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConnectingPassengers");

            migrationBuilder.DropTable(
                name: "ConnectingPurchaseLegs");

            migrationBuilder.DropTable(
                name: "SimulatedPurchaseOperations");

            migrationBuilder.DropTable(
                name: "ConnectingPurchases");
        }
    }
}
