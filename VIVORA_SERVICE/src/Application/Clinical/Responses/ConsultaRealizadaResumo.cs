namespace Vivora.Application.Clinical.Responses;

/// <summary>
/// Consulta realizada do próprio profissional ainda sem registro (HU-012): alimenta a tela
/// de prontuário com o que falta registrar — a agenda só lista futuras, então a realizada
/// passada precisa deste caminho para o registro existir depois do atendimento.
/// </summary>
/// <param name="AppointmentId">Identidade da consulta.</param>
/// <param name="StartsAt">Início absoluto (UTC) da consulta.</param>
/// <param name="EndsAt">Fim absoluto (UTC) da consulta.</param>
public sealed record ConsultaRealizadaResumo(
    Guid AppointmentId, DateTimeOffset StartsAt, DateTimeOffset EndsAt);
