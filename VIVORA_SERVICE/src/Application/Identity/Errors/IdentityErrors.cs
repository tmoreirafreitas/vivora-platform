
using Vivora.Domain.Kernel;
using Vivora.Application.Identity.Policies;
using Vivora.Application.Identity.UseCases;
namespace Vivora.Application.Identity.Errors;

/// <summary>
/// Catálogo de erros tipados do módulo de identidade (ADR-0008: código estável por regra —
/// contrato com o frontend). Mensagens em pt-BR prontas para exibição; o campo aponta a
/// entrada responsável quando o erro se refere a um campo de entrada.
/// </summary>
public static class IdentityErrors
{
    /// <summary>
    /// E-mail já em uso (AC2 / HU-002): conflito 409 com orientação de saída (entrar ou
    /// recuperar o acesso). Sai tanto da verificação antecipada quanto da violação da
    /// constraint ux_users_email — a corrida entre requisições simultâneas fecha com o
    /// mesmo erro tipado e rollback automático da transação.
    /// </summary>
    public static AppError EmailDuplicado => new(
        ErrorClass.Conflict,
        "email-duplicado",
        "Este e-mail já está em uso. Tente entrar ou recuperar o acesso.",
        Field: "email");

    /// <summary>
    /// Credenciais inválidas no login (AC4 / SEG-A11): UM erro genérico para senha errada
    /// E para conta inexistente — a resposta não revela qual campo errou nem se o e-mail
    /// está cadastrado (anti enumeração de contas). Sem <c>Field</c>: o campo é justamente
    /// o que não se deve expor. O tempo de resposta é equalizado pelo caso de uso
    /// (<see cref="Authenticate"/> — verificação de hash dummy na ausência da conta).
    /// </summary>
    public static AppError CredenciaisInvalidas => new(
        ErrorClass.BusinessRule,
        "credenciais-invalidas",
        "E-mail ou senha incorretos.");

    /// <summary>
    /// Sessão de refresh inexistente ou desconhecida (D11/SEG-A05): UM erro genérico para
    /// cookie ausente e para valor cujo hash não está no banco — a resposta não revela qual
    /// dos dois aconteceu (anti-sondagem). Usado também quando um access JWT validado
    /// aponta para conta que não existe mais (sem enumeração).
    /// </summary>
    public static AppError SessaoInvalida => new(
        ErrorClass.Unauthenticated,
        "sessao-invalida",
        "Sessão inválida. Entre novamente.");

    /// <summary>
    /// SEG-A08: refresh fora da janela (30 dias — SessionPolicy) exige novo login mesmo com
    /// o token não revogado; expiração é condição de tempo, não de estado.
    /// </summary>
    public static AppError SessaoExpirada => new(
        ErrorClass.Unauthenticated,
        "sessao-expirada",
        "Sessão expirada. Entre novamente.");

    /// <summary>
    /// SEG-A07: refresh já rotacionado/revogado reapresentado é indício de token roubado —
    /// a família inteira da sessão é revogada (caso de uso) e o cliente é forçado a novo
    /// login. A mensagem não distingue reuso de token velho expirado de outra origem.
    /// </summary>
    public static AppError SessaoReutilizada => new(
        ErrorClass.Unauthenticated,
        "sessao-reutilizada",
        "Sessão encerrada por motivo de segurança. Entre novamente.");

    /// <summary>
    /// D11/SEG-A17: toda mutação que depende do cookie de refresh exige o cabeçalho custom
    /// anti-CSRF — ausente ou em branco é recusada na borda ANTES de consumir qualquer
    /// token (a sessão não é gasta pela tentativa negada). Transporte, não regra de negócio.
    /// </summary>
    public static AppError CsrfHeaderAusente => new(
        ErrorClass.Validation,
        "csrf-header-ausente",
        "Cabeçalho de proteção contra CSRF ausente.");

    /// <summary>
    /// SEG-A13 (AC5): UM único erro genérico para token de recuperação desconhecido, já
    /// usado, expirado ou forjado — a resposta não revela qual dos quatro aconteceu
    /// (anti-sondagem, mesmo princípio de credenciais-invalidas/SEG-A11).
    /// </summary>
    public static AppError TokenInvalido => new(
        ErrorClass.Unauthenticated,
        "token-invalido",
        "Link de recuperação inválido ou expirado. Solicite um novo.");

    /// <summary>
    /// SEG-A14: a redefinição não pode reintroduzir a senha atual — a recusa NÃO consome o
    /// token de uso único (o usuário corrige no mesmo fluxo); campo aponta para a senha nova.
    /// </summary>
    public static AppError SenhaIgualAtual => new(
        ErrorClass.BusinessRule,
        "senha-igual-atual",
        "A nova senha deve ser diferente da atual.",
        "Senha");

    /// <summary>
    /// SEG-A12: 5 falhas de credencial da conta em 15 minutos fecham o acesso temporariamente
    /// (parâmetros do kickoff). Erro tipado 429 com Retry-After — o header sai do conversor
    /// canônico via AppError.RetryAfterSeconds. Compensa a dica de existência de conta que o
    /// bloqueio entrega (só uma conta com histórico de falhas pode ficar bloqueada).
    /// </summary>
    public static AppError LoginBloqueado(int retryAfterSeconds) => new(
        ErrorClass.Throttled,
        "login-bloqueado",
        "Muitas tentativas para esta conta. Aguarde e tente novamente.",
        RetryAfterSeconds: Math.Max(retryAfterSeconds, 1));
}
