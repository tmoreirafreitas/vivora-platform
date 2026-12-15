namespace Vivora.Application.Availability.Services;

/// <summary>
/// Contrato consumidor de Availability (ADR-0001 R2): o timezone IANA da âncora do
/// profissional, no qual a grade é interpretada e as exceções em relógio local são
/// convertidas (ADR-0006 item 6). A implementação é do dono dos dados (Identity), na
/// Infrastructure. Nulo apenas quando a âncora não existe — estado impossível para um
/// profissional autenticado (invariante do cadastro).
/// </summary>
public interface IProfessionalTimezoneReader
{
    Task<TimeZoneInfo?> GetTimezoneAsync(Guid professionalId, CancellationToken cancellationToken);
}
