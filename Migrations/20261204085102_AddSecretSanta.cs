using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MartinsWeb.Migrations
{
    /// <inheritdoc />
    public partial class AddSecretSanta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SecretSantaDraws",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Year = table.Column<int>(type: "INTEGER", nullable: false),
                    SpouseRestriction = table.Column<bool>(type: "INTEGER", nullable: false),
                    LastYearRestriction = table.Column<bool>(type: "INTEGER", nullable: false),
                    EmailSubject = table.Column<string>(type: "TEXT", nullable: false),
                    EmailBody = table.Column<string>(type: "TEXT", nullable: false),
                    Completed = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecretSantaDraws", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SecretSantaParticipants",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Email = table.Column<string>(type: "TEXT", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    SpouseId = table.Column<int>(type: "INTEGER", nullable: true),
                    LastYearGifteeId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecretSantaParticipants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SecretSantaParticipants_SecretSantaParticipants_LastYearGifteeId",
                        column: x => x.LastYearGifteeId,
                        principalTable: "SecretSantaParticipants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_SecretSantaParticipants_SecretSantaParticipants_SpouseId",
                        column: x => x.SpouseId,
                        principalTable: "SecretSantaParticipants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SecretSantaPairings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DrawId = table.Column<int>(type: "INTEGER", nullable: false),
                    GifterId = table.Column<int>(type: "INTEGER", nullable: true),
                    GifterName = table.Column<string>(type: "TEXT", nullable: false),
                    GifterEmail = table.Column<string>(type: "TEXT", nullable: false),
                    GifteeId = table.Column<int>(type: "INTEGER", nullable: true),
                    GifteeName = table.Column<string>(type: "TEXT", nullable: false),
                    EmailSent = table.Column<bool>(type: "INTEGER", nullable: false),
                    SentAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Error = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecretSantaPairings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SecretSantaPairings_SecretSantaDraws_DrawId",
                        column: x => x.DrawId,
                        principalTable: "SecretSantaDraws",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SecretSantaPairings_SecretSantaParticipants_GifteeId",
                        column: x => x.GifteeId,
                        principalTable: "SecretSantaParticipants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_SecretSantaPairings_SecretSantaParticipants_GifterId",
                        column: x => x.GifterId,
                        principalTable: "SecretSantaParticipants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SecretSantaPairings_DrawId",
                table: "SecretSantaPairings",
                column: "DrawId");

            migrationBuilder.CreateIndex(
                name: "IX_SecretSantaPairings_GifteeId",
                table: "SecretSantaPairings",
                column: "GifteeId");

            migrationBuilder.CreateIndex(
                name: "IX_SecretSantaPairings_GifterId",
                table: "SecretSantaPairings",
                column: "GifterId");

            migrationBuilder.CreateIndex(
                name: "IX_SecretSantaParticipants_LastYearGifteeId",
                table: "SecretSantaParticipants",
                column: "LastYearGifteeId");

            migrationBuilder.CreateIndex(
                name: "IX_SecretSantaParticipants_Name",
                table: "SecretSantaParticipants",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SecretSantaParticipants_SpouseId",
                table: "SecretSantaParticipants",
                column: "SpouseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SecretSantaPairings");

            migrationBuilder.DropTable(
                name: "SecretSantaDraws");

            migrationBuilder.DropTable(
                name: "SecretSantaParticipants");
        }
    }
}
