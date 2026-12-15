namespace Vivora.Application.Scheduling.Responses;

/// <summary>
/// Uma consulta próxima na lista do paciente (HU-008 AC5): data e hora absolutas e o nome do
/// profissional que vai atender — o mínimo para o paciente se preparar, sem dado a mais.
/// </summary>
/// <param name="Id">Identidade da consulta.</param>
/// <param name="ProfessionalId">Profissional da consulta.</param>
/// <param name="ProfessionalName">Nome de exibição do profissional.</param>
/// <param name="StartsAt">Início absoluto (UTC) da consulta.</param>
/// <param name="EndsAt">Fim absoluto (UTC) da consulta.</param>
/// <param name="Status">Status da consulta (scheduled ou cancelled nas próximas).</param>
public sealed record MinhaConsultaResumo(
    Guid Id, Guid ProfessionalId, string ProfessionalName,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status);
