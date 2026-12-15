using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.Repositories;

/// <summary>
/// Histórico append-only de envios de credenciamento (DER §1.7): o cadastro grava o primeiro
/// envio; reenvios (HU-005) acrescentam linhas. Nunca se atualiza nem se apaga um envio.
/// </summary>
public interface ICredentialingSubmissionRepository
{
    Task AddAsync(CredentialingSubmission submission, CancellationToken cancellationToken);
}
