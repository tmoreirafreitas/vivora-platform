using Vivora.Domain.Kernel;

namespace Vivora.Application.Notifications.Errors;

/// <summary>
/// Catálogo de erros tipados do módulo Notifications (ADR-0008: código estável por regra —
/// contrato com o frontend). Mensagens em pt-BR prontas para exibição.
/// </summary>
public static class NotificationsErrors
{
    /// <summary>
    /// Notificação inexistente ou de outro dono (HU-011): os dois casos devolvem o mesmo erro —
    /// sem confirmar que a mensagem existe ou de quem é (anti-enumeração).
    /// </summary>
    public static AppError NotificacaoNaoEncontrada => new(
        ErrorClass.NotFound,
        "notificacao-nao-encontrada",
        "Notificação não encontrada.");

    /// <summary>Paginação fora da faixa da Premissa V (página ≥ 1; tamanho entre 1 e 100, padrão 10).</summary>
    public static AppError PaginacaoInvalida => new(
        ErrorClass.Validation,
        "paginacao-invalida",
        "Informe uma página a partir de 1 e um tamanho de página entre 1 e 100.");
}
