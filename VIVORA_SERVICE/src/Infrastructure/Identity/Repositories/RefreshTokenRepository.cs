using Vivora.Application.Kernel;
using Microsoft.EntityFrameworkCore;
using Vivora.Application.Identity.Repositories;
using Vivora.Domain.Identity;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Identity.Repositories;

/// <summary>
/// Repositório de persistência de refresh_tokens (DER §1.9): busca exclusivamente por hash — o valor
/// cru do token nunca chega à persistência (SEG-A05). issued_at tem DEFAULT now() no
/// banco, mas a emissão o preenche a partir do TimeProvider injetado para a janela
/// (expires_at &gt; issued_at, CHECK ck_refresh_tokens_window) ser determinística na aplicação.
/// </summary>
internal sealed class RefreshTokenRepository(VivoraDbContext context) : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        context.Set<RefreshToken>().FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public Task<RefreshToken?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Set<RefreshToken>().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    // Tracking de propósito: quem chama revoga os tokens abertos e o unit of work
    // grava tudo em um único SaveChanges (SEG-A10). Paginação/guarda: PagedQueryExtensions.
    public Task<PagedList<RefreshToken>> GetOpenByUserIdAsync(
        Guid userId, int pageNumber, int pageSize, CancellationToken cancellationToken) =>
        context.Set<RefreshToken>()
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .OrderBy(t => t.Id)
            .ToPagedListAsync(pageNumber, pageSize, cancellationToken);

    public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken) =>
        context.Set<RefreshToken>().AddAsync(refreshToken, cancellationToken).AsTask();
}
