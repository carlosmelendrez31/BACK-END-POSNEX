using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Posnex.DAL.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTransferPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "payment_method",
                table: "orders",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "cash");

            migrationBuilder.AddColumn<string>(
                name: "payment_rejection_reason",
                table: "orders",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "payment_reviewed_at",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payment_status",
                table: "orders",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "on_delivery");

            migrationBuilder.AddColumn<string>(
                name: "transfer_account",
                table: "orders",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "accepts_transfers",
                table: "businesses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "transfer_account",
                table: "businesses",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "payment_receipts",
                columns: table => new
                {
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    content_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    content = table.Column<byte[]>(type: "bytea", nullable: false),
                    size = table.Column<int>(type: "integer", nullable: false),
                    uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_receipts", x => x.order_id);
                    table.ForeignKey(
                        name: "FK_payment_receipts_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "payment_receipts");

            migrationBuilder.DropColumn(
                name: "payment_method",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "payment_rejection_reason",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "payment_reviewed_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "payment_status",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "transfer_account",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "accepts_transfers",
                table: "businesses");

            migrationBuilder.DropColumn(
                name: "transfer_account",
                table: "businesses");
        }
    }
}
