namespace Vivora.Api.Scheduling.Responses;

/// <summary>
/// Consulta recém-confirmada (HU-008 AC1): o intervalo absoluto garantido no ato — a prova,
/// para a tela e para o paciente, de que o horário saiu dos livres e virou compromisso.
/// </summary>
/// <param name="Id">Identidade da consulta criada.</param>
/// <param name="ProfissionalId">Profissional da consulta.</param>
/// <param name="Inicio">Início absoluto (UTC) confirmado.</param>
/// <param name="Fim">Fim absoluto (UTC) — início + duração congelada.</param>
/// <param name="Status">scheduled (confirmação imediata).</param>
public sealed record ConsultaConfirmadaResponse(
    Guid Id, Guid ProfissionalId, DateTimeOffset Inicio, DateTimeOffset Fim, string Status);

/// <summary>
/// Uma consulta próxima na lista do paciente (HU-008 AC5): instante absoluto e nome de quem vai
/// atender — o mínimo para se preparar, sem dado pessoal a mais.
/// </summary>
/// <param name="Id">Identidade da consulta.</param>
/// <param name="ProfissionalId">Profissional da consulta.</param>
/// <param name="ProfissionalNome">Nome de exibição do profissional.</param>
/// <param name="Inicio">Início absoluto (UTC) da consulta.</param>
/// <param name="Fim">Fim absoluto (UTC) da consulta.</param>
/// <param name="Status">Status da consulta (scheduled ou cancelled nas próximas).</param>
public sealed record MinhaConsultaResponse(
    Guid Id, Guid ProfissionalId, string ProfissionalNome,
    DateTimeOffset Inicio, DateTimeOffset Fim, string Status);

/// <summary>
/// Uma consulta futura na agenda do profissional (HU-009 AC1): paciente, horário absoluto e
/// status — o mínimo para organizar o dia, sem dado pessoal a mais.
/// </summary>
/// <param name="Id">Identidade da consulta.</param>
/// <param name="PacienteId">Paciente da consulta.</param>
/// <param name="PacienteNome">Nome de exibição do paciente.</param>
/// <param name="Inicio">Início absoluto (UTC) da consulta.</param>
/// <param name="Fim">Fim absoluto (UTC) da consulta.</param>
/// <param name="Status">Status da consulta (scheduled, cancelled ou completed).</param>
public sealed record ConsultaDaAgendaResponse(
    Guid Id, Guid PacienteId, string PacienteNome,
    DateTimeOffset Inicio, DateTimeOffset Fim, string Status);

/// <summary>Página da agenda futura do profissional (Premissa V: metadados de navegação).</summary>
public sealed record PaginaMinhaAgendaResponse(
    IReadOnlyList<ConsultaDaAgendaResponse> Itens,
    int Pagina,
    int TamanhoPagina,
    int TotalRegistros,
    int TotalPaginas,
    bool TemProximaPagina,
    bool TemPaginaAnterior);

/// <summary>
/// Consulta encerrada (HU-009 pela agenda; HU-010, cancelada pelo paciente): o desfecho do ato
/// (cancelada ou realizada) com o intervalo que a tela já mostra no item encerrado.
/// </summary>
/// <param name="Id">Identidade da consulta encerrada.</param>
/// <param name="PacienteId">Paciente da consulta.</param>
/// <param name="Inicio">Início absoluto (UTC) da consulta.</param>
/// <param name="Fim">Fim absoluto (UTC) da consulta.</param>
/// <param name="Status">Status após o ato (cancelled ou completed).</param>
public sealed record ConsultaEncerradaResponse(
    Guid Id, Guid PacienteId, DateTimeOffset Inicio, DateTimeOffset Fim, string Status);

/// <summary>Página de próximas consultas do paciente (Premissa V: metadados de navegação).</summary>
public sealed record PaginaMinhasConsultasResponse(
    IReadOnlyList<MinhaConsultaResponse> Itens,
    int Pagina,
    int TamanhoPagina,
    int TotalRegistros,
    int TotalPaginas,
    bool TemProximaPagina,
    bool TemPaginaAnterior);
