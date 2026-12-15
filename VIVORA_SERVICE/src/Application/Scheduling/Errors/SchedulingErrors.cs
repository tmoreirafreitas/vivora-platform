using Vivora.Domain.Kernel;

namespace Vivora.Application.Scheduling.Errors;

/// <summary>
/// Catálogo de erros tipados do módulo Scheduling (ADR-0008: código estável por regra —
/// contrato com o frontend). Mensagens em pt-BR prontas para exibição; o campo aponta a
/// entrada responsável quando o erro se refere a um campo de entrada.
/// </summary>
public static class SchedulingErrors
{
    /// <summary>
    /// Profissional não publicado (HU-008): inexistente, não aprovado ou com perfil incompleto
    /// devolvem o mesmo erro — sem revelar cadastro, situação ou completude (anti-enumeração,
    /// como no perfil público da HU-004 e nos horários livres da HU-007).
    /// </summary>
    public static AppError PerfilNaoEncontrado => new(
        ErrorClass.NotFound,
        "perfil-nao-encontrado",
        "Perfil não encontrado.");

    /// <summary>
    /// O instante escolhido não está entre os horários livres do profissional — ocupado por
    /// outra consulta (inclusive na disputa simultânea), bloqueado por exceção, fora da grade
    /// recortada pela duração, no passado ou além do horizonte visível (HU-008 AC2).
    /// </summary>
    public static AppError HorarioIndisponivel => new(
        ErrorClass.Conflict,
        "horario-indisponivel",
        "Este horário não está mais disponível. Escolha outro horário livre.");

    /// <summary>
    /// O próprio paciente já tem consulta sobreposta ao instante escolhido — com este ou outro
    /// profissional (HU-008 AC3; garantido no banco pela EXCLUDE por paciente, ADR-0005).
    /// </summary>
    public static AppError ConflitoNaSuaAgenda => new(
        ErrorClass.Conflict,
        "conflito-na-sua-agenda",
        "Você já tem uma consulta nesse horário. Escolha outro horário livre.");

    /// <summary>
    /// Consulta inexistente ou de outro profissional (HU-009 AC5): os dois casos devolvem o
    /// mesmo erro — sem confirmar que a consulta existe ou quem é o profissional dela
    /// (anti-enumeração, como na exceção alheia da HU-007).
    /// </summary>
    public static AppError ConsultaNaoEncontrada => new(
        ErrorClass.NotFound,
        "consulta-nao-encontrada",
        "Consulta não encontrada.");

    /// <summary>
    /// A consulta já foi encerrada — cancelada ou realizada — e não muda mais de estado
    /// (HU-009): repetir o encerramento é conflito, não efeito colateral silencioso.
    /// </summary>
    public static AppError ConsultaJaEncerrada => new(
        ErrorClass.Conflict,
        "consulta-ja-encerrada",
        "Esta consulta já foi encerrada e não pode ser alterada.");

    /// <summary>
    /// A consulta já passou (início no passado) e não pode ser cancelada (HU-009, espelhando a
    /// HU-010): o caminho da consulta passada não realizada é marcá-la como realizada.
    /// </summary>
    public static AppError ConsultaNaoCancelavel => new(
        ErrorClass.Conflict,
        "consulta-nao-cancelavel",
        "Uma consulta que já passou não pode ser cancelada. Marque-a como realizada.");

    /// <summary>
    /// A consulta já passou (início no passado) e não pode ser cancelada nem remarcada pelo
    /// paciente (HU-010 AC4): mensagem neutra, sem a orientação de marcar realizada — caminho
    /// do profissional (HU-009), que este código não serve.
    /// </summary>
    public static AppError ConsultaNoPassado => new(
        ErrorClass.Conflict,
        "consulta-no-passado",
        "Esta consulta já passou e não pode ser cancelada nem remarcada.");

    /// <summary>Paginação fora da faixa da Premissa V (página ≥ 1; tamanho entre 1 e 100, padrão 10).</summary>
    public static AppError PaginacaoInvalida => new(
        ErrorClass.Validation,
        "paginacao-invalida",
        "Informe uma página a partir de 1 e um tamanho de página entre 1 e 100.");

    /// <summary>Filtro do histórico (HU-015) fora das situações conhecidas da consulta.</summary>
    public static AppError SituacaoInvalida => new(
        ErrorClass.Validation,
        "situacao-invalida",
        "Informe uma situação válida: scheduled, completed ou cancelled.",
        "situacao");
}
