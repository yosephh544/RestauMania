using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantManagement.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiTenancy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_stock_transfers_Reference",
                table: "stock_transfers");

            migrationBuilder.DropIndex(
                name: "IX_shifts_Name",
                table: "shifts");

            migrationBuilder.DropIndex(
                name: "IX_restaurant_tables_Number",
                table: "restaurant_tables");

            migrationBuilder.DropIndex(
                name: "IX_purchase_receipts_Reference",
                table: "purchase_receipts");

            migrationBuilder.DropIndex(
                name: "IX_payments_ReceiptReference",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "IX_orders_OrderNumber",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "IX_menu_items_SKU",
                table: "menu_items");

            migrationBuilder.DropIndex(
                name: "IX_inventory_locations_Code",
                table: "inventory_locations");

            migrationBuilder.DropIndex(
                name: "IX_inventory_items_Sku",
                table: "inventory_items");

            migrationBuilder.DropIndex(
                name: "IX_inventory_categories_Name",
                table: "inventory_categories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_daily_number_sequences",
                table: "daily_number_sequences");

            migrationBuilder.DropIndex(
                name: "IX_bills_BillNumber",
                table: "bills");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "waiter_tips",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "users",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RestaurantId",
                table: "users",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "user_shifts",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "stock_transfers",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "stock_transfer_lines",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "stock_transactions",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "shifts",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "shift_exceptions",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "restaurant_tables",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "restaurant_settings",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "ActiveBranchId",
                table: "refresh_tokens",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "purchase_receipts",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "purchase_receipt_lines",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "payments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "orders",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "order_items",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "order_cancellations",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "RestaurantId",
                table: "menu_items",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "RestaurantId",
                table: "menu_item_recipe_lines",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "RestaurantId",
                table: "menu_categories",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "inventory_setting_audits",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "inventory_locations",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "RestaurantId",
                table: "inventory_items",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "RestaurantId",
                table: "inventory_item_units",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "RestaurantId",
                table: "inventory_categories",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "inventory_balances",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "dining_sessions",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "daily_number_sequences",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "bills",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "bill_items",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "bill_audits",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddPrimaryKey(
                name: "PK_daily_number_sequences",
                table: "daily_number_sequences",
                columns: new[] { "BranchId", "Kind", "DayKey" });

            migrationBuilder.CreateTable(
                name: "restaurants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Website = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    City = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    LogoUrl = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    CoverImageUrl = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_restaurants", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "branches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    City = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    MapUrl = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RestaurantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_branches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_branches_restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalTable: "restaurants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "restaurant_photos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    Url = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Caption = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    RestaurantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_restaurant_photos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_restaurant_photos_restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalTable: "restaurants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Existing rows predate tenancy, so backfill them into a default tenant.
            // A brand-new database has no legacy business data and stays tenant-free.
            migrationBuilder.Sql(
                """
                IF EXISTS (SELECT 1 FROM [waiter_tips])
                    OR EXISTS (SELECT 1 FROM [user_shifts])
                    OR EXISTS (SELECT 1 FROM [stock_transfers])
                    OR EXISTS (SELECT 1 FROM [stock_transfer_lines])
                    OR EXISTS (SELECT 1 FROM [stock_transactions])
                    OR EXISTS (SELECT 1 FROM [shifts])
                    OR EXISTS (SELECT 1 FROM [shift_exceptions])
                    OR EXISTS (SELECT 1 FROM [restaurant_tables])
                    OR EXISTS (SELECT 1 FROM [restaurant_settings])
                    OR EXISTS (SELECT 1 FROM [purchase_receipts])
                    OR EXISTS (SELECT 1 FROM [purchase_receipt_lines])
                    OR EXISTS (SELECT 1 FROM [payments])
                    OR EXISTS (SELECT 1 FROM [orders])
                    OR EXISTS (SELECT 1 FROM [order_items])
                    OR EXISTS (SELECT 1 FROM [order_cancellations])
                    OR EXISTS (SELECT 1 FROM [inventory_setting_audits])
                    OR EXISTS (SELECT 1 FROM [inventory_locations])
                    OR EXISTS (SELECT 1 FROM [inventory_balances])
                    OR EXISTS (SELECT 1 FROM [dining_sessions])
                    OR EXISTS (SELECT 1 FROM [daily_number_sequences])
                    OR EXISTS (SELECT 1 FROM [bills])
                    OR EXISTS (SELECT 1 FROM [bill_items])
                    OR EXISTS (SELECT 1 FROM [bill_audits])
                    OR EXISTS (SELECT 1 FROM [menu_items])
                    OR EXISTS (SELECT 1 FROM [menu_item_recipe_lines])
                    OR EXISTS (SELECT 1 FROM [menu_categories])
                    OR EXISTS (SELECT 1 FROM [inventory_items])
                    OR EXISTS (SELECT 1 FROM [inventory_item_units])
                    OR EXISTS (SELECT 1 FROM [inventory_categories])
                    OR EXISTS (SELECT 1 FROM [users])
                    OR EXISTS (SELECT 1 FROM [refresh_tokens])
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM [restaurants] WHERE [Id] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A01')
                        INSERT INTO [restaurants] ([Id], [Name], [Slug], [IsActive], [CreatedAt])
                        VALUES ('6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A01', N'Majete Corner', N'majete-corner', 1, GETUTCDATE());

                    IF NOT EXISTS (SELECT 1 FROM [branches] WHERE [Id] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02')
                        INSERT INTO [branches] ([Id], [RestaurantId], [Name], [Code], [IsActive], [CreatedAt])
                        VALUES ('6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02', '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A01', N'Main Branch', N'MAIN', 1, GETUTCDATE());
                END;

                UPDATE [waiter_tips] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [user_shifts] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [stock_transfers] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [stock_transfer_lines] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [stock_transactions] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [shifts] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [shift_exceptions] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [restaurant_tables] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [restaurant_settings] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [purchase_receipts] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [purchase_receipt_lines] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [payments] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [orders] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [order_items] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [order_cancellations] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [inventory_setting_audits] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [inventory_locations] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [inventory_balances] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [dining_sessions] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [daily_number_sequences] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [bills] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [bill_items] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [bill_audits] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] = '00000000-0000-0000-0000-000000000000';

                UPDATE [menu_items] SET [RestaurantId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A01' WHERE [RestaurantId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [menu_item_recipe_lines] SET [RestaurantId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A01' WHERE [RestaurantId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [menu_categories] SET [RestaurantId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A01' WHERE [RestaurantId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [inventory_items] SET [RestaurantId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A01' WHERE [RestaurantId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [inventory_item_units] SET [RestaurantId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A01' WHERE [RestaurantId] = '00000000-0000-0000-0000-000000000000';
                UPDATE [inventory_categories] SET [RestaurantId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A01' WHERE [RestaurantId] = '00000000-0000-0000-0000-000000000000';

                UPDATE [users] SET [RestaurantId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A01' WHERE [RestaurantId] IS NULL;
                UPDATE [users] SET [BranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [BranchId] IS NULL;
                UPDATE [refresh_tokens] SET [ActiveBranchId] = '6A3E9F70-2F4C-4C6E-9A4B-0C1D2E3F4A02' WHERE [ActiveBranchId] IS NULL;

                """);

            migrationBuilder.CreateIndex(
                name: "IX_waiter_tips_BranchId",
                table: "waiter_tips",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_users_BranchId",
                table: "users",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_users_RestaurantId",
                table: "users",
                column: "RestaurantId");

            migrationBuilder.CreateIndex(
                name: "IX_user_shifts_BranchId",
                table: "user_shifts",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_stock_transfers_BranchId_Reference",
                table: "stock_transfers",
                columns: new[] { "BranchId", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_transfer_lines_BranchId",
                table: "stock_transfer_lines",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_stock_transactions_BranchId",
                table: "stock_transactions",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_shifts_BranchId_Name",
                table: "shifts",
                columns: new[] { "BranchId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_shift_exceptions_BranchId",
                table: "shift_exceptions",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_restaurant_tables_BranchId_Number",
                table: "restaurant_tables",
                columns: new[] { "BranchId", "Number" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_restaurant_settings_BranchId",
                table: "restaurant_settings",
                column: "BranchId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_receipts_BranchId_Reference",
                table: "purchase_receipts",
                columns: new[] { "BranchId", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_receipt_lines_BranchId",
                table: "purchase_receipt_lines",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_payments_BranchId_ReceiptReference",
                table: "payments",
                columns: new[] { "BranchId", "ReceiptReference" },
                unique: true,
                filter: "[ReceiptReference] IS NOT NULL AND [Status] = 'Paid'");

            migrationBuilder.CreateIndex(
                name: "IX_orders_BranchId_OrderNumber",
                table: "orders",
                columns: new[] { "BranchId", "OrderNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_order_items_BranchId",
                table: "order_items",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_order_cancellations_BranchId",
                table: "order_cancellations",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_menu_items_RestaurantId_SKU",
                table: "menu_items",
                columns: new[] { "RestaurantId", "SKU" },
                unique: true,
                filter: "[SKU] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_menu_item_recipe_lines_RestaurantId",
                table: "menu_item_recipe_lines",
                column: "RestaurantId");

            migrationBuilder.CreateIndex(
                name: "IX_menu_categories_RestaurantId",
                table: "menu_categories",
                column: "RestaurantId");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_setting_audits_BranchId",
                table: "inventory_setting_audits",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_locations_BranchId_Code",
                table: "inventory_locations",
                columns: new[] { "BranchId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_items_RestaurantId_Sku",
                table: "inventory_items",
                columns: new[] { "RestaurantId", "Sku" },
                unique: true,
                filter: "[Sku] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_item_units_RestaurantId",
                table: "inventory_item_units",
                column: "RestaurantId");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_categories_RestaurantId_Name",
                table: "inventory_categories",
                columns: new[] { "RestaurantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_balances_BranchId",
                table: "inventory_balances",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_dining_sessions_BranchId",
                table: "dining_sessions",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_daily_number_sequences_BranchId",
                table: "daily_number_sequences",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_bills_BranchId_BillNumber",
                table: "bills",
                columns: new[] { "BranchId", "BillNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_bill_items_BranchId",
                table: "bill_items",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_bill_audits_BranchId",
                table: "bill_audits",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_branches_RestaurantId",
                table: "branches",
                column: "RestaurantId");

            migrationBuilder.CreateIndex(
                name: "IX_branches_RestaurantId_Code",
                table: "branches",
                columns: new[] { "RestaurantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_restaurant_photos_RestaurantId_SortOrder",
                table: "restaurant_photos",
                columns: new[] { "RestaurantId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_restaurants_Slug",
                table: "restaurants",
                column: "Slug",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_bill_audits_branches_BranchId",
                table: "bill_audits",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_bill_items_branches_BranchId",
                table: "bill_items",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_bills_branches_BranchId",
                table: "bills",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_dining_sessions_branches_BranchId",
                table: "dining_sessions",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_balances_branches_BranchId",
                table: "inventory_balances",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_categories_restaurants_RestaurantId",
                table: "inventory_categories",
                column: "RestaurantId",
                principalTable: "restaurants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_item_units_restaurants_RestaurantId",
                table: "inventory_item_units",
                column: "RestaurantId",
                principalTable: "restaurants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_items_restaurants_RestaurantId",
                table: "inventory_items",
                column: "RestaurantId",
                principalTable: "restaurants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_locations_branches_BranchId",
                table: "inventory_locations",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_setting_audits_branches_BranchId",
                table: "inventory_setting_audits",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_menu_categories_restaurants_RestaurantId",
                table: "menu_categories",
                column: "RestaurantId",
                principalTable: "restaurants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_menu_item_recipe_lines_restaurants_RestaurantId",
                table: "menu_item_recipe_lines",
                column: "RestaurantId",
                principalTable: "restaurants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_menu_items_restaurants_RestaurantId",
                table: "menu_items",
                column: "RestaurantId",
                principalTable: "restaurants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_order_cancellations_branches_BranchId",
                table: "order_cancellations",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_order_items_branches_BranchId",
                table: "order_items",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_orders_branches_BranchId",
                table: "orders",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_payments_branches_BranchId",
                table: "payments",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_purchase_receipt_lines_branches_BranchId",
                table: "purchase_receipt_lines",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_purchase_receipts_branches_BranchId",
                table: "purchase_receipts",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_restaurant_settings_branches_BranchId",
                table: "restaurant_settings",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_restaurant_tables_branches_BranchId",
                table: "restaurant_tables",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_shift_exceptions_branches_BranchId",
                table: "shift_exceptions",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_shifts_branches_BranchId",
                table: "shifts",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_stock_transactions_branches_BranchId",
                table: "stock_transactions",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_stock_transfer_lines_branches_BranchId",
                table: "stock_transfer_lines",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_stock_transfers_branches_BranchId",
                table: "stock_transfers",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_user_shifts_branches_BranchId",
                table: "user_shifts",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_users_branches_BranchId",
                table: "users",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_users_restaurants_RestaurantId",
                table: "users",
                column: "RestaurantId",
                principalTable: "restaurants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_waiter_tips_branches_BranchId",
                table: "waiter_tips",
                column: "BranchId",
                principalTable: "branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_bill_audits_branches_BranchId",
                table: "bill_audits");

            migrationBuilder.DropForeignKey(
                name: "FK_bill_items_branches_BranchId",
                table: "bill_items");

            migrationBuilder.DropForeignKey(
                name: "FK_bills_branches_BranchId",
                table: "bills");

            migrationBuilder.DropForeignKey(
                name: "FK_dining_sessions_branches_BranchId",
                table: "dining_sessions");

            migrationBuilder.DropForeignKey(
                name: "FK_inventory_balances_branches_BranchId",
                table: "inventory_balances");

            migrationBuilder.DropForeignKey(
                name: "FK_inventory_categories_restaurants_RestaurantId",
                table: "inventory_categories");

            migrationBuilder.DropForeignKey(
                name: "FK_inventory_item_units_restaurants_RestaurantId",
                table: "inventory_item_units");

            migrationBuilder.DropForeignKey(
                name: "FK_inventory_items_restaurants_RestaurantId",
                table: "inventory_items");

            migrationBuilder.DropForeignKey(
                name: "FK_inventory_locations_branches_BranchId",
                table: "inventory_locations");

            migrationBuilder.DropForeignKey(
                name: "FK_inventory_setting_audits_branches_BranchId",
                table: "inventory_setting_audits");

            migrationBuilder.DropForeignKey(
                name: "FK_menu_categories_restaurants_RestaurantId",
                table: "menu_categories");

            migrationBuilder.DropForeignKey(
                name: "FK_menu_item_recipe_lines_restaurants_RestaurantId",
                table: "menu_item_recipe_lines");

            migrationBuilder.DropForeignKey(
                name: "FK_menu_items_restaurants_RestaurantId",
                table: "menu_items");

            migrationBuilder.DropForeignKey(
                name: "FK_order_cancellations_branches_BranchId",
                table: "order_cancellations");

            migrationBuilder.DropForeignKey(
                name: "FK_order_items_branches_BranchId",
                table: "order_items");

            migrationBuilder.DropForeignKey(
                name: "FK_orders_branches_BranchId",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "FK_payments_branches_BranchId",
                table: "payments");

            migrationBuilder.DropForeignKey(
                name: "FK_purchase_receipt_lines_branches_BranchId",
                table: "purchase_receipt_lines");

            migrationBuilder.DropForeignKey(
                name: "FK_purchase_receipts_branches_BranchId",
                table: "purchase_receipts");

            migrationBuilder.DropForeignKey(
                name: "FK_restaurant_settings_branches_BranchId",
                table: "restaurant_settings");

            migrationBuilder.DropForeignKey(
                name: "FK_restaurant_tables_branches_BranchId",
                table: "restaurant_tables");

            migrationBuilder.DropForeignKey(
                name: "FK_shift_exceptions_branches_BranchId",
                table: "shift_exceptions");

            migrationBuilder.DropForeignKey(
                name: "FK_shifts_branches_BranchId",
                table: "shifts");

            migrationBuilder.DropForeignKey(
                name: "FK_stock_transactions_branches_BranchId",
                table: "stock_transactions");

            migrationBuilder.DropForeignKey(
                name: "FK_stock_transfer_lines_branches_BranchId",
                table: "stock_transfer_lines");

            migrationBuilder.DropForeignKey(
                name: "FK_stock_transfers_branches_BranchId",
                table: "stock_transfers");

            migrationBuilder.DropForeignKey(
                name: "FK_user_shifts_branches_BranchId",
                table: "user_shifts");

            migrationBuilder.DropForeignKey(
                name: "FK_users_branches_BranchId",
                table: "users");

            migrationBuilder.DropForeignKey(
                name: "FK_users_restaurants_RestaurantId",
                table: "users");

            migrationBuilder.DropForeignKey(
                name: "FK_waiter_tips_branches_BranchId",
                table: "waiter_tips");

            migrationBuilder.DropTable(
                name: "branches");

            migrationBuilder.DropTable(
                name: "restaurant_photos");

            migrationBuilder.DropTable(
                name: "restaurants");

            migrationBuilder.DropIndex(
                name: "IX_waiter_tips_BranchId",
                table: "waiter_tips");

            migrationBuilder.DropIndex(
                name: "IX_users_BranchId",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_users_RestaurantId",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_user_shifts_BranchId",
                table: "user_shifts");

            migrationBuilder.DropIndex(
                name: "IX_stock_transfers_BranchId_Reference",
                table: "stock_transfers");

            migrationBuilder.DropIndex(
                name: "IX_stock_transfer_lines_BranchId",
                table: "stock_transfer_lines");

            migrationBuilder.DropIndex(
                name: "IX_stock_transactions_BranchId",
                table: "stock_transactions");

            migrationBuilder.DropIndex(
                name: "IX_shifts_BranchId_Name",
                table: "shifts");

            migrationBuilder.DropIndex(
                name: "IX_shift_exceptions_BranchId",
                table: "shift_exceptions");

            migrationBuilder.DropIndex(
                name: "IX_restaurant_tables_BranchId_Number",
                table: "restaurant_tables");

            migrationBuilder.DropIndex(
                name: "IX_restaurant_settings_BranchId",
                table: "restaurant_settings");

            migrationBuilder.DropIndex(
                name: "IX_purchase_receipts_BranchId_Reference",
                table: "purchase_receipts");

            migrationBuilder.DropIndex(
                name: "IX_purchase_receipt_lines_BranchId",
                table: "purchase_receipt_lines");

            migrationBuilder.DropIndex(
                name: "IX_payments_BranchId_ReceiptReference",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "IX_orders_BranchId_OrderNumber",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "IX_order_items_BranchId",
                table: "order_items");

            migrationBuilder.DropIndex(
                name: "IX_order_cancellations_BranchId",
                table: "order_cancellations");

            migrationBuilder.DropIndex(
                name: "IX_menu_items_RestaurantId_SKU",
                table: "menu_items");

            migrationBuilder.DropIndex(
                name: "IX_menu_item_recipe_lines_RestaurantId",
                table: "menu_item_recipe_lines");

            migrationBuilder.DropIndex(
                name: "IX_menu_categories_RestaurantId",
                table: "menu_categories");

            migrationBuilder.DropIndex(
                name: "IX_inventory_setting_audits_BranchId",
                table: "inventory_setting_audits");

            migrationBuilder.DropIndex(
                name: "IX_inventory_locations_BranchId_Code",
                table: "inventory_locations");

            migrationBuilder.DropIndex(
                name: "IX_inventory_items_RestaurantId_Sku",
                table: "inventory_items");

            migrationBuilder.DropIndex(
                name: "IX_inventory_item_units_RestaurantId",
                table: "inventory_item_units");

            migrationBuilder.DropIndex(
                name: "IX_inventory_categories_RestaurantId_Name",
                table: "inventory_categories");

            migrationBuilder.DropIndex(
                name: "IX_inventory_balances_BranchId",
                table: "inventory_balances");

            migrationBuilder.DropIndex(
                name: "IX_dining_sessions_BranchId",
                table: "dining_sessions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_daily_number_sequences",
                table: "daily_number_sequences");

            migrationBuilder.DropIndex(
                name: "IX_daily_number_sequences_BranchId",
                table: "daily_number_sequences");

            migrationBuilder.DropIndex(
                name: "IX_bills_BranchId_BillNumber",
                table: "bills");

            migrationBuilder.DropIndex(
                name: "IX_bill_items_BranchId",
                table: "bill_items");

            migrationBuilder.DropIndex(
                name: "IX_bill_audits_BranchId",
                table: "bill_audits");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "waiter_tips");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "users");

            migrationBuilder.DropColumn(
                name: "RestaurantId",
                table: "users");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "user_shifts");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "stock_transfers");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "stock_transfer_lines");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "stock_transactions");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "shifts");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "shift_exceptions");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "restaurant_tables");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "restaurant_settings");

            migrationBuilder.DropColumn(
                name: "ActiveBranchId",
                table: "refresh_tokens");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "purchase_receipts");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "purchase_receipt_lines");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "order_items");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "order_cancellations");

            migrationBuilder.DropColumn(
                name: "RestaurantId",
                table: "menu_items");

            migrationBuilder.DropColumn(
                name: "RestaurantId",
                table: "menu_item_recipe_lines");

            migrationBuilder.DropColumn(
                name: "RestaurantId",
                table: "menu_categories");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "inventory_setting_audits");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "inventory_locations");

            migrationBuilder.DropColumn(
                name: "RestaurantId",
                table: "inventory_items");

            migrationBuilder.DropColumn(
                name: "RestaurantId",
                table: "inventory_item_units");

            migrationBuilder.DropColumn(
                name: "RestaurantId",
                table: "inventory_categories");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "inventory_balances");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "dining_sessions");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "daily_number_sequences");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "bills");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "bill_items");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "bill_audits");

            migrationBuilder.AddPrimaryKey(
                name: "PK_daily_number_sequences",
                table: "daily_number_sequences",
                columns: new[] { "Kind", "DayKey" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_transfers_Reference",
                table: "stock_transfers",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_shifts_Name",
                table: "shifts",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_restaurant_tables_Number",
                table: "restaurant_tables",
                column: "Number",
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_receipts_Reference",
                table: "purchase_receipts",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payments_ReceiptReference",
                table: "payments",
                column: "ReceiptReference",
                unique: true,
                filter: "[ReceiptReference] IS NOT NULL AND [Status] = 'Paid'");

            migrationBuilder.CreateIndex(
                name: "IX_orders_OrderNumber",
                table: "orders",
                column: "OrderNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_menu_items_SKU",
                table: "menu_items",
                column: "SKU",
                unique: true,
                filter: "[SKU] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_locations_Code",
                table: "inventory_locations",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_items_Sku",
                table: "inventory_items",
                column: "Sku",
                unique: true,
                filter: "[Sku] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_categories_Name",
                table: "inventory_categories",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_bills_BillNumber",
                table: "bills",
                column: "BillNumber",
                unique: true);
        }
    }
}
