namespace Vivora.Application.Scheduling.Commands;

/// <summary>
/// Comando de remarcar consulta pela lista do paciente (HU-010): o paciente dono da sessão, a
/// consulta da própria lista e o instante inicial absoluto do novo horário livre escolhido. O
/// profissional nunca viaja no comando — é o da própria consulta; o fim nasce da duração vigente
/// no ato, como no agendamento.
/// </summary>
/// <param name="PatientId">Paciente autenticado (sub do JWT) e dono da consulta.</param>
/// <param name="AppointmentId">Consulta a remarcar.</param>
/// <param name="StartsAt">Início absoluto (UTC) do novo horário escolhido.</param>
public sealed record RemarcarMinhaConsultaCommand(Guid PatientId, Guid AppointmentId, DateTimeOffset StartsAt);
