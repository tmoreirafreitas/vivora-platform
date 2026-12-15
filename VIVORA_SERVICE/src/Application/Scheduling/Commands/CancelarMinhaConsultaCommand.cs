namespace Vivora.Application.Scheduling.Commands;

/// <summary>
/// Comando de cancelar consulta pela lista do paciente (HU-010): o paciente dono da sessão e a
/// consulta da própria lista. O autor do cancelamento é o paciente do sub do JWT — nunca um id
/// do corpo da requisição.
/// </summary>
/// <param name="PatientId">Paciente autenticado (sub do JWT) e dono da consulta.</param>
/// <param name="AppointmentId">Consulta a cancelar.</param>
public sealed record CancelarMinhaConsultaCommand(Guid PatientId, Guid AppointmentId);
