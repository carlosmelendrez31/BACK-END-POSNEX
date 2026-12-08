using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Posnex.DAL.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWaiterCharging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "collected_by_waiter_id",
                table: "order_payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "waiters_can_charge",
                table: "businesses",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "collected_by_waiter_id",
                table: "order_payments");

            migrationBuilder.DropColumn(
                name: "waiters_can_charge",
                table: "businesses");
        }
    }
}
