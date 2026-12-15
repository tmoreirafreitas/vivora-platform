using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.Repositories;

/// <summary>
/// Persistência das análises de credenciamento (DER §1.8): histórico append-only do
/// administrador — cada aprovação ou rejeição grava uma linha com autor, decisão e, na
/// rejeição, o motivo. Nunca se atualiza nem se apaga uma análise: a resposta ao cadastro é
/// um novo envio e uma nova análise sobre ele.
/// </summary>
public interface ICredentialingReviewRepository
{
    Task AddAsync(CredentialingReview review, CancellationToken cancellationToken);

    /// <summary>Análise mais recente do profissional (a que dita o motivo vigente quando rejeitado).</summary>
    Task<CredentialingReview?> GetLatestByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken);
}
