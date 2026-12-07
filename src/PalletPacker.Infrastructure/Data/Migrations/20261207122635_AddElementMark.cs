using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PalletPacker.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddElementMark : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Mark",
                table: "Elements",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Mark",
                table: "Elements");
        }
    }
}
