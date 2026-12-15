using Vivora.Application.Availability.Services;
using Vivora.Application.Scheduling.Repositories;

namespace Vivora.Infrastructure.Scheduling.Services;

/// <summary>
/// Adaptador do dono (Scheduling) do contrato consumidor de Availability (ADR-0001, par
/// Availability ↔ Scheduling): as consultas de pé de um profissional num período, lidas de
/// appointments — substituindo o adaptador vazio que vigorou até a HU-008 existir. Serve ao
/// aviso "há consultas neste período" dos bloqueios (HU-007 AC3) e à subtração dos horários
/// ocupados na leitura de livres. Somente intervalos absolutos (UTC) saem por este contrato.
/// </summary>
internal sealed class ProfessionalAppointmentsReader(
    IAppointmentRepository appointmentRepository) : IProfessionalAppointmentsReader
{
    public async Task<IReadOnlyList<BusyPeriod>> ListOverlappingAsync(
        Guid professionalId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var consultas = await appointmentRepository.ListOverlappingByProfessionalAsync(
            professionalId, from.ToUniversalTime(), to.ToUniversalTime(), cancellationToken);
        return consultas
            .Select(consulta => new BusyPeriod(consulta.StartsAt, consulta.EndsAt))
            .ToList();
    }
}
