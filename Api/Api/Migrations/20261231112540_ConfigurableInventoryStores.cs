using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantManagement.Api.Migrations
{
    /// <inheritdoc />
    public partial class ConfigurableInventoryStores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_inventory_balances_branches_BranchId",
                table: "inventory_balances");

            migrationBuilder.DropForeignKey(
                name: "FK_inventory_locations_branches_BranchId",
                table: "inventory_locations");

            migrationBuilder.DropIndex(
                name: "IX_inventory_locations_BranchId_Code",
                table: "inventory_locations");

            migrationBuilder.AddColumn<Guid>(
                name: "InventoryOrderStoreId",
                table: "restaurant_settings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "InventoryPurchaseStoreId",
                table: "restaurant_settings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AllBranches",
                table: "inventory_locations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "inventory_location_branches",
                columns: table => new
                {
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_location_branches", x => new { x.LocationId, x.BranchId });
                    table.ForeignKey(
                        name: "FK_inventory_location_branches_branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_location_branches_inventory_locations_LocationId",
                        column: x => x.LocationId,
                        principalTable: "inventory_locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Every branch keeps its own stores: orders still use the old kitchen and
            // purchases the old main store, now as settings the owner can change.
            migrationBuilder.Sql("""
                INSERT INTO inventory_location_branches (LocationId, BranchId)
                SELECT Id, BranchId FROM inventory_locations;

                UPDATE s SET
                    InventoryOrderStoreId = (SELECT TOP 1 l.Id FROM inventory_locations l
                        WHERE l.BranchId = s.BranchId AND l.Code = 'KITCHEN' AND l.IsActive = 1),
                    InventoryPurchaseStoreId = (SELECT TOP 1 l.Id FROM inventory_locations l
                        WHERE l.BranchId = s.BranchId AND l.Code = 'MAIN' AND l.IsActive = 1)
                FROM restaurant_settings s;
                """);

            // Store names are now unique per restaurant, so repeated ones get the branch name.
            migrationBuilder.Sql("""
                WITH named AS (
                    SELECT l.Name, b.Name AS BranchName,
                        COUNT(*) OVER (PARTITION BY b.RestaurantId, l.Name) AS Copies
                    FROM inventory_locations l JOIN branches b ON b.Id = l.BranchId)
                UPDATE named SET Name = CONCAT(LEFT(Name, 35), ' (', LEFT(BranchName, 35), ')') WHERE Copies > 1;

                WITH named AS (
                    SELECT l.Name,
                        ROW_NUMBER() OVER (PARTITION BY b.RestaurantId, l.Name ORDER BY l.SortOrder, l.Id) AS Copy
                    FROM inventory_locations l JOIN branches b ON b.Id = l.BranchId)
                UPDATE named SET Name = CONCAT(LEFT(Name, 74), ' ', Copy) WHERE Copy > 1;

                UPDATE l SET BranchId = b.RestaurantId
                FROM inventory_locations l JOIN branches b ON b.Id = l.BranchId;

                UPDATE x SET BranchId = b.RestaurantId
                FROM inventory_balances x JOIN branches b ON b.Id = x.BranchId;
                """);

            migrationBuilder.DropColumn(
                name: "Code",
                table: "inventory_locations");

            migrationBuilder.RenameColumn(
                name: "BranchId",
                table: "inventory_locations",
                newName: "RestaurantId");

            migrationBuilder.RenameColumn(
                name: "BranchId",
                table: "inventory_balances",
                newName: "RestaurantId");

            migrationBuilder.RenameIndex(
                name: "IX_inventory_balances_BranchId",
                table: "inventory_balances",
                newName: "IX_inventory_balances_RestaurantId");

            migrationBuilder.CreateIndex(
                name: "IX_restaurant_settings_InventoryOrderStoreId",
                table: "restaurant_settings",
                column: "InventoryOrderStoreId");

            migrationBuilder.CreateIndex(
                name: "IX_restaurant_settings_InventoryPurchaseStoreId",
                table: "restaurant_settings",
                column: "InventoryPurchaseStoreId");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_locations_RestaurantId_Name",
                table: "inventory_locations",
                columns: new[] { "RestaurantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_location_branches_BranchId",
                table: "inventory_location_branches",
                column: "BranchId");

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_balances_restaurants_RestaurantId",
                table: "inventory_balances",
                column: "RestaurantId",
                principalTable: "restaurants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_locations_restaurants_RestaurantId",
                table: "inventory_locations",
                column: "RestaurantId",
                principalTable: "restaurants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_restaurant_settings_inventory_locations_InventoryOrderStoreId",
                table: "restaurant_settings",
                column: "InventoryOrderStoreId",
                principalTable: "inventory_locations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_restaurant_settings_inventory_locations_InventoryPurchaseStoreId",
                table: "restaurant_settings",
                column: "InventoryPurchaseStoreId",
                principalTable: "inventory_locations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_inventory_balances_restaurants_RestaurantId",
                table: "inventory_balances");

            migrationBuilder.DropForeignKey(
                name: "FK_inventory_locations_restaurants_RestaurantId",
                table: "inventory_locations");

            migrationBuilder.DropForeignKey(
                name: "FK_restaurant_settings_inventory_locations_InventoryOrderStoreId",
                table: "restaurant_settings");

            migrationBuilder.DropForeignKey(
                name: "FK_restaurant_settings_inventory_locations_InventoryPurchaseStoreId",
                table: "restaurant_settings");

            migrationBuilder.DropIndex(
                name: "IX_restaurant_settings_InventoryOrderStoreId",
                table: "restaurant_settings");

            migrationBuilder.DropIndex(
                name: "IX_restaurant_settings_InventoryPurchaseStoreId",
                table: "restaurant_settings");

            migrationBuilder.DropIndex(
                name: "IX_inventory_locations_RestaurantId_Name",
                table: "inventory_locations");

            migrationBuilder.DropColumn(
                name: "AllBranches",
                table: "inventory_locations");

            migrationBuilder.RenameColumn(
                name: "RestaurantId",
                table: "inventory_locations",
                newName: "BranchId");

            migrationBuilder.RenameColumn(
                name: "RestaurantId",
                table: "inventory_balances",
                newName: "BranchId");

            migrationBuilder.RenameIndex(
                name: "IX_inventory_balances_RestaurantId",
                table: "inventory_balances",
                newName: "IX_inventory_balances_BranchId");

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "inventory_locations",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            // A store goes back to one branch only: a shared one returns to the first branch using it.
            migrationBuilder.Sql("""
                UPDATE l SET BranchId = COALESCE(
                    (SELECT TOP 1 x.BranchId FROM inventory_location_branches x WHERE x.LocationId = l.Id ORDER BY x.BranchId),
                    (SELECT TOP 1 b.Id FROM branches b WHERE b.RestaurantId = l.BranchId
                     ORDER BY CASE WHEN b.Code = 'MAIN' THEN 0 ELSE 1 END, b.Id))
                FROM inventory_locations l;

                UPDATE x SET BranchId = l.BranchId
                FROM inventory_balances x JOIN inventory_locations l ON l.Id = x.LocationId;

                WITH coded AS (
                    SELECT Code, ROW_NUMBER() OVER (PARTITION BY BranchId ORDER BY SortOrder, Id) AS Position
                    FROM inventory_locations)
                UPDATE coded SET Code = CONCAT('STORE', Position);

                UPDATE l SET Code = 'KITCHEN'
                FROM inventory_locations l JOIN restaurant_settings s ON s.BranchId = l.BranchId
                WHERE s.InventoryOrderStoreId = l.Id;

                UPDATE l SET Code = 'MAIN'
                FROM inventory_locations l JOIN restaurant_settings s ON s.BranchId = l.BranchId
                WHERE s.InventoryPurchaseStoreId = l.Id;
                """);

            migrationBuilder.DropTable(
                name: "inventory_location_branches");

            migrationBuilder.DropColumn(
                name: "InventoryOrderStoreId",
                table: "restaurant_settings");

            migrationBuilder.DropColumn(
                name: "InventoryPurchaseStoreId",
                table: "restaurant_settings");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_locations_BranchId_Code",
                table: "inventory_locations",
                columns: new[] { "BranchId", "Code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_balances_branches_BranchId",
                table: "inventory_balances",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_locations_branches_BranchId",
                table: "inventory_locations",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
