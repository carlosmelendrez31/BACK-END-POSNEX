using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Posnex.DAL.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBusinessAccentAndTheme : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "accent_color",
                table: "businesses",
                type: "character varying(7)",
                maxLength: 7,
                nullable: false,
                defaultValue: "#8D7350");

            migrationBuilder.AddColumn<string>(
                name: "theme",
                table: "businesses",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "light");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "accent_color",
                table: "businesses");

            migrationBuilder.DropColumn(
                name: "theme",
                table: "businesses");
        }
    }
}
