using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BodyStack.Server.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WeightSourcesAndFetchTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The demo's weights are made up again at every start, and now come from its intervals.icu connection.
            migrationBuilder.Sql("""DELETE FROM "Weights" USING "Accounts" WHERE "Accounts"."Id" = "Weights"."AccountId" AND "Accounts"."IsDemo";""");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Weights",
                table: "Weights");

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "Weights",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Manual");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FetchedAt",
                table: "Connections",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Weights",
                table: "Weights",
                columns: new[] { "AccountId", "Date", "Source" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Before this migration a day had room for one weight, so an imported one gives way to the person's own.
            migrationBuilder.Sql("""
                DELETE FROM "Weights" AS imported USING "Weights" AS own
                WHERE imported."AccountId" = own."AccountId" AND imported."Date" = own."Date"
                    AND imported."Source" = 'Intervals' AND own."Source" <> 'Intervals';
                """);

            migrationBuilder.DropPrimaryKey(
                name: "PK_Weights",
                table: "Weights");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "Weights");

            migrationBuilder.DropColumn(
                name: "FetchedAt",
                table: "Connections");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Weights",
                table: "Weights",
                columns: new[] { "AccountId", "Date" });
        }
    }
}
