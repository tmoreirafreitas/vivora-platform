namespace Vivora.Application.Scheduling.Services;

/// <summary>
/// Horário livre exato de um profissional, como o Scheduling precisa dele para confirmar a
/// consulta: intervalo absoluto (UTC) já recortado pela duração vigente — que é a duração que a
/// consulta congela (ADR-0006 item 2).
/// </summary>
/// <param name="StartsAt">Início absoluto do horário livre.</param>
/// <param name="EndsAt">Fim absoluto (início + duração vigente).</param>
/// <param name="DurationMinutes">Duração do atendimento vigente no ato do agendamento.</param>
public sealed record FreeSlot(DateTimeOffset StartsAt, DateTimeOffset EndsAt, int DurationMinutes);

/// <summary>
/// Contrato consumidor de Scheduling (ADR-0001, par Availability ↔ Scheduling): o horário livre
/// exato que começa num instante, se ele existe. Livre significa: dentro da grade recortada pela
/// duração, sem exceção e sem consulta de pé, no futuro e dentro do horizonte visível — a mesma
/// conta dos horários livres públicos (HU-007), nunca recalculada aqui. Retorna nulo quando o
/// instante não é um horário livre (o caso de uso responde o erro tipado). Intervalos semiabertos:
/// tocar na borda não é sobrepor. A implementação é do dono dos dados (Availability).
/// </summary>
public interface IFreeSlotForProfessionalReader
{
    Task<FreeSlot?> GetFreeSlotAsync(
        Guid professionalId, DateTimeOffset startsAt, CancellationToken cancellationToken);
}
