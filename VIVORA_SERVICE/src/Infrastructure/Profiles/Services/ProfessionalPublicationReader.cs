using Microsoft.EntityFrameworkCore;
using Vivora.Application.Availability.Services;
using Vivora.Application.Profiles.Policies;
using Vivora.Domain.Profiles;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Profiles.Services;

/// <summary>
/// Adaptador do dono (Profiles) do contrato consumidor de Availability (ADR-0001 R1/R2):
/// responde se o profissional está publicado aplicando a política única R09
/// (<see cref="ProfilePublicationPolicy"/>) sobre credenciamento, local e especialidades —
/// a regra nunca é recalculada no módulo consumidor.
/// </summary>
internal sealed class ProfessionalPublicationReader(VivoraDbContext context) : IProfessionalPublicationReader
{
    public async Task<bool> IsPublishedAsync(Guid professionalId, CancellationToken cancellationToken)
    {
        var credentialing = await context.Set<ProfessionalCredentialing>()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ProfessionalId == professionalId, cancellationToken);
        if (credentialing is null)
            return false;

        var hasLocation = await context.Set<ProfessionalLocation>()
            .AsNoTracking()
            .AnyAsync(l => l.ProfessionalId == professionalId, cancellationToken);
        var specialtyCount = await context.Set<ProfessionalSpecialty>()
            .AsNoTracking()
            .CountAsync(s => s.ProfessionalId == professionalId, cancellationToken);

        return ProfilePublicationPolicy.IsPublished(
            credentialing.Status, hasLocation, specialtyCount);
    }
}
