using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BusTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCitiesAndTrips : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Cities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    PlateCode = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Trips",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CompanyId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BusId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OriginCityId = table.Column<int>(type: "INTEGER", nullable: false),
                    DestinationCityId = table.Column<int>(type: "INTEGER", nullable: false),
                    DepartureUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ArrivalUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Price = table.Column<long>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Trips", x => x.Id);
                    table.CheckConstraint("CK_Trips_ArrivalAfterDeparture", "\"ArrivalUtc\" > \"DepartureUtc\"");
                    table.CheckConstraint("CK_Trips_DifferentCities", "\"OriginCityId\" <> \"DestinationCityId\"");
                    table.ForeignKey(
                        name: "FK_Trips_Buses_BusId",
                        column: x => x.BusId,
                        principalTable: "Buses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Trips_Cities_DestinationCityId",
                        column: x => x.DestinationCityId,
                        principalTable: "Cities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Trips_Cities_OriginCityId",
                        column: x => x.OriginCityId,
                        principalTable: "Cities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Trips_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TripSeats",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TripId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SeatNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    Row = table.Column<int>(type: "INTEGER", nullable: false),
                    Column = table.Column<int>(type: "INTEGER", nullable: false),
                    AdjacentSeatNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    OccupantGender = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    BookingId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Version = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TripSeats", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TripSeats_Trips_TripId",
                        column: x => x.TripId,
                        principalTable: "Trips",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Cities",
                columns: new[] { "Id", "Name", "PlateCode" },
                values: new object[,]
                {
                    { 1, "Adana", 1 },
                    { 2, "Adıyaman", 2 },
                    { 3, "Afyonkarahisar", 3 },
                    { 4, "Ağrı", 4 },
                    { 5, "Amasya", 5 },
                    { 6, "Ankara", 6 },
                    { 7, "Antalya", 7 },
                    { 8, "Artvin", 8 },
                    { 9, "Aydın", 9 },
                    { 10, "Balıkesir", 10 },
                    { 11, "Bilecik", 11 },
                    { 12, "Bingöl", 12 },
                    { 13, "Bitlis", 13 },
                    { 14, "Bolu", 14 },
                    { 15, "Burdur", 15 },
                    { 16, "Bursa", 16 },
                    { 17, "Çanakkale", 17 },
                    { 18, "Çankırı", 18 },
                    { 19, "Çorum", 19 },
                    { 20, "Denizli", 20 },
                    { 21, "Diyarbakır", 21 },
                    { 22, "Edirne", 22 },
                    { 23, "Elazığ", 23 },
                    { 24, "Erzincan", 24 },
                    { 25, "Erzurum", 25 },
                    { 26, "Eskişehir", 26 },
                    { 27, "Gaziantep", 27 },
                    { 28, "Giresun", 28 },
                    { 29, "Gümüşhane", 29 },
                    { 30, "Hakkari", 30 },
                    { 31, "Hatay", 31 },
                    { 32, "Isparta", 32 },
                    { 33, "Mersin", 33 },
                    { 34, "İstanbul", 34 },
                    { 35, "İzmir", 35 },
                    { 36, "Kars", 36 },
                    { 37, "Kastamonu", 37 },
                    { 38, "Kayseri", 38 },
                    { 39, "Kırklareli", 39 },
                    { 40, "Kırşehir", 40 },
                    { 41, "Kocaeli", 41 },
                    { 42, "Konya", 42 },
                    { 43, "Kütahya", 43 },
                    { 44, "Malatya", 44 },
                    { 45, "Manisa", 45 },
                    { 46, "Kahramanmaraş", 46 },
                    { 47, "Mardin", 47 },
                    { 48, "Muğla", 48 },
                    { 49, "Muş", 49 },
                    { 50, "Nevşehir", 50 },
                    { 51, "Niğde", 51 },
                    { 52, "Ordu", 52 },
                    { 53, "Rize", 53 },
                    { 54, "Sakarya", 54 },
                    { 55, "Samsun", 55 },
                    { 56, "Siirt", 56 },
                    { 57, "Sinop", 57 },
                    { 58, "Sivas", 58 },
                    { 59, "Tekirdağ", 59 },
                    { 60, "Tokat", 60 },
                    { 61, "Trabzon", 61 },
                    { 62, "Tunceli", 62 },
                    { 63, "Şanlıurfa", 63 },
                    { 64, "Uşak", 64 },
                    { 65, "Van", 65 },
                    { 66, "Yozgat", 66 },
                    { 67, "Zonguldak", 67 },
                    { 68, "Aksaray", 68 },
                    { 69, "Bayburt", 69 },
                    { 70, "Karaman", 70 },
                    { 71, "Kırıkkale", 71 },
                    { 72, "Batman", 72 },
                    { 73, "Şırnak", 73 },
                    { 74, "Bartın", 74 },
                    { 75, "Ardahan", 75 },
                    { 76, "Iğdır", 76 },
                    { 77, "Yalova", 77 },
                    { 78, "Karabük", 78 },
                    { 79, "Kilis", 79 },
                    { 80, "Osmaniye", 80 },
                    { 81, "Düzce", 81 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cities_Name",
                table: "Cities",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Cities_PlateCode",
                table: "Cities",
                column: "PlateCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Trips_BusId_DepartureUtc",
                table: "Trips",
                columns: new[] { "BusId", "DepartureUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Trips_CompanyId_DepartureUtc",
                table: "Trips",
                columns: new[] { "CompanyId", "DepartureUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Trips_DestinationCityId",
                table: "Trips",
                column: "DestinationCityId");

            migrationBuilder.CreateIndex(
                name: "IX_Trips_OriginCityId_DestinationCityId_DepartureUtc",
                table: "Trips",
                columns: new[] { "OriginCityId", "DestinationCityId", "DepartureUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TripSeats_BookingId",
                table: "TripSeats",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_TripSeats_TripId_SeatNumber",
                table: "TripSeats",
                columns: new[] { "TripId", "SeatNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TripSeats");

            migrationBuilder.DropTable(
                name: "Trips");

            migrationBuilder.DropTable(
                name: "Cities");
        }
    }
}
