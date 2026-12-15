using Vivora.Application.Kernel;
using Vivora.Domain.Identity;

namespace Vivora.Application.Identity.Repositories;

/// <summary>
/// Repositório de tokens de recuperação (DER §1.10, AC5): a busca é sempre pelo hash — o
/// valor cru nunca chega ao banco (SEG-A13). As leituras mantêm change tracking para o
/// consumo (UsedAt) e a revogação da solicitação anterior na MESMA transação (IUnitOfWork).
/// </summary>
public interface IPasswordResetTokenRepository
{
    Task<PasswordResetToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>Tokens ainda não consumidos da conta, paginados em ordem determinística — a nova solicitação revoga todos varrendo as páginas (AC5).</summary>
    Task<PagedList<PasswordResetToken>> GetOpenByUserIdAsync(Guid userId, int pageNumber, int pageSize, CancellationToken cancellationToken);

    Task AddAsync(PasswordResetToken token, CancellationToken cancellationToken);
}
