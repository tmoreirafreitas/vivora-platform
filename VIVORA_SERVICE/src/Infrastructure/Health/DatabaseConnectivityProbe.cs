using Microsoft.EntityFrameworkCore;
using Vivora.Application.Health;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Health;

/// <summary>
/// Implementação da sonda de conectividade; visibilidade interna — somente o registro
/// de DI (composition root da camada) a conhece (Premissa IV [B]).
/// </summary>
sealed class DatabaseConnectivityProbe(VivoraDbContext database) : IDatabaseConnectivityProbe
{
    public Task<bool> IsAvailableAsync(CancellationToken cancellationToken) =>
        database.Database.CanConnectAsync(cancellationToken);
}
