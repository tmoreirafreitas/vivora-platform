using Vivora.Application.Kernel;
using Vivora.Domain.Identity;

namespace Vivora.Application.Identity.Repositories;

/// <summary>
/// Repositório de refresh tokens (DER §1.9): só o hash é persistido (SEG-A05). A busca é
/// sempre por hash — o valor cru nunca chega ao banco nem ao repositório.
/// </summary>
public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>Leitura pelo id — percorre a cadeia de rotação (ReplacedById) na revogação de família (SEG-A07).</summary>
    Task<RefreshToken?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Sessões ainda não revogadas da conta, paginadas em ordem determinística — a redefinição de senha as revoga em cascata varrendo todas as páginas (SEG-A10).</summary>
    Task<PagedList<RefreshToken>> GetOpenByUserIdAsync(Guid userId, int pageNumber, int pageSize, CancellationToken cancellationToken);

    Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken);
}
