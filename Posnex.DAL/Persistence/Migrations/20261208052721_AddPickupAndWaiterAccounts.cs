using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Posnex.DAL.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPickupAndWaiterAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "user_id",
                table: "restaurant_waiters",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "username",
                table: "restaurant_waiters",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "fulfillment",
                table: "orders",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "delivery");

            migrationBuilder.AddColumn<string>(
                name: "pickup_address",
                table: "orders",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "accepts_pickup",
                table: "businesses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "pickup_address",
                table: "businesses",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_restaurant_waiters_user_id",
                table: "restaurant_waiters",
                column: "user_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_restaurant_waiters_AspNetUsers_user_id",
                table: "restaurant_waiters",
                column: "user_id",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_restaurant_waiters_AspNetUsers_user_id",
                table: "restaurant_waiters");

            migrationBuilder.DropIndex(
                name: "IX_restaurant_waiters_user_id",
                table: "restaurant_waiters");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "restaurant_waiters");

            migrationBuilder.DropColumn(
                name: "username",
                table: "restaurant_waiters");

            migrationBuilder.DropColumn(
                name: "fulfillment",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "pickup_address",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "accepts_pickup",
                table: "businesses");

            migrationBuilder.DropColumn(
                name: "pickup_address",
                table: "businesses");
        }
    }
}
