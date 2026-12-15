using Microsoft.EntityFrameworkCore;
using Vivora.Application.Profiles.Repositories;
using Vivora.Domain.Profiles;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Profiles.Repositories;

/// <summary>
/// Persistência de credentialing_reviews (DER §1.8): histórico append-only das análises.
/// A leitura da análise vigente é informativa (o motivo que o profissional vê quando
/// rejeitado) — AsNoTracking, ordenada pela decisão mais recente com o id v7 como desempate.
/// </summary>
internal sealed class CredentialingReviewRepository(VivoraDbContext context) : ICredentialingReviewRepository
{
    public Task AddAsync(CredentialingReview review, CancellationToken cancellationToken) =>
        context.Set<CredentialingReview>().AddAsync(review, cancellationToken).AsTask();

    public Task<CredentialingReview?> GetLatestByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken) =>
        context.Set<CredentialingReview>()
            .AsNoTracking()
            .Where(review => review.ProfessionalId == professionalId)
            .OrderByDescending(review => review.DecidedAt)
            .ThenByDescending(review => review.Id)
            .FirstOrDefaultAsync(cancellationToken);
}
