
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Posnex.DAL.Persistence.Migrations
{
    public partial class AddOrderPayments : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "order_payments",
                columns: table => new
                {
                    id = table.Column<Guid>(
                        type: "uuid",
                        nullable: false),

                    order_id = table.Column<Guid>(
                        type: "uuid",
                        nullable: false),

                    method = table.Column<string>(
                        type: "character varying(16)",
                        maxLength: 16,
                        nullable: false),

                    amount = table.Column<decimal>(
                        type: "numeric(12,2)",
                        precision: 12,
                        scale: 2,
                        nullable: false),

                    reference = table.Column<string>(
                        type: "text",
                        nullable: true),

                    created_at = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_order_payments",
                        x => x.id);

                    table.ForeignKey(
                        name: "FK_order_payments_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_order_payments_order_id",
                table: "order_payments",
                column: "order_id");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "order_payments");
        }
    }
}
