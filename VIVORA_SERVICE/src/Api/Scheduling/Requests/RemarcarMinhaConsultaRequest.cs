namespace Vivora.Api.Scheduling.Requests;

/// <summary>
/// Pedido de remarcar consulta (HU-010): somente o instante inicial absoluto do novo horário
/// livre escolhido. O fim nunca viaja no pedido — nasce da duração vigente congelada no ato; o
/// paciente nunca viaja — é o sub do JWT; o profissional nunca viaja no corpo — é o da própria
/// consulta.
/// </summary>
/// <param name="Inicio">Início absoluto (UTC) do novo horário, ex.: "2026-12-14T11:00:00Z".</param>
public sealed record RemarcarMinhaConsultaRequest(DateTimeOffset? Inicio);
