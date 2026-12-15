namespace Vivora.Application.Availability.Responses;

/// <summary>
/// Um horário livre calculado na leitura (HU-007 AC1, ADR-0006 item 4): intervalo absoluto
/// em UTC já recortado pela duração, sem exceções e sem consultas de pé. Nenhum dado pessoal
/// do profissional ou do paciente atravessa este resumo.
/// </summary>
/// <param name="Inicio">Início absoluto (UTC) do horário livre.</param>
/// <param name="Fim">Fim absoluto (UTC) do horário livre.</param>
public sealed record HorarioLivreResumo(DateTimeOffset Inicio, DateTimeOffset Fim);
