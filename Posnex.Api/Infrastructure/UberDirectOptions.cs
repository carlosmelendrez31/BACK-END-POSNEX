namespace Posnex.Api.Infrastructure;

public sealed class UberDirectOptions
{
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string? CustomerId { get; set; }
    public string? WebhookSigningKey { get; set; }
}
