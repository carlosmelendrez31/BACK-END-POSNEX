
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Posnex.DAL.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogInventory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "categories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_categories", x => x.id);
                    table.ForeignKey(
                        "FK_categories_businesses_business_id",
                        x => x.business_id,
                        "businesses",
                        "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                "IX_categories_business_id_name",
                "categories",
                new[] { "business_id", "name" },
                unique: true,
                filter: "is_deleted = FALSE");

            // products predates EF migrations in some POSNEX databases.
            // Extend it in place and preserve its existing rows.
            migrationBuilder.AddColumn<Guid>(
                "category_id",
                "products",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                "brand",
                "products",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                "barcode",
                "products",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                "cost",
                "products",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                "minimum_stock",
                "products",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                "image_url",
                "products",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                "is_deleted",
                "products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                """
                UPDATE products
                SET sku = 'LEGACY-' || replace(id::text, '-', '')
                WHERE sku IS NULL OR btrim(sku) = '';

                INSERT INTO categories (
                    id,
                    business_id,
                    name,
                    description,
                    created_at,
                    updated_at,
                    is_deleted
                )
                SELECT
                    gen_random_uuid(),
                    business_id,
                    'General',
                    NULL,
                    now(),
                    now(),
                    FALSE
                FROM products
                GROUP BY business_id
                ON CONFLICT (business_id, name)
                    WHERE is_deleted = FALSE
                DO NOTHING;

                UPDATE products AS product
                SET
                    category_id = category.id,
                    is_deleted = FALSE
                FROM categories AS category
                WHERE category.business_id = product.business_id
                  AND category.name = 'General'
                  AND category.is_deleted = FALSE
                  AND product.category_id IS NULL;
                """);

            migrationBuilder.AlterColumn<Guid>(
                "category_id",
                "products",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                "sku",
                "products",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                "FK_products_categories_category_id",
                "products",
                "category_id",
                "categories",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.CreateIndex(
                "IX_products_business_id_barcode",
                "products",
                new[] { "business_id", "barcode" },
                unique: true,
                filter: "barcode IS NOT NULL AND is_deleted = FALSE");

            migrationBuilder.CreateIndex(
                "IX_products_business_id_category_id",
                "products",
                new[] { "business_id", "category_id" });

            migrationBuilder.CreateIndex(
                "IX_products_business_id_sku",
                "products",
                new[] { "business_id", "sku" },
                unique: true,
                filter: "is_deleted = FALSE");

            migrationBuilder.CreateTable(
                name: "stock_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    quantity_delta = table.Column<int>(type: "integer", nullable: false),
                    stock_before = table.Column<int>(type: "integer", nullable: false),
                    stock_after = table.Column<int>(type: "integer", nullable: false),
                    note = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_movements", x => x.id);

                    table.ForeignKey(
                        "FK_stock_movements_AspNetUsers_user_id",
                        x => x.user_id,
                        "AspNetUsers",
                        "Id",
                        onDelete: ReferentialAction.Restrict);

                    table.ForeignKey(
                        "FK_stock_movements_businesses_business_id",
                        x => x.business_id,
                        "businesses",
                        "id",
                        onDelete: ReferentialAction.Restrict);

                    table.ForeignKey(
                        "FK_stock_movements_products_product_id",
                        x => x.product_id,
                        "products",
                        "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                "IX_stock_movements_business_id_product_id_created_at",
                "stock_movements",
                new[] { "business_id", "product_id", "created_at" });

            migrationBuilder.CreateIndex(
                "IX_stock_movements_product_id",
                "stock_movements",
                "product_id");

            migrationBuilder.CreateIndex(
                "IX_stock_movements_user_id",
                "stock_movements",
                "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable("stock_movements");

            migrationBuilder.DropIndex(
                "IX_products_business_id_barcode",
                "products");

            migrationBuilder.DropIndex(
                "IX_products_business_id_category_id",
                "products");

            migrationBuilder.DropIndex(
                "IX_products_business_id_sku",
                "products");

            migrationBuilder.DropForeignKey(
                "FK_products_categories_category_id",
                "products");

            migrationBuilder.DropColumn("category_id", "products");
            migrationBuilder.DropColumn("brand", "products");
            migrationBuilder.DropColumn("barcode", "products");
            migrationBuilder.DropColumn("cost", "products");
            migrationBuilder.DropColumn("minimum_stock", "products");
            migrationBuilder.DropColumn("image_url", "products");
            migrationBuilder.DropColumn("is_deleted", "products");

            migrationBuilder.AlterColumn<string>(
                "sku",
                "products",
                type: "character varying",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);

            migrationBuilder.DropTable("categories");
        }
    }
}
