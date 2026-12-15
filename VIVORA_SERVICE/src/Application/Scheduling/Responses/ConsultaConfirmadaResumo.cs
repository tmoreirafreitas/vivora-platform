namespace Vivora.Application.Scheduling.Responses;

/// <summary>
/// Resumo do intervalo confirmado no ato (HU-008 AC1, reusado pela remarcação da HU-010): o
/// intervalo absoluto garantido e o status de pé — a prova de que o horário saiu dos livres no
/// mesmo ato em que nasceu ou foi remanejado.
/// </summary>
/// <param name="Id">Identidade da consulta.</param>
/// <param name="ProfessionalId">Profissional da consulta.</param>
/// <param name="StartsAt">Início absoluto (UTC) confirmado.</param>
/// <param name="EndsAt">Fim absoluto (UTC) — início + duração congelada.</param>
/// <param name="Status">Status após o ato: scheduled (confirmação imediata).</param>
public sealed record ConsultaConfirmadaResumo(
    Guid Id, Guid ProfessionalId, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status);
