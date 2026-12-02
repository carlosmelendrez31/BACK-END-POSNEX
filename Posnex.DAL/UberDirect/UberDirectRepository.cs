using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using Posnex.BLL.Common;
using Posnex.BLL.UberDirect;
using Posnex.DAL.Persistence;

namespace Posnex.DAL.UberDirect;

public sealed class UberDirectRepository(PosnexDbContext dbContext) : IUberDirectRepository
{
    private static readonly JsonSerializerOptions AddressJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public Task<UberOrderForDelivery?> GetOrderAsync(
        Guid businessId, Guid userId, Guid orderId, CancellationToken cancellationToken) =>
        WithConnectionAsync(async connection =>
        {
            await AssertMemberAsync(connection, businessId, userId, cancellationToken);

            await using var command = new NpgsqlCommand(
                """
                SELECT id, kind, customer_name, customer_phone, dropoff_address::text
                FROM orders
                WHERE business_id = $1 AND id = $2
                """,
                connection);
            command.Parameters.AddWithValue(businessId);
            command.Parameters.AddWithValue(orderId);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken)) return null;

            var dropoff = reader.IsDBNull(4)
                ? null
                : JsonSerializer.Deserialize<PersistedAddress>(reader.GetString(4), AddressJson);
            var address = dropoff is null
                ? null
                : new UberAddress(
                    dropoff.Street ?? string.Empty,
                    dropoff.Street2,
                    dropoff.City ?? string.Empty,
                    dropoff.State ?? string.Empty,
                    dropoff.Zip ?? dropoff.LegacyZipCode ?? string.Empty,
                    dropoff.Country ?? string.Empty,
                    dropoff.Latitude ?? dropoff.LegacyLatitude,
                    dropoff.Longitude ?? dropoff.LegacyLongitude,
                    dropoff.Notes);

