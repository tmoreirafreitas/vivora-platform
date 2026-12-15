namespace Vivora.Api.Clinical.Responses;

/// <summary>
/// Um item do prontuário (HU-012 AC5, HU-014 AC2/AC4): registro de atendimento
/// (<c>tipo = "registro"</c>, com a consulta de origem e o conteúdo) ou pedido de exames
/// (<c>tipo = "pedido-exames"</c>, com exames e instruções) — sempre com autor e data. Os
/// campos do outro tipo vêm nulos.
/// </summary>
/// <param name="Tipo">"registro" ou "pedido-exames".</param>
/// <param name="Id">Identidade do item.</param>
/// <param name="AutorId">Autor do item.</param>
/// <param name="AutorNome">Nome de exibição do autor.</param>
/// <param name="ConsultaId">Consulta realizada de origem do registro; nula no pedido.</param>
/// <param name="ConsultaInicio">Início absoluto (UTC) da consulta de origem; nulo no pedido.</param>
/// <param name="ConsultaFim">Fim absoluto (UTC) da consulta de origem; nulo no pedido.</param>
/// <param name="Conteudo">Texto livre do registro; nulo no pedido.</param>
/// <param name="Exames">Exames do pedido; nulos no registro.</param>
/// <param name="Instrucoes">Instruções do pedido; nulas no registro ou quando ausentes.</param>
/// <param name="CriadoEm">Instante de criação (UTC).</param>
/// <param name="AtualizadoEm">Instante da última edição (UTC).</param>
public sealed record ItemDoProntuarioResponse(
    string Tipo, Guid Id, Guid AutorId, string AutorNome,
    Guid? ConsultaId, DateTimeOffset? ConsultaInicio, DateTimeOffset? ConsultaFim,
    string? Conteudo, string? Exames, string? Instrucoes,
    DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm);

/// <summary>
/// Prontuário único do paciente (HU-012 AC5, HU-014 AC4): titular identificado e a página
/// cronológica crescente de registros e pedidos de todos os autores (Premissa V: metadados
/// de navegação).
/// </summary>
/// <param name="PacienteId">Paciente titular.</param>
/// <param name="PacienteNome">Nome de exibição do paciente.</param>
/// <param name="Itens">Itens da página, do mais antigo ao mais recente.</param>
public sealed record PaginaProntuarioResponse(
    Guid PacienteId, string PacienteNome, IReadOnlyList<ItemDoProntuarioResponse> Itens,
    int Pagina, int TamanhoPagina, int TotalRegistros, int TotalPaginas,
    bool TemProximaPagina, bool TemPaginaAnterior);

/// <summary>
/// Consulta realizada do próprio profissional ainda sem registro (HU-012): o intervalo é o
/// que a tela de prontuário mostra para o autor alcançar o registro depois do atendimento.
/// </summary>
/// <param name="Id">Identidade da consulta.</param>
/// <param name="Inicio">Início absoluto (UTC) da consulta.</param>
/// <param name="Fim">Fim absoluto (UTC) da consulta.</param>
public sealed record ConsultaRealizadaSemRegistroResponse(
    Guid Id, DateTimeOffset Inicio, DateTimeOffset Fim);

/// <summary>Página de consultas realizadas sem registro (Premissa V: metadados de navegação).</summary>
public sealed record PaginaConsultasRealizadasSemRegistroResponse(
    IReadOnlyList<ConsultaRealizadaSemRegistroResponse> Itens,
    int Pagina, int TamanhoPagina, int TotalRegistros, int TotalPaginas,
    bool TemProximaPagina, bool TemPaginaAnterior);

/// <summary>
/// Paciente da lista do profissional (HU-013 AC4): só quem tem vínculo de atendimento, com a
/// consulta mais recente do par e o total de itens do prontuário — sem conteúdo clínico.
/// </summary>
/// <param name="PacienteId">Paciente vinculado (destino do prontuário).</param>
/// <param name="PacienteNome">Nome de exibição do paciente.</param>
/// <param name="ConsultaMaisRecenteInicio">Início (UTC) da consulta mais recente do par, qualquer situação.</param>
/// <param name="TotalRegistros">Itens no prontuário (registros e pedidos de exames), de todos os autores.</param>
public sealed record PacienteVinculadoResponse(
    Guid PacienteId, string PacienteNome, DateTimeOffset? ConsultaMaisRecenteInicio, int TotalRegistros);

/// <summary>Página de pacientes vinculados (Premissa V: metadados de navegação).</summary>
public sealed record PaginaPacientesVinculadosResponse(
    IReadOnlyList<PacienteVinculadoResponse> Itens,
    int Pagina, int TamanhoPagina, int TotalRegistros, int TotalPaginas,
    bool TemProximaPagina, bool TemPaginaAnterior);
