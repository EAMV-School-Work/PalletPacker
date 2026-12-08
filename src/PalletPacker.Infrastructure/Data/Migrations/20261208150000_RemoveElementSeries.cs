using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PalletPacker.Infrastructure.Data.Migrations
{
    public partial class RemoveElementSeries : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Series",
                table: "Elements");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Series",
                table: "Elements",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }
    }
}