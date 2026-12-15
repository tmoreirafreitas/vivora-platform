namespace Vivora.Application.Identity.Responses;

/// <summary>
/// Sessão atual a partir do access JWT já validado pela borda (SEG-A04): o caso de uso
/// resolve a conta pelo id do token e confirma o papel pela tabela-âncora (M4). Access
/// validado apontando para conta inexistente devolve o erro genérico <c>sessao-invalida</c>
/// — a resposta não enumera contas. Base do "carregando sessão" do arranque (D11/F5).
/// </summary>
/// <param name="Id">Id da conta autenticada.</param>
/// <param name="Nome">Nome completo gravado.</param>
/// <param name="Email">E-mail normalizado.</param>
/// <param name="Papel">Papel declarado pela tabela-âncora (M4).</param>
public sealed record SessaoAtual(Guid Id, string Nome, string Email, string Papel);
