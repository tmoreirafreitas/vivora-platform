namespace Vivora.Application.Catalog.Responses;

/// <summary>
/// Resumo de uma especialidade do catálogo para a borda: identificador opaco (uuid v7), código
/// estável do catálogo fixo e nome de exibição. Nada além — o seletor do cadastro só precisa
/// disto para escolher, e a busca (HU-006) usa o mesmo resumo.
/// </summary>
/// <param name="Id">Identificador da especialidade no catálogo.</param>
/// <param name="Codigo">Chave estável do catálogo fixo (sobrevive a renomeação do nome).</param>
/// <param name="Nome">Nome exibido ao profissional e ao paciente.</param>
public sealed record EspecialidadeResumo(Guid Id, string Codigo, string Nome);
