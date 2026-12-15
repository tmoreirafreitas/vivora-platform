namespace Vivora.Domain.Availability;

/// <summary>
/// Um horário livre calculado na leitura (ADR-0006 item 4): intervalo absoluto em UTC recortado
/// da grade pela duração vigente, já sem exceções e sem consultas de pé. Não é entidade nem
/// linha de banco — é o valor derivado que a leitura devolve, ordenado pelo início.
/// </summary>
/// <param name="StartsAt">Início absoluto (UTC) do horário livre.</param>
/// <param name="EndsAt">Fim absoluto (UTC) do horário livre: início + duração do atendimento.</param>
public sealed record AvailableSlot(DateTimeOffset StartsAt, DateTimeOffset EndsAt);
