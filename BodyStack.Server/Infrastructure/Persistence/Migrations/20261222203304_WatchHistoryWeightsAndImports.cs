using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BodyStack.Server.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WatchHistoryWeightsAndImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HistoryImports",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    NewestDate = table.Column<DateOnly>(type: "date", nullable: false),
                    NextDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EmptyDays = table.Column<int>(type: "integer", nullable: false),
                    WatchDone = table.Column<bool>(type: "boolean", nullable: false),
                    FirstWatchDate = table.Column<DateOnly>(type: "date", nullable: true),
                    FirstMealDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ErrorCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HistoryImports", x => x.AccountId);
                    table.ForeignKey(
                        name: "FK_HistoryImports_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Sleep",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IsNap = table.Column<bool>(type: "boolean", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    DurationSeconds = table.Column<int>(type: "integer", nullable: false),
                    AverageHrv = table.Column<double>(type: "double precision", nullable: true),
                    LowestHeartRate = table.Column<double>(type: "double precision", nullable: true),
                    AverageHeartRate = table.Column<double>(type: "double precision", nullable: true),
                    DeepSeconds = table.Column<int>(type: "integer", nullable: true),
                    LightSeconds = table.Column<int>(type: "integer", nullable: true),
                    RemSeconds = table.Column<int>(type: "integer", nullable: true),
                    AwakeSeconds = table.Column<int>(type: "integer", nullable: true),
                    FallingAsleepSeconds = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sleep", x => new { x.AccountId, x.StartedAt, x.IsNap });
                    table.ForeignKey(
                        name: "FK_Sleep_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Weights",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Kilograms = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Weights", x => new { x.AccountId, x.Date });
                    table.ForeignKey(
                        name: "FK_Weights_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Workouts",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Id = table.Column<string>(type: "text", nullable: false),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LocalStart = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LocalEnd = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    DurationSeconds = table.Column<int>(type: "integer", nullable: false),
                    Kilocalories = table.Column<double>(type: "double precision", nullable: true),
                    DistanceMeters = table.Column<double>(type: "double precision", nullable: true),
                    AscentMeters = table.Column<double>(type: "double precision", nullable: true),
                    DescentMeters = table.Column<double>(type: "double precision", nullable: true),
                    TrainingStressScore = table.Column<double>(type: "double precision", nullable: true),
                    AverageHeartRate = table.Column<double>(type: "double precision", nullable: true),
                    MaxHeartRate = table.Column<double>(type: "double precision", nullable: true),
                    AverageTemperature = table.Column<double>(type: "double precision", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Workouts", x => new { x.AccountId, x.Id });
                    table.ForeignKey(
                        name: "FK_Workouts_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Sleep_AccountId_Date",
                table: "Sleep",
                columns: new[] { "AccountId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_Workouts_AccountId_Date",
                table: "Workouts",
                columns: new[] { "AccountId", "Date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HistoryImports");

            migrationBuilder.DropTable(
                name: "Sleep");

            migrationBuilder.DropTable(
                name: "Weights");

            migrationBuilder.DropTable(
                name: "Workouts");
        }
    }
}
