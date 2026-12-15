using Vivora.Application.Kernel;
using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.Repositories;

/// <summary>
/// Persistência do credenciamento (DER §1.4): um por profissional, nasce pending no cadastro
/// (HU-003) e muda de estado só pela análise do administrador ou pelo reenvio do profissional
/// (HU-005). A leitura por profissional serve ao "meu status" da área do profissional; a
/// leitura rastreada serve às transições, que mutam a entidade dentro da transação do caso
/// de uso.
/// </summary>
public interface ICredentialingRepository
{
    Task AddAsync(ProfessionalCredentialing credentialing, CancellationToken cancellationToken);

    Task<ProfessionalCredentialing?> GetByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken);

    /// <summary>Leitura com rastreamento para transição de estado (aprovar/rejeitar/reenviar).</summary>
    Task<ProfessionalCredentialing?> GetByProfessionalIdTrackedAsync(
        Guid professionalId, CancellationToken cancellationToken);

    /// <summary>
    /// Fila de validação (HU-005 AC1): credenciamentos pendentes com os dados declarados,
    /// do envio mais antigo ao mais recente (FIFO), paginados na origem (Premissa V).
    /// </summary>
    Task<PagedList<CredenciamentoPendenteLeitura>> ListPendingAsync(
        int pageNumber, int pageSize, CancellationToken cancellationToken);
}
