using Vivora.Application.Kernel;
using Microsoft.EntityFrameworkCore;
using Vivora.Application.Identity.Repositories;
using Vivora.Domain.Identity;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Identity.Repositories;

/// <summary>
/// Acesso de persistência a password_reset_tokens (DER §1.10): busca sempre pelo hash (o valor cru nunca
/// chega aqui) e leituras com change tracking — UsedAt (consumo/revogação) é gravado pelo
/// IUnitOfWork na mesma transação do restante do caso de uso (ADR-0008).
/// </summary>
internal sealed class PasswordResetTokenRepository(VivoraDbContext context) : IPasswordResetTokenRepository
{
    public Task<PasswordResetToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        context.Set<PasswordResetToken>().FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    // Tracking (sumário da classe): quem chama consome/revoga e o unit of work grava.
    // Paginação/guarda: PagedQueryExtensions.
    public Task<PagedList<PasswordResetToken>> GetOpenByUserIdAsync(
        Guid userId, int pageNumber, int pageSize, CancellationToken cancellationToken) =>
        context.Set<PasswordResetToken>()
            .Where(t => t.UserId == userId && t.UsedAt == null)
            .OrderBy(t => t.Id)
            .ToPagedListAsync(pageNumber, pageSize, cancellationToken);

    public Task AddAsync(PasswordResetToken token, CancellationToken cancellationToken) =>
        context.Set<PasswordResetToken>().AddAsync(token, cancellationToken).AsTask();
}
