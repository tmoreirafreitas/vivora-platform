using Microsoft.EntityFrameworkCore;
using Vivora.Application.Identity.Repositories;
using Vivora.Domain.Identity;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Identity.Repositories;

/// <summary>
/// Repositório de persistência de users. Leituras com change tracking de propósito: o upgrade de hash
/// no login (SEG-A02) atualiza a entidade carregada e o unit of work consolida tudo em um
/// único SaveChanges — sem reconsulta. created_at/updated_at têm DEFAULT now() no banco
/// (UserConfiguration): a aplicação não os preenche no INSERT.
/// </summary>
internal sealed class UserRepository(VivoraDbContext context) : IUserRepository
{
    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken) =>
        context.Set<User>().FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Set<User>().FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    // Leitura informativa (nomes de exibição): sem tracking e limitada aos ids pedidos.
    public async Task<IReadOnlyList<User>> ListByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await context.Set<User>()
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToListAsync(cancellationToken);

    public Task AddAsync(User user, CancellationToken cancellationToken) =>
        context.Set<User>().AddAsync(user, cancellationToken).AsTask();
}
