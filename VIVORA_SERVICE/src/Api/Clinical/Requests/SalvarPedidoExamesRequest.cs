namespace Vivora.Api.Clinical.Requests;

/// <summary>
/// Pedido de salvar o pedido de exames (HU-014): somente os textos livres. O autor nunca
/// viaja no corpo — é o sub do JWT; o paciente nunca viaja no corpo — é o do caminho.
/// </summary>
/// <param name="Exames">Exame(s) pedidos (obrigatório).</param>
/// <param name="Instrucoes">Instruções ao paciente (opcional).</param>
/// <param name="ConsultaId">Atendimento realizado do par ao qual vincular o pedido (HU-015 AC4) — só na criação; a edição o ignora.</param>
public sealed record SalvarPedidoExamesRequest(string? Exames, string? Instrucoes, Guid? ConsultaId = null);
