namespace Vivora.Application.Scheduling.Responses;

/// <summary>
/// Consulta encerrada pela agenda (HU-009): o desfecho do ato — cancelada ou realizada — com o
/// intervalo que o profissional já conhece da própria agenda. Sem nome do paciente: a tela já o
/// mostra no item que encerrou.
/// </summary>
/// <param name="Id">Identidade da consulta encerrada.</param>
/// <param name="PatientId">Paciente da consulta.</param>
/// <param name="StartsAt">Início absoluto (UTC) da consulta.</param>
/// <param name="EndsAt">Fim absoluto (UTC) da consulta.</param>
/// <param name="Status">Status após o ato (cancelled ou completed).</param>
public sealed record ConsultaEncerradaResumo(
    Guid Id, Guid PatientId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status);
