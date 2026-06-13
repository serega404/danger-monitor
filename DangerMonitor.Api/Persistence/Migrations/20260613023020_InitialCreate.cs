using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DangerMonitor.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CurrentStates",
                columns: table => new
                {
                    ThreatType = table.Column<string>(type: "TEXT", nullable: false),
                    DangerLevel = table.Column<string>(type: "TEXT", nullable: false),
                    LocationScope = table.Column<string>(type: "TEXT", nullable: false),
                    LocationName = table.Column<string>(type: "TEXT", nullable: true),
                    RawLocation = table.Column<string>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    SourceChannel = table.Column<string>(type: "TEXT", nullable: true),
                    SourceMessageId = table.Column<long>(type: "INTEGER", nullable: true),
                    Confidence = table.Column<double>(type: "REAL", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    IsStale = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurrentStates", x => x.ThreatType);
                });

            migrationBuilder.CreateTable(
                name: "TelegramMessages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SourceChannel = table.Column<string>(type: "TEXT", nullable: false),
                    TelegramMessageId = table.Column<long>(type: "INTEGER", nullable: false),
                    TelegramDate = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    RawText = table.Column<string>(type: "TEXT", nullable: false),
                    CleanText = table.Column<string>(type: "TEXT", nullable: false),
                    MessageUrl = table.Column<string>(type: "TEXT", nullable: true),
                    IsProcessed = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TelegramMessages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClassificationResults",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TelegramMessageId = table.Column<long>(type: "INTEGER", nullable: false),
                    ClassifierName = table.Column<string>(type: "TEXT", nullable: false),
                    MessageKind = table.Column<string>(type: "TEXT", nullable: false),
                    ThreatType = table.Column<string>(type: "TEXT", nullable: false),
                    DangerLevel = table.Column<string>(type: "TEXT", nullable: false),
                    LocationScope = table.Column<string>(type: "TEXT", nullable: false),
                    LocationName = table.Column<string>(type: "TEXT", nullable: true),
                    RawLocation = table.Column<string>(type: "TEXT", nullable: true),
                    Confidence = table.Column<double>(type: "REAL", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    RawJson = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Error = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassificationResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassificationResults_TelegramMessages_TelegramMessageId",
                        column: x => x.TelegramMessageId,
                        principalTable: "TelegramMessages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StateChanges",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TelegramMessageId = table.Column<long>(type: "INTEGER", nullable: true),
                    AppliedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    ThreatType = table.Column<string>(type: "TEXT", nullable: false),
                    PreviousLevel = table.Column<string>(type: "TEXT", nullable: false),
                    NewLevel = table.Column<string>(type: "TEXT", nullable: false),
                    SourceClassifier = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StateChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StateChanges_TelegramMessages_TelegramMessageId",
                        column: x => x.TelegramMessageId,
                        principalTable: "TelegramMessages",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ClassifierDisagreements",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TelegramMessageId = table.Column<long>(type: "INTEGER", nullable: false),
                    AlgorithmicResultId = table.Column<long>(type: "INTEGER", nullable: false),
                    LlmResultId = table.Column<long>(type: "INTEGER", nullable: false),
                    DifferenceSummary = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    IsReviewed = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassifierDisagreements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassifierDisagreements_ClassificationResults_AlgorithmicResultId",
                        column: x => x.AlgorithmicResultId,
                        principalTable: "ClassificationResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClassifierDisagreements_ClassificationResults_LlmResultId",
                        column: x => x.LlmResultId,
                        principalTable: "ClassificationResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClassifierDisagreements_TelegramMessages_TelegramMessageId",
                        column: x => x.TelegramMessageId,
                        principalTable: "TelegramMessages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "CurrentStates",
                columns: new[] { "ThreatType", "Confidence", "DangerLevel", "IsStale", "LocationName", "LocationScope", "RawLocation", "Reason", "SourceChannel", "SourceMessageId", "UpdatedAt" },
                values: new object[,]
                {
                    { "Drone", 1.0, "Clear", false, null, "Unknown", null, "initial state", null, null, new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { "Missile", 1.0, "Clear", false, null, "Unknown", null, "initial state", null, null, new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClassificationResults_TelegramMessageId",
                table: "ClassificationResults",
                column: "TelegramMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassifierDisagreements_AlgorithmicResultId",
                table: "ClassifierDisagreements",
                column: "AlgorithmicResultId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassifierDisagreements_LlmResultId",
                table: "ClassifierDisagreements",
                column: "LlmResultId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassifierDisagreements_TelegramMessageId",
                table: "ClassifierDisagreements",
                column: "TelegramMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_StateChanges_TelegramMessageId",
                table: "StateChanges",
                column: "TelegramMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_TelegramMessages_SourceChannel_TelegramMessageId",
                table: "TelegramMessages",
                columns: new[] { "SourceChannel", "TelegramMessageId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClassifierDisagreements");

            migrationBuilder.DropTable(
                name: "CurrentStates");

            migrationBuilder.DropTable(
                name: "StateChanges");

            migrationBuilder.DropTable(
                name: "ClassificationResults");

            migrationBuilder.DropTable(
                name: "TelegramMessages");
        }
    }
}
