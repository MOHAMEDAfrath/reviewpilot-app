using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReviewPilot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFixProgress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "fixed_count",
                table: "reviews",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "reported_count",
                table: "reviews",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "fixed_count",
                table: "reviews");

            migrationBuilder.DropColumn(
                name: "reported_count",
                table: "reviews");
        }
    }
}
