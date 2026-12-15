
using Vivora.Domain.Kernel;

namespace Vivora.Application.Kernel;

/// <summary>
/// Fronteira transacional dos casos de uso de identidade: um único SaveChangesAsync por
/// operação (ADR-0008). Conflito de unicidade (ux_users_email — AC2) é condição previsível
/// de negócio e sai como <see cref="AppError"/> tipado com rollback automático; qualquer
/// outra falha de persistência é falha técnica (exceção de base a — ADR-0008 regra 7).
/// </summary>
public interface IUnitOfWork
{
    Task<Result> CommitAsync(CancellationToken cancellationToken);
}
