using System;
using System.IO;
using System.Reflection;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Posnex.DAL.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OfflineDeliveryAndSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(ReadSqlResource(
                "Posnex.DAL.Persistence.Migrations.Scripts.OfflineDeliveryAndSync.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP FUNCTION IF EXISTS fn_apply_delivery_event(text, text, text, timestamp with time zone, text, jsonb, jsonb);
                DROP FUNCTION IF EXISTS fn_save_delivery(uuid, uuid, uuid, uuid, text, text, text, integer, text);
                DROP FUNCTION IF EXISTS fn_advance_delivery(uuid, text, text, jsonb, timestamp with time zone);
                DROP FUNCTION IF EXISTS fn_delivery_rank(text);
                DROP FUNCTION IF EXISTS fn_map_uber_status(text);
                DROP FUNCTION IF EXISTS fn_sync_orders(uuid, uuid, jsonb);
                DROP FUNCTION IF EXISTS fn_sync_order(uuid, uuid, jsonb);
                DROP FUNCTION IF EXISTS fn_catalog_changes(uuid, uuid, timestamp with time zone);
                DROP FUNCTION IF EXISTS fn_assert_member(uuid, uuid);

                DROP TABLE IF EXISTS delivery_events;
                DROP TABLE IF EXISTS deliveries;
                DROP TABLE IF EXISTS delivery_quotes;
                DROP TABLE IF EXISTS sync_conflicts;
                DROP TABLE IF EXISTS order_items;
                DROP TABLE IF EXISTS orders;
                DROP TABLE IF EXISTS products;
                """);
        }

        private static string ReadSqlResource(string resourceName)
        {
            using var stream = typeof(OfflineDeliveryAndSync).GetTypeInfo().Assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Migration SQL resource '{resourceName}' was not found.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }
}
