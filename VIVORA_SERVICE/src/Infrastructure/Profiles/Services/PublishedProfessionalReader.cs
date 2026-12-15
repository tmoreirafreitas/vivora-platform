using Vivora.Application.Availability.Services;
using Vivora.Application.Scheduling.Services;

namespace Vivora.Infrastructure.Profiles.Services;

/// <summary>
/// Adaptador do dono (Profiles) do contrato consumidor de Scheduling (ADR-0001 R2): responde se
/// o profissional está publicado delegando ao leitor único da política R09
/// (<see cref="ProfessionalPublicationReader"/>) — a regra de publicação nunca é recalculada
/// num segundo lugar para servir ao agendamento (HU-008).
/// </summary>
internal sealed class PublishedProfessionalReader(
    IProfessionalPublicationReader publicationReader) : IPublishedProfessionalReader
{
    public Task<bool> IsPublishedAsync(Guid professionalId, CancellationToken cancellationToken) =>
        publicationReader.IsPublishedAsync(professionalId, cancellationToken);
}
