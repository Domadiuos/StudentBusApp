using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentBusApp.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTripStartEnd : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EndedAt",
                table: "Trips",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAt",
                table: "Trips",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EndedAt",
                table: "Trips");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "Trips");
        }
    }
}
