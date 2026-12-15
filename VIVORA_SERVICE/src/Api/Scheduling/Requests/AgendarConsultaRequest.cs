namespace Vivora.Api.Scheduling.Requests;

/// <summary>
/// Pedido de agendar consulta (HU-008 AC1): somente o instante inicial absoluto do horário livre
/// escolhido. O fim nunca viaja no pedido — nasce da duração vigente congelada no ato; o paciente
/// nunca viaja — é o sub do JWT; o profissional nunca viaja no corpo — é o id da rota.
/// </summary>
/// <param name="Inicio">Início absoluto (UTC) do horário livre, ex.: "2026-12-14T11:00:00Z".</param>
public sealed record AgendarConsultaRequest(DateTimeOffset? Inicio);
