namespace Vivora.Application.Scheduling.Commands;

/// <summary>
/// Comando de cancelar consulta pela agenda (HU-009): o profissional dono da sessão e a consulta
/// da própria agenda. O autor do cancelamento é o profissional do sub do JWT — nunca um id do
/// corpo da requisição.
/// </summary>
/// <param name="ProfessionalId">Profissional autenticado (sub do JWT) e dono da consulta.</param>
/// <param name="AppointmentId">Consulta a cancelar.</param>
public sealed record CancelarConsultaCommand(Guid ProfessionalId, Guid AppointmentId);
