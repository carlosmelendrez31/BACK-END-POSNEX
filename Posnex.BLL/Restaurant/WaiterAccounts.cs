using System.Text.RegularExpressions;
using Posnex.BLL.Businesses;

namespace Posnex.BLL.Restaurant;

public static partial class WaiterAccounts
{
    /// <summary>Marca que lleva la sesión de un mesero; con ella solo entra a las rutas de comandas.</summary>
    public const string ClaimType = "posnex_waiter";

    /// <summary>Usuario en minúsculas, sin arroba para que nunca choque con el correo de un dueño.</summary>
    public static string? NormalizeUsername(string? username)
    {
        if (string.IsNullOrWhiteSpace(username)) return null;
        var value = username.Trim().ToLowerInvariant();
        return UsernamePattern().IsMatch(value)
            ? value
            : throw new BusinessValidationException(
                "El usuario debe tener de 3 a 30 letras, números, punto, guion o guion bajo, sin espacios.");
    }

    [GeneratedRegex("^[a-z0-9._-]{3,30}$")]
    private static partial Regex UsernamePattern();
}
