using Vivora.Application.Availability.Services;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Availability.UseCases;

/// <summary>
/// O timezone da âncora é invariante do cadastro (nasce com o profissional, nunca some):
/// a ausência é erro de programação, não estado de negócio — por isso exceção de invariante
/// (base b do ADR-0008), nunca Result.
/// </summary>
internal static class TimezoneExigido
{
    public static async Task<TimeZoneInfo> ObterAsync(
        IProfessionalTimezoneReader reader, Guid professionalId, CancellationToken cancellationToken) =>
        await reader.GetTimezoneAsync(professionalId, cancellationToken)
            ?? throw new InvariantViolationException(
                $"O profissional {professionalId} não possui timezone (invariante do cadastro).");
}
