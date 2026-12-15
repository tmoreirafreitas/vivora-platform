using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.Repositories;

/// <summary>
/// Persistência do local único de atendimento (DER §1.6): um por profissional, configurado
/// no perfil (HU-004) e lido pela visão pública. A leitura mantém tracking porque o mesmo
/// contrato serve à edição do perfil do dono; as leituras puras simplesmente não consolidam.
/// </summary>
public interface IProfessionalLocationRepository
{
    Task<ProfessionalLocation?> GetByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken);

    Task AddAsync(ProfessionalLocation location, CancellationToken cancellationToken);
}
