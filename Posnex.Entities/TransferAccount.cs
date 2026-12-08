using System.Text.Json.Serialization;

namespace Posnex.Entities;

/// <summary>Cuenta a la que el cliente transfiere. Se guarda en el negocio y se copia en cada pedido.</summary>
public sealed record TransferAccount(
    [property: JsonPropertyName("clabe")] string Clabe,
    [property: JsonPropertyName("bank")] string Bank,
    [property: JsonPropertyName("holder")] string Holder)
{
    /// <summary>Revisa el dígito de control de la CLABE (pesos 3, 7, 1), igual que los bancos.</summary>
    public static bool IsValidClabe(string clabe)
    {
        if (clabe.Length != 18 || !clabe.All(char.IsAsciiDigit)) return false;
        int[] weights = [3, 7, 1];
        var sum = 0;
        for (var index = 0; index < 17; index++)
            sum += (clabe[index] - '0') * weights[index % 3] % 10;
        return (10 - sum % 10) % 10 == clabe[17] - '0';
    }
}
