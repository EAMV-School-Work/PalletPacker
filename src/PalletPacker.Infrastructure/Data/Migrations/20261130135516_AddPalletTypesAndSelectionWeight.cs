using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PalletPacker.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPalletTypesAndSelectionWeight : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PalletType",
                table: "PalletDefinitions");

            migrationBuilder.DropColumn(
                name: "PalletType",
                table: "Elements");

            migrationBuilder.AddColumn<string>(
                name: "PalletTypeCode",
                table: "PalletDefinitions",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                // The old free-text value is intentionally discarded. Existing definitions start as standard wood pallets.
                defaultValue: "wood-standard");

            migrationBuilder.AddColumn<decimal>(
                name: "SelectionWeight",
                table: "PalletDefinitions",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 1.00m);

            migrationBuilder.CreateTable(
                name: "PalletTypes",
                columns: table => new
                {
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PalletTypes", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "ElementAllowedPalletTypes",
                columns: table => new
                {
                    ElementId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PalletTypeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElementAllowedPalletTypes", x => new { x.ElementId, x.PalletTypeCode })
                        .Annotation("SqlServer:Clustered", false);
                    table.ForeignKey(
                        name: "FK_ElementAllowedPalletTypes_Elements_ElementId",
                        column: x => x.ElementId,
                        principalTable: "Elements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ElementAllowedPalletTypes_PalletTypes_PalletTypeCode",
                        column: x => x.PalletTypeCode,
                        principalTable: "PalletTypes",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "PalletTypes",
                columns: new[] { "Code", "DisplayName" },
                values: new object[,]
                {
                    { "a-frame", "A-shaped pallet" },
                    { "steel-standard", "Normal steel pallet" },
                    { "wood-standard", "Normal wooden pallet" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_PalletDefinitions_PalletTypeCode",
                table: "PalletDefinitions",
                column: "PalletTypeCode");

            migrationBuilder.CreateIndex(
                name: "IX_ElementAllowedPalletTypes_PalletTypeCode",
                table: "ElementAllowedPalletTypes",
                column: "PalletTypeCode");

            migrationBuilder.AddForeignKey(
                name: "FK_PalletDefinitions_PalletTypes_PalletTypeCode",
                table: "PalletDefinitions",
                column: "PalletTypeCode",
                principalTable: "PalletTypes",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PalletDefinitions_PalletTypes_PalletTypeCode",
                table: "PalletDefinitions");

            migrationBuilder.DropTable(
                name: "ElementAllowedPalletTypes");

            migrationBuilder.DropTable(
                name: "PalletTypes");

            migrationBuilder.DropIndex(
                name: "IX_PalletDefinitions_PalletTypeCode",
                table: "PalletDefinitions");

            migrationBuilder.DropColumn(
                name: "PalletTypeCode",
                table: "PalletDefinitions");

            migrationBuilder.DropColumn(
                name: "SelectionWeight",
                table: "PalletDefinitions");

            migrationBuilder.AddColumn<string>(
                name: "PalletType",
                table: "PalletDefinitions",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PalletType",
                table: "Elements",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }
    }
}
