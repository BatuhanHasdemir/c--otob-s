using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OccurredAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CompanyId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Action = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    EntityName = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    EntityId = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    ChangesJson = table.Column<string>(type: "TEXT", nullable: false),
                    IpAddress = table.Column<string>(type: "TEXT", maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CompanyId_OccurredAtUtc",
                table: "AuditLogs",
                columns: new[] { "CompanyId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityName_EntityId",
                table: "AuditLogs",
                columns: new[] { "EntityName", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_OccurredAtUtc",
                table: "AuditLogs",
                column: "OccurredAtUtc");

            // PLAN.md §9: audit records are append-only. The interceptor already refuses tracked changes;
            // these triggers also stop raw SQL (ExecuteUpdate/ExecuteDelete, ExecuteSql) from rewriting history.
            migrationBuilder.Sql(
                """
                CREATE TRIGGER "TR_AuditLogs_NoUpdate" BEFORE UPDATE ON "AuditLogs"
                BEGIN
                    SELECT RAISE(ABORT, 'AuditLogs is append-only');
                END;
                """);
            migrationBuilder.Sql(
                """
                CREATE TRIGGER "TR_AuditLogs_NoDelete" BEFORE DELETE ON "AuditLogs"
                BEGIN
                    SELECT RAISE(ABORT, 'AuditLogs is append-only');
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_AuditLogs_NoDelete\";");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_AuditLogs_NoUpdate\";");
            migrationBuilder.DropTable(
                name: "AuditLogs");
        }
    }
}
