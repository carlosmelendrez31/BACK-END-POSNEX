namespace Posnex.Entities;

public sealed class Business
{
    private Business() { }

    public Business(
        Guid id,
        string name,
        BusinessType type,
        string primaryColor,
        string secondaryColor,
        string? logoUrl,
        DateTimeOffset now,
        string accentColor = DefaultAccentColor,
        string theme = DefaultTheme)
    {
        Id = id;
        AccentColor = accentColor;
        Theme = theme;
        Name = name;
        Type = type;
        PrimaryColor = primaryColor;
        SecondaryColor = secondaryColor;
        LogoUrl = logoUrl;
        CreatedAt = now;
        UpdatedAt = now;
        IsDeleted = false;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public BusinessType Type { get; private set; }
    public string PrimaryColor { get; private set; } = "#304D3D";
    public string SecondaryColor { get; private set; } = "#E6C98B";
    public string? LogoUrl { get; private set; }
    public const string DefaultAccentColor = "#8D7350";
    public const string DefaultTheme = "light";
    /// <summary>Color de los detalles de la interfaz (menú activo, resaltados).</summary>
    public string AccentColor { get; private set; } = DefaultAccentColor;
    /// <summary>Tema de la aplicación: <c>light</c> o <c>dark</c>.</summary>
    public string Theme { get; private set; } = DefaultTheme;

    /// <summary>Código del link público para pedir. Sin código, el negocio no recibe pedidos de invitados.</summary>
    public string? OrderLinkCode { get; private set; }

    /// <summary>Si el cliente puede pagar por transferencia al pedir en línea.</summary>
    public bool AcceptsTransfers { get; private set; }

    /// <summary>Restaurante: si el mesero puede cobrar en la mesa. Si no, se cobra en caja.</summary>
    public bool WaitersCanCharge { get; private set; }
    /// <summary>Se conserva aunque se apaguen las transferencias, para no volver a escribirla.</summary>
    public TransferAccount? TransferAccount { get; private set; }

    /// <summary>Si el cliente puede pasar a recoger su pedido en línea.</summary>
    public bool AcceptsPickup { get; private set; }
    /// <summary>Dónde se recoge. Se muestra en el menú público.</summary>
    public string? PickupAddress { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public ICollection<BusinessMembership> Memberships { get; } = new List<BusinessMembership>();

    public void UpdateBranding(
        string name,
        string primaryColor,
        string secondaryColor,
        string? logoUrl,
        DateTimeOffset now,
        string? accentColor = null,
        string? theme = null)
    {
        Name = name;
        PrimaryColor = primaryColor;
        SecondaryColor = secondaryColor;
        LogoUrl = logoUrl;
        // Los clientes anteriores no mandan acento ni tema: se conserva lo guardado.
        AccentColor = accentColor ?? AccentColor;
        Theme = theme ?? Theme;
        UpdatedAt = now;
    }

    public void SetOrderLinkCode(string? code, DateTimeOffset now)
    {
        OrderLinkCode = code;
        UpdatedAt = now;
    }

    public void UpdateTransferSettings(bool acceptsTransfers, TransferAccount? account, DateTimeOffset now)
    {
        if (acceptsTransfers && account is null)
            throw new ArgumentException("Para aceptar transferencias escribe la CLABE, el banco y el titular.");
        if (account is not null && !TransferAccount.IsValidClabe(account.Clabe))
            throw new ArgumentException("La CLABE no es válida.");
        AcceptsTransfers = acceptsTransfers;
        TransferAccount = account;
        UpdatedAt = now;
    }

    public void SetWaitersCanCharge(bool allowed, DateTimeOffset now)
    {
        WaitersCanCharge = allowed;
        UpdatedAt = now;
    }

    public void UpdatePickupSettings(bool acceptsPickup, string? pickupAddress, DateTimeOffset now)
    {
        if (acceptsPickup && string.IsNullOrWhiteSpace(pickupAddress))
            throw new ArgumentException("Para que pasen a recoger escribe la dirección del negocio.");
        AcceptsPickup = acceptsPickup;
        PickupAddress = string.IsNullOrWhiteSpace(pickupAddress) ? null : pickupAddress.Trim();
        UpdatedAt = now;
    }

    public void SoftDelete(DateTimeOffset now)
    {
        IsDeleted = true;
        UpdatedAt = now;
    }
}
