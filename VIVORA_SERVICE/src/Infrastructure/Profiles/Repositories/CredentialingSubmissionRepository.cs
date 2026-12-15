using Vivora.Application.Profiles.Repositories;
using Vivora.Domain.Profiles;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Profiles.Repositories;

/// <summary>
/// Persistência do histórico de envios (DER §1.7): append-only — só grava, nunca atualiza.
/// </summary>
internal sealed class CredentialingSubmissionRepository(VivoraDbContext context) : ICredentialingSubmissionRepository
{
    public Task AddAsync(CredentialingSubmission submission, CancellationToken cancellationToken) =>
        context.Set<CredentialingSubmission>().AddAsync(submission, cancellationToken).AsTask();
}
