using Vivora.Application.Kernel;
using Vivora.Domain.Identity;

namespace Vivora.Application.Identity.Repositories;

/// <summary>
/// Repositório de contas de acesso (users — DER §1.1). O e-mail chega sempre normalizado
/// (trim + minúsculas — AC1): a unicidade no banco é case-sensitive (ux_users_email).
/// As leituras mantêm change tracking: o upgrade de hash no login (SEG-A02) atualiza a
/// entidade carregada e o <see cref="IUnitOfWork"/> consolida tudo em um único commit.
/// </summary>
public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken);

    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Contas pelos ids pedidos, numa única consulta — para enriquecer páginas sem N+1.</summary>
    Task<IReadOnlyList<User>> ListByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task AddAsync(User user, CancellationToken cancellationToken);
}
