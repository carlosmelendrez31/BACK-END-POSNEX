
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Posnex.DAL.Persistence.Migrations
{
    public partial class AddOrderFolioSubtotalDiscount : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "discount",
                table: "orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "folio",
                table: "orders",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "subtotal",
                table: "orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // Conserva los importes de las ventas existentes
            // y asigna un folio único por negocio.
            migrationBuilder.Sql(
                """
                WITH numbered_orders AS (
                    SELECT
                        id,
                        ROW_NUMBER() OVER (
                            PARTITION BY business_id
                            ORDER BY created_at, id
                        ) AS row_number
                    FROM orders
                )
                UPDATE orders AS o
                SET
                    subtotal = o.total,
                    discount = 0,
                    folio = 'LEG-' || LPAD(n.row_number::text, 12, '0')
                FROM numbered_orders AS n
                WHERE n.id = o.id;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_orders_business_id_folio",
                table: "orders",
                columns: new[] { "business_id", "folio" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_orders_business_id_folio",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "discount",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "folio",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "subtotal",
                table: "orders");
        }
    }
}

