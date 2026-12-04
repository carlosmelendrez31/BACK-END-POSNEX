using System.Text.Json;
using Posnex.BLL.Sync;

namespace Posnex.Api.Contracts.Sync;

public sealed record SyncConflictResponse(string Type, JsonElement Details);

/// <summary>Status: created | duplicate | conflict | rejected. "duplicate" cuenta como éxito para la cola.</summary>
public sealed record SyncOrderResultResponse(
    Guid ClientRequestId,
    string Status,
    Guid? OrderId,
    string? Reason,
    IReadOnlyList<SyncConflictResponse> Conflicts)
{
    public static SyncOrderResultResponse From(SyncOrderResult result) => new(
        result.ClientRequestId,
        result.Status.ToString().ToLowerInvariant(),
        result.OrderId,
        result.Reason,
        result.Conflicts.Select(c => new SyncConflictResponse(c.Type, c.Details)).ToArray());
}
