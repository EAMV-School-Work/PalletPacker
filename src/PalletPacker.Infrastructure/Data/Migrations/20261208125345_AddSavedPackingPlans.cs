using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PalletPacker.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSavedPackingPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PackingPlans",
                columns: table => new
                {
                    PackingPlanId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsComplete = table.Column<bool>(type: "bit", nullable: false),
                    MaxPackedPalletHeightMm = table.Column<int>(type: "int", nullable: true),
                    MaxPackedPalletLengthMm = table.Column<int>(type: "int", nullable: true),
                    MaxPackedPalletWeightKg = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    MinElementSpacingMm = table.Column<int>(type: "int", nullable: true),
                    MaxLayers = table.Column<int>(type: "int", nullable: true),
                    MaxStackingHeightMm = table.Column<int>(type: "int", nullable: true),
                    MaxStackedElementWeightKg = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    MaxTotalStackedElementOverhangPercent = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    MaxStackWeightPercentOfElementOwnWeight = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    MaxHeightWidthFactor = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    MaxRotationWeightKg = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    AllowRotationAboveMaxHeight = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PackingPlans", x => x.PackingPlanId);
                    table.ForeignKey(
                        name: "FK_PackingPlans_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PackedPallets",
                columns: table => new
                {
                    PackedPalletId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PackingPlanId = table.Column<int>(type: "int", nullable: false),
                    PalletDefinitionId = table.Column<int>(type: "int", nullable: false),
                    SequenceNumber = table.Column<int>(type: "int", nullable: false),
                    PalletDefinitionName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PalletTypeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PalletTypeDisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PalletLengthMm = table.Column<int>(type: "int", nullable: false),
                    PalletWidthMm = table.Column<int>(type: "int", nullable: false),
                    PalletHeightMm = table.Column<int>(type: "int", nullable: false),
                    PalletOwnWeightKg = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    PlacementDirectionCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TotalHeightMm = table.Column<int>(type: "int", nullable: false),
                    TotalWeightKg = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    RequiresManualPlacement = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PackedPallets", x => x.PackedPalletId);
                    table.ForeignKey(
                        name: "FK_PackedPallets_PackingPlans_PackingPlanId",
                        column: x => x.PackingPlanId,
                        principalTable: "PackingPlans",
                        principalColumn: "PackingPlanId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PackedPallets_PalletDefinitions_PalletDefinitionId",
                        column: x => x.PalletDefinitionId,
                        principalTable: "PalletDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UnpackedPlanElements",
                columns: table => new
                {
                    PackingPlanId = table.Column<int>(type: "int", nullable: false),
                    ElementId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Mark = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FailureKindCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnpackedPlanElements", x => new { x.PackingPlanId, x.ElementId });
                    table.ForeignKey(
                        name: "FK_UnpackedPlanElements_Elements_ElementId",
                        column: x => x.ElementId,
                        principalTable: "Elements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UnpackedPlanElements_PackingPlans_PackingPlanId",
                        column: x => x.PackingPlanId,
                        principalTable: "PackingPlans",
                        principalColumn: "PackingPlanId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PackedElements",
                columns: table => new
                {
                    PackedElementId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PackedPalletId = table.Column<int>(type: "int", nullable: false),
                    ElementId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PlacementStatusCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Xmm = table.Column<int>(type: "int", nullable: true),
                    Ymm = table.Column<int>(type: "int", nullable: true),
                    Zmm = table.Column<int>(type: "int", nullable: true),
                    ColumnIndex = table.Column<int>(type: "int", nullable: true),
                    LengthMm = table.Column<int>(type: "int", nullable: true),
                    WidthMm = table.Column<int>(type: "int", nullable: true),
                    HeightMm = table.Column<int>(type: "int", nullable: true),
                    PlacementDirectionCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    IsTurned = table.Column<bool>(type: "bit", nullable: true),
                    IsLaidDown = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PackedElements", x => x.PackedElementId);
                    table.ForeignKey(
                        name: "FK_PackedElements_Elements_ElementId",
                        column: x => x.ElementId,
                        principalTable: "Elements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PackedElements_PackedPallets_PackedPalletId",
                        column: x => x.PackedPalletId,
                        principalTable: "PackedPallets",
                        principalColumn: "PackedPalletId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PackedElements_ElementId",
                table: "PackedElements",
                column: "ElementId");

            migrationBuilder.CreateIndex(
                name: "IX_PackedElements_PackedPalletId_ElementId",
                table: "PackedElements",
                columns: new[] { "PackedPalletId", "ElementId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PackedPallets_PackingPlanId",
                table: "PackedPallets",
                column: "PackingPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_PackedPallets_PalletDefinitionId",
                table: "PackedPallets",
                column: "PalletDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_PackingPlans_OrderId",
                table: "PackingPlans",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_UnpackedPlanElements_ElementId",
                table: "UnpackedPlanElements",
                column: "ElementId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PackedElements");

            migrationBuilder.DropTable(
                name: "UnpackedPlanElements");

            migrationBuilder.DropTable(
                name: "PackedPallets");

            migrationBuilder.DropTable(
                name: "PackingPlans");
        }
    }
}
