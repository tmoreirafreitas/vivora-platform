using Microsoft.EntityFrameworkCore;
using Vivora.Application.Identity.Repositories;
using Vivora.Domain.Identity;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Identity.Repositories;

/// <summary>
/// Repositório de persistência da tabela-âncora admins (DER §1.2 / M4): o id é o do user — a
/// âncora nunca gera id próprio (ValueGeneratedNever no mapeamento). A leitura por id serve
/// à resolução do papel no login e ao seed idempotente: a âncora é o que declara o admin.
/// </summary>
internal sealed class AdminRepository(VivoraDbContext context) : IAdminRepository
{
    public Task AddAsync(Admin admin, CancellationToken cancellationToken) =>
        context.Set<Admin>().AddAsync(admin, cancellationToken).AsTask();

    public Task<Admin?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Set<Admin>().FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
}
