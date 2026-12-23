using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BodyStack.Server.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Races : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Races",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    DistanceMeters = table.Column<double>(type: "double precision", nullable: false),
                    AscentMeters = table.Column<double>(type: "double precision", nullable: false),
                    Heights = table.Column<double[]>(type: "double precision[]", nullable: true),
                    Plan_Seconds = table.Column<int>(type: "integer", nullable: true),
                    Plan_CarbohydrateDayBefore = table.Column<int>(type: "integer", nullable: true),
                    Plan_Gels = table.Column<int>(type: "integer", nullable: true),
                    Plan_GelGrams = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Races", x => new { x.AccountId, x.Id });
                    table.ForeignKey(
                        name: "FK_Races_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Races");
        }
    }
}
