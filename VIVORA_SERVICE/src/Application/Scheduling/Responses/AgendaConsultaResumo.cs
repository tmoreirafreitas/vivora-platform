namespace Vivora.Application.Scheduling.Responses;

/// <summary>
/// Uma consulta futura na agenda do profissional (HU-009 AC1): o paciente, o horário absoluto e
/// o status — o mínimo para organizar o dia, sem e-mail nem dado clínico a mais.
/// </summary>
/// <param name="Id">Identidade da consulta.</param>
/// <param name="PatientId">Paciente da consulta.</param>
/// <param name="PatientName">Nome de exibição do paciente.</param>
/// <param name="StartsAt">Início absoluto (UTC) da consulta.</param>
/// <param name="EndsAt">Fim absoluto (UTC) da consulta.</param>
/// <param name="Status">Status da consulta (scheduled, cancelled ou completed).</param>
public sealed record AgendaConsultaResumo(
    Guid Id, Guid PatientId, string PatientName,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status);
