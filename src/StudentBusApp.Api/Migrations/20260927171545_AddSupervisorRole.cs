using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentBusApp.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSupervisorRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Role",
                table: "Supervisors",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Role",
                table: "Supervisors");
        }
    }
}
