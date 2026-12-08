using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Posnex.BLL.Businesses;
using Posnex.BLL.Restaurant;

namespace Posnex.Api.Infrastructure;

/// <summary>Cuentas de Identity para meseros: entran con usuario (sin correo) y solo ven comandas.</summary>
public sealed class WaiterAccountService(UserManager<IdentityUser<Guid>> users) : IWaiterAccountService
{
    public async Task<Guid> CreateAsync(string username, string password, CancellationToken cancellationToken)
    {
        if (await users.FindByNameAsync(username) is not null)
            throw new BusinessValidationException("Ese usuario ya existe. Elige otro.");

        var user = new IdentityUser<Guid>
        {
            Id = Guid.NewGuid(),
            UserName = username,
            // Identity pide correo único; el mesero no tiene, así que lleva uno que nunca recibe nada.
            Email = $"{Guid.NewGuid():N}@meseros.posnex.invalid",
            EmailConfirmed = true,
            LockoutEnabled = true
        };
        Check(await users.CreateAsync(user, password));
        var claim = await users.AddClaimAsync(user, new Claim(WaiterAccounts.ClaimType, "1"));
        if (!claim.Succeeded)
        {
            await users.DeleteAsync(user);
            Check(claim);
        }
        return user.Id;
    }

    public async Task RenameAsync(Guid userId, string username, CancellationToken cancellationToken)
    {
        var user = await Find(userId);
        var other = await users.FindByNameAsync(username);
        if (other is not null && other.Id != userId)
            throw new BusinessValidationException("Ese usuario ya existe. Elige otro.");
        Check(await users.SetUserNameAsync(user, username));
    }

    public async Task SetPasswordAsync(Guid userId, string password, CancellationToken cancellationToken)
    {
        var user = await Find(userId);
        var token = await users.GeneratePasswordResetTokenAsync(user);
        Check(await users.ResetPasswordAsync(user, token, password));
        // Las sesiones abiertas con la contraseña anterior ya no se renuevan.
        await users.UpdateSecurityStampAsync(user);
    }

    public async Task SetActiveAsync(Guid userId, bool active, CancellationToken cancellationToken)
    {
        var user = await Find(userId);
        await users.SetLockoutEnabledAsync(user, true);
        Check(await users.SetLockoutEndDateAsync(user, active ? null : DateTimeOffset.MaxValue));
        if (!active) await users.UpdateSecurityStampAsync(user);
    }

    public async Task DeleteAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await users.FindByIdAsync(userId.ToString()) is { } user)
            await users.DeleteAsync(user);
    }

    private async Task<IdentityUser<Guid>> Find(Guid userId) =>
        await users.FindByIdAsync(userId.ToString())
        ?? throw new BusinessValidationException("La cuenta del mesero ya no existe.");

    private static void Check(IdentityResult result)
    {
        if (result.Succeeded) return;
        var codes = result.Errors.Select(error => error.Code).ToHashSet();
        throw new BusinessValidationException(
            codes.Contains("DuplicateUserName") ? "Ese usuario ya existe. Elige otro."
            : codes.Any(code => code.StartsWith("Password", StringComparison.Ordinal))
                ? "La contraseña debe tener al menos 8 caracteres, una mayúscula, una minúscula, un número y un símbolo."
            : codes.Contains("InvalidUserName") ? "El usuario solo puede tener letras, números, punto, guion o guion bajo."
            : "No se pudo guardar la cuenta del mesero.");
    }
}
