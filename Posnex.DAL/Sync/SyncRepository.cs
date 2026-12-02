using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Posnex.BLL.Common;
using Posnex.BLL.Sync;
using Posnex.DAL.Persistence;

namespace Posnex.DAL.Sync;

public sealed class SyncRepository(PosnexDbContext dbContext) : ISyncRepository
{
    // La función SQL espera llaves en snake_case.
    private static readonly JsonSerializerOptions PayloadJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task<IReadOnlyList<SyncOrderResult>> SyncOrdersAsync(
        Guid businessId, Guid userId, IReadOnlyList<SyncOrderCommand> orders, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(orders.Select(ToPayload), PayloadJson);

        try
        {
            // fn_sync_orders es idempotente: unique (business_id, client_request_id) evita duplicados.
            var raw = await dbContext.Database
                .SqlQuery<string>($"select fn_sync_orders({businessId}, {userId}, {payload}::jsonb)::text as \"Value\"")
                .SingleAsync(cancellationToken);

            return Parse(raw);
        }
        catch (Exception ex) when (IsForbidden(ex))
        {
            throw new BusinessAccessDeniedException();
        }
    }

    private static OrderPayload ToPayload(SyncOrderCommand order) => new(
        order.ClientRequestId,
        order.Kind.ToString().ToLowerInvariant(),   // 'sale' | 'delivery'
        order.CapturedAt.ToUniversalTime(),
        "offline",
        order.CustomerName,
        order.CustomerPhone,
        order.DropoffAddress is null
            ? null
            : new AddressPayload(
                order.DropoffAddress.Street,
                order.DropoffAddress.City,
                order.DropoffAddress.State,
                order.DropoffAddress.ZipCode,
                order.DropoffAddress.Country,
                order.DropoffAddress.Latitude,
                order.DropoffAddress.Longitude,
                order.DropoffAddress.Notes),
        order.Items.Select(i => new ItemPayload(i.ProductId, i.Quantity, i.UnitPrice)).ToArray());

    private static IReadOnlyList<SyncOrderResult> Parse(string raw)
    {
        using var doc = JsonDocument.Parse(raw);
        var results = new List<SyncOrderResult>();

        foreach (var e in doc.RootElement.EnumerateArray())
        {
            Guid? orderId = e.TryGetProperty("order_id", out var oid) && oid.ValueKind == JsonValueKind.String
                ? oid.GetGuid()
                : null;
            var reason = e.TryGetProperty("reason", out var r) && r.ValueKind == JsonValueKind.String
                ? r.GetString()
                : null;

            var conflicts = new List<SyncConflictInfo>();
            if (e.TryGetProperty("conflicts", out var cs) && cs.ValueKind == JsonValueKind.Array)
                foreach (var c in cs.EnumerateArray())
                    conflicts.Add(new SyncConflictInfo(c.GetProperty("type").GetString()!, c.GetProperty("details").Clone()));

            results.Add(new SyncOrderResult(
                Guid.Parse(e.GetProperty("client_request_id").GetString()!),
                Enum.Parse<SyncOrderStatus>(e.GetProperty("status").GetString()!, ignoreCase: true),
                orderId,
                reason,
                conflicts));
        }

        return results;
    }

    private static bool IsForbidden(Exception ex) =>
        ex is PostgresException { SqlState: PostgresErrorCodes.InsufficientPrivilege }
        || ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.InsufficientPrivilege };

    private sealed record OrderPayload(
        Guid ClientRequestId,
        string Kind,
        DateTimeOffset CapturedAt,
        string Origin,
        string? CustomerName,
        string? CustomerPhone,
        AddressPayload? DropoffAddress,
        IReadOnlyList<ItemPayload> Items);

    private sealed record ItemPayload(Guid ProductId, int Quantity, decimal UnitPrice);

    private sealed record AddressPayload(
        string Street,
        string City,
        string State,
        [property: JsonPropertyName("zip")] string ZipCode,
        string Country,
        [property: JsonPropertyName("lat")] decimal? Latitude,
        [property: JsonPropertyName("lng")] decimal? Longitude,
        string? Notes);
}
