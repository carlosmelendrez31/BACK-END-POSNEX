using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Posnex.DAL.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SyncOperationalOrderModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "kitchen_note",
                table: "orders",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "table_name",
                table: "orders",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "waiter_id",
                table: "orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "waiter_name",
                table: "orders",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "restaurant_waiters",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_restaurant_waiters", x => x.id);
                    table.ForeignKey(
                        name: "FK_restaurant_waiters_businesses_business_id",
                        column: x => x.business_id,
                        principalTable: "businesses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_orders_business_id_waiter_id",
                table: "orders",
                columns: new[] { "business_id", "waiter_id" });

            migrationBuilder.CreateIndex(
                name: "IX_orders_waiter_id",
                table: "orders",
                column: "waiter_id");

            migrationBuilder.CreateIndex(
                name: "IX_restaurant_waiters_business_id_is_active",
                table: "restaurant_waiters",
                columns: new[] { "business_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_restaurant_waiters_business_id_name",
                table: "restaurant_waiters",
                columns: new[] { "business_id", "name" });

            migrationBuilder.AddForeignKey(
                name: "FK_orders_restaurant_waiters_waiter_id",
                table: "orders",
                column: "waiter_id",
                principalTable: "restaurant_waiters",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_orders_restaurant_waiters_waiter_id",
                table: "orders");

            migrationBuilder.DropTable(
                name: "restaurant_waiters");

            migrationBuilder.DropIndex(
                name: "IX_orders_business_id_waiter_id",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "IX_orders_waiter_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "kitchen_note",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "table_name",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "waiter_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "waiter_name",
                table: "orders");
        }
    }
}
