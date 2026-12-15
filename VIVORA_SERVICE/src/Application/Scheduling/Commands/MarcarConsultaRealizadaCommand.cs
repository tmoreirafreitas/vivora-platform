namespace Vivora.Application.Scheduling.Commands;

/// <summary>
/// Comando de marcar consulta como realizada pela agenda (HU-009): o profissional dono da
/// sessão e a consulta da própria agenda. Quem realiza é o profissional do sub do JWT — nunca
/// um id do corpo da requisição.
/// </summary>
/// <param name="ProfessionalId">Profissional autenticado (sub do JWT) e dono da consulta.</param>
/// <param name="AppointmentId">Consulta a marcar como realizada.</param>
public sealed record MarcarConsultaRealizadaCommand(Guid ProfessionalId, Guid AppointmentId);