            return new UberOrderForDelivery(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                address);
        }, cancellationToken);

    public Task<Guid> SaveQuoteAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        UberProviderQuote quote,
        CancellationToken cancellationToken) =>
        WithConnectionAsync(async connection =>
        {
            await AssertMemberAsync(connection, businessId, userId, cancellationToken);
            await using var command = new NpgsqlCommand(
                """
                INSERT INTO delivery_quotes
                    (business_id, order_id, uber_quote_id, fee_cents, currency, expires_at, dropoff_eta)
                SELECT $1, o.id, $3, $4, $5, $6, $7
                FROM orders o
                WHERE o.business_id = $1 AND o.id = $2 AND o.kind = 'delivery'
                RETURNING id
                """,
                connection);
            command.Parameters.AddWithValue(businessId);
            command.Parameters.AddWithValue(orderId);
            command.Parameters.AddWithValue(quote.UberQuoteId);
            command.Parameters.AddWithValue(quote.FeeCents);
            command.Parameters.AddWithValue(quote.Currency);
            command.Parameters.AddWithValue(quote.ExpiresAt);
            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.TimestampTz,
                Value = quote.DropoffEta is null ? DBNull.Value : quote.DropoffEta.Value
            });

            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result is Guid id
                ? id
                : throw new InvalidOperationException("No se guardó la cotización para el pedido.");
        }, cancellationToken);

    public Task<string?> GetUberQuoteIdAsync(
        Guid businessId, Guid userId, Guid orderId, Guid quoteId, CancellationToken cancellationToken) =>
        WithConnectionAsync(async connection =>
        {
            await AssertMemberAsync(connection, businessId, userId, cancellationToken);
            await using var command = new NpgsqlCommand(
                """
                SELECT q.uber_quote_id
                FROM delivery_quotes q
                JOIN orders o ON o.id = q.order_id AND o.business_id = q.business_id
                WHERE q.business_id = $1
                  AND q.order_id = $2
                  AND q.id = $3
                  AND q.expires_at > now()
                """,
                connection);
            command.Parameters.AddWithValue(businessId);
            command.Parameters.AddWithValue(orderId);
            command.Parameters.AddWithValue(quoteId);

            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result as string;
        }, cancellationToken);

    public Task<Guid> SaveDeliveryAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        Guid quoteId,
        UberProviderDelivery delivery,
        CancellationToken cancellationToken) =>
        WithConnectionAsync(async connection =>
        {
            await using var command = new NpgsqlCommand(
                """
                SELECT fn_save_delivery($1, $2, $3, $4, $5, $6, $7, $8, $9)
                """,
                connection);
            command.Parameters.AddWithValue(businessId);
            command.Parameters.AddWithValue(userId);
            command.Parameters.AddWithValue(orderId);
            command.Parameters.AddWithValue(quoteId);
            command.Parameters.AddWithValue(delivery.UberDeliveryId);
            command.Parameters.AddWithValue(delivery.UberStatus);
            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Text,
                Value = delivery.TrackingUrl is null ? DBNull.Value : delivery.TrackingUrl
            });
            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Integer,
                Value = delivery.FeeCents is null ? DBNull.Value : delivery.FeeCents.Value
            });
            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Text,
                Value = delivery.Currency is null ? DBNull.Value : delivery.Currency
            });

            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result is Guid id
                ? id
                : throw new InvalidOperationException("Uber Direct no devolvió un identificador local de entrega.");
        }, cancellationToken);

    public Task<UberDelivery?> GetDeliveryAsync(
        Guid businessId, Guid userId, Guid orderId, CancellationToken cancellationToken) =>
        WithConnectionAsync(async connection =>
        {
            await AssertMemberAsync(connection, businessId, userId, cancellationToken);
            await using var command = new NpgsqlCommand(
                """
                SELECT id, order_id, uber_delivery_id, status, uber_status, tracking_url,
                       fee_cents, currency, delivered_at, updated_at, courier::text
                FROM deliveries
                WHERE business_id = $1 AND order_id = $2
                ORDER BY created_at DESC
                LIMIT 1
                """,
                connection);
            command.Parameters.AddWithValue(businessId);
            command.Parameters.AddWithValue(orderId);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken)) return null;

            return new UberDelivery(
                reader.GetGuid(0),
                reader.GetGuid(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetInt32(6),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetFieldValue<DateTimeOffset>(8),
                reader.GetFieldValue<DateTimeOffset>(9),
                reader.IsDBNull(10) ? null : reader.GetString(10));
        }, cancellationToken);

    public Task<string> ApplyWebhookAsync(UberWebhookEvent webhookEvent, CancellationToken cancellationToken) =>
        WithConnectionAsync(async connection =>
        {
            await using var command = new NpgsqlCommand(
                """
                SELECT fn_apply_delivery_event($1, $2, $3, $4, $5, $6::jsonb, $7::jsonb)::text
                """,
                connection);
            command.Parameters.AddWithValue(webhookEvent.UberDeliveryId);
            command.Parameters.AddWithValue(webhookEvent.DedupeKey);
            command.Parameters.AddWithValue(webhookEvent.UberStatus);
            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.TimestampTz,
                Value = webhookEvent.OccurredAt is null ? DBNull.Value : webhookEvent.OccurredAt.Value
            });
            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Text,
                Value = webhookEvent.TrackingUrl is null ? DBNull.Value : webhookEvent.TrackingUrl
            });
            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Jsonb,
                Value = webhookEvent.CourierJson is null ? DBNull.Value : webhookEvent.CourierJson
            });
            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Jsonb,
                Value = webhookEvent.PayloadJson
            });

            return (string?)await command.ExecuteScalarAsync(cancellationToken)
                ?? throw new InvalidOperationException("La función de webhook no devolvió resultado.");
        }, cancellationToken);

    private async Task<T> WithConnectionAsync<T>(
        Func<NpgsqlConnection, Task<T>> action,
        CancellationToken cancellationToken)
    {
        var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere) await connection.OpenAsync(cancellationToken);

        try
        {
            return await action(connection);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.InsufficientPrivilege)
        {
            throw new BusinessAccessDeniedException();
        }
        finally
        {
            if (openedHere) await connection.CloseAsync();
        }
    }

    private static async Task AssertMemberAsync(
        NpgsqlConnection connection,
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT fn_assert_member($1, $2)", connection);
        command.Parameters.AddWithValue(businessId);
        command.Parameters.AddWithValue(userId);
        await command.ExecuteScalarAsync(cancellationToken);
    }

    private sealed record PersistedAddress(
        [property: JsonPropertyName("street")] string? Street,
        [property: JsonPropertyName("street2")] string? Street2,
        [property: JsonPropertyName("city")] string? City,
        [property: JsonPropertyName("state")] string? State,
        [property: JsonPropertyName("zip")] string? Zip,
        [property: JsonPropertyName("zip_code")] string? LegacyZipCode,
        [property: JsonPropertyName("country")] string? Country,
        [property: JsonPropertyName("lat")] decimal? Latitude,
        [property: JsonPropertyName("latitude")] decimal? LegacyLatitude,
        [property: JsonPropertyName("lng")] decimal? Longitude,
        [property: JsonPropertyName("longitude")] decimal? LegacyLongitude,
        [property: JsonPropertyName("notes")] string? Notes);
}
