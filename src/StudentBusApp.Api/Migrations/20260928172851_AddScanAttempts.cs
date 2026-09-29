using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace StudentBusApp.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddScanAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScanAttempts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Reason = table.Column<int>(type: "integer", nullable: false),
                    QrTokenHash = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    StudentId = table.Column<int>(type: "integer", nullable: true),
                    TripId = table.Column<int>(type: "integer", nullable: true),
                    SupervisorId = table.Column<int>(type: "integer", nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScanAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScanAttempts_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ScanAttempts_Supervisors_SupervisorId",
                        column: x => x.SupervisorId,
                        principalTable: "Supervisors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Trips_Date",
                table: "Trips",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_BoardingEvents_Date_Result",
                table: "BoardingEvents",
                columns: new[] { "Date", "Result" });

            migrationBuilder.CreateIndex(
                name: "IX_ScanAttempts_Date_CreatedAt",
                table: "ScanAttempts",
                columns: new[] { "Date", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ScanAttempts_StudentId",
                table: "ScanAttempts",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_ScanAttempts_SupervisorId",
                table: "ScanAttempts",
                column: "SupervisorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScanAttempts");

            migrationBuilder.DropIndex(
                name: "IX_Trips_Date",
                table: "Trips");

            migrationBuilder.DropIndex(
                name: "IX_BoardingEvents_Date_Result",
                table: "BoardingEvents");
        }
    }
}
