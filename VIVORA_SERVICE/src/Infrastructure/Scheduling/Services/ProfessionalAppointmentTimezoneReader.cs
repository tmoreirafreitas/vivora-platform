using Vivora.Application.Availability.Services;
using Vivora.Application.Scheduling.Services;

namespace Vivora.Infrastructure.Scheduling.Services;

/// <summary>
/// Adaptador do contrato consumidor de fuso do Scheduling (HU-011): delega ao leitor de
/// disponibilidade, que lê a âncora do profissional no Identity — uma só verdade de fuso no
/// sistema, sem recálculo por módulo (espelha PublishedProfessionalReader).
/// </summary>
internal sealed class ProfessionalAppointmentTimezoneReader(
    IProfessionalTimezoneReader timezoneReader) : IProfessionalAppointmentTimezoneReader
{
    public Task<TimeZoneInfo?> GetTimezoneAsync(Guid professionalId, CancellationToken cancellationToken) =>
        timezoneReader.GetTimezoneAsync(professionalId, cancellationToken);
}
