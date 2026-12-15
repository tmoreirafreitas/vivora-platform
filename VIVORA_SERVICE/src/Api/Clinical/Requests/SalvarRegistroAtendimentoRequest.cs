namespace Vivora.Api.Clinical.Requests;

/// <summary>
/// Pedido de salvar o registro de atendimento (HU-012): somente o texto livre. O autor nunca
/// viaja no corpo — é o sub do JWT; a consulta nunca viaja no corpo — é a do caminho.
/// </summary>
/// <param name="Conteudo">O que foi avaliado, combinado e conduzido (texto livre).</param>
public sealed record SalvarRegistroAtendimentoRequest(string? Conteudo);
