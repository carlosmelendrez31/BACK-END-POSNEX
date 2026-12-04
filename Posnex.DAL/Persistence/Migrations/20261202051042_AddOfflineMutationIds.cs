using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Posnex.DAL.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOfflineMutationIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "client_request_id",
                table: "stock_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "client_request_id",
                table: "products",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_business_id_client_request_id",
                table: "stock_movements",
                columns: new[] { "business_id", "client_request_id" },
                unique: true,
                filter: "client_request_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_products_business_id_client_request_id",
                table: "products",
                columns: new[] { "business_id", "client_request_id" },
                unique: true,
                filter: "client_request_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_stock_movements_business_id_client_request_id",
                table: "stock_movements");

            migrationBuilder.DropIndex(
                name: "IX_products_business_id_client_request_id",
                table: "products");

            migrationBuilder.DropColumn(
                name: "client_request_id",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "client_request_id",
                table: "products");
        }
    }
}
