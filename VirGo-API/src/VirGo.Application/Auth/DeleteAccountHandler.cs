using System.Globalization;
using VirGo.Application.Abstractions;

namespace VirGo.Application.Auth;

public enum DeleteAccountResult
{
    Deleted,
    NotFound,
    ActiveBookings
}

/// <summary>
/// Borra la cuenta y los datos personales de forma definitiva (spec 018 v1.1.0).
/// Lo que otra persona necesita (cotizaciones y reservas) se conserva sin datos que identifiquen a quien se fue.
/// </summary>
public interface IAccountEraser
{
    /// <summary>
    /// Revisa reservas activas (pendientes de pago o confirmadas desde <paramref name="today"/>, yyyy-MM-dd, como cliente
    /// o en sus salones) y, si no hay, borra la cuenta y lo que depende de ella. Ambas cosas ocurren en la misma
    /// transacción para que una reserva creada en paralelo no se pierda.
    /// </summary>
    Task<DeleteAccountResult> EraseAsync(string userId, string today, CancellationToken cancellationToken = default);
}

public static class DeletedAccount
{
    /// <summary>Nombre que ve la otra parte en cotizaciones y reservas históricas.</summary>
    public const string DisplayName = "Cuenta eliminada";
}

public sealed class DeleteAccountHandler(IUserRepository users, IAccountEraser eraser, IClock clock)
{
    // Las fechas de reserva son locales de México (UTC-6, sin horario de verano desde 2022).
    private static readonly TimeSpan MexicoOffset = TimeSpan.FromHours(-6);

    public async Task<DeleteAccountResult> HandleAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken);
        if (user is null) return DeleteAccountResult.NotFound;

        var today = clock.UtcNow.Add(MexicoOffset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return await eraser.EraseAsync(user.Id, today, cancellationToken);
    }
}
