using Vivora.Domain.Availability;

namespace Vivora.Application.Availability.Repositories;

/// <summary>
/// Persistência da configuração de disponibilidade (DER §2.1): leitura e criação — a troca
/// de duração é comportamento da entidade sobre a linha já lida. A unicidade por
/// profissional é da PK compartilhada no banco.
/// </summary>
public interface IAvailabilitySettingsRepository
{
    Task<AvailabilitySettings?> GetByProfessionalIdAsync(Guid professionalId, CancellationToken cancellationToken);

    Task AddAsync(AvailabilitySettings settings, CancellationToken cancellationToken);
}
