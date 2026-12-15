using Vivora.Domain.Kernel;

namespace Vivora.Application.Clinical.Errors;

/// <summary>
/// Catálogo de erros tipados do módulo Clinical (ADR-0008: código estável por regra —
/// contrato com o frontend). Mensagens em pt-BR prontas para exibição; o campo aponta a
/// entrada responsável quando o erro se refere a um campo de entrada. Nenhuma mensagem de
/// erro carrega conteúdo clínico (Premissa VI).
/// </summary>
public static class ClinicalErrors
{
    /// <summary>
    /// Consulta inexistente ou de outro profissional (HU-012 AC4): os dois casos devolvem o
    /// mesmo erro — sem confirmar que a consulta existe ou quem é o profissional dela
    /// (anti-enumeração, como na agenda da HU-009).
    /// </summary>
    public static AppError ConsultaNaoEncontrada => new(
        ErrorClass.NotFound,
        "consulta-nao-encontrada",
        "Consulta não encontrada.");

    /// <summary>
    /// A consulta ainda não foi marcada como realizada (HU-012 AC2): o registro de
    /// atendimento só existe sobre consulta concluída — agendada ou cancelada não registra.
    /// </summary>
    public static AppError ConsultaNaoRealizada => new(
        ErrorClass.Conflict,
        "consulta-nao-realizada",
        "Esta consulta ainda não foi marcada como realizada. O registro fica disponível depois da realização.");

    /// <summary>
    /// O pedido de exames só se vincula a atendimento já realizado (HU-015 AC4): mesmo código
    /// do registro — o frontend trata os dois iguais —, com a mensagem do pedido.
    /// </summary>
    public static AppError ConsultaNaoRealizadaParaPedido => new(
        ErrorClass.Conflict,
        "consulta-nao-realizada",
        "Esta consulta ainda não foi marcada como realizada. O pedido só pode ser vinculado a um atendimento realizado.");

    /// <summary>
    /// A consulta já tem registro (HU-012 AC1/AC3): um registro por consulta — o caminho é
    /// editar o existente, nunca criar um segundo.
    /// </summary>
    public static AppError RegistroJaExiste => new(
        ErrorClass.Conflict,
        "registro-ja-existe",
        "Esta consulta já tem um registro de atendimento. Edite o registro existente.");

    /// <summary>
    /// A consulta realizada ainda não tem registro (HU-012 AC1), ou o registro lido/editado
    /// não é do profissional chamante: os dois casos devolvem o mesmo erro — sem revelar
    /// autoria alheia (anti-enumeração). Para o dono, é o sinal de que o caminho é criar.
    /// </summary>
    public static AppError RegistroNaoEncontrado => new(
        ErrorClass.NotFound,
        "registro-nao-encontrado",
        "Registro de atendimento não encontrado.");

    /// <summary>
    /// Prontuário inalcançável para este profissional (HU-012 AC4/AC5): paciente inexistente
    /// ou sem vínculo de atendimento com ele devolvem o mesmo erro — o prontuário de quem não
    /// se atende nem se confirma que existe (R04, anti-enumeração).
    /// </summary>
    public static AppError ProntuarioNaoEncontrado => new(
        ErrorClass.NotFound,
        "prontuario-nao-encontrado",
        "Prontuário não encontrado.");

    /// <summary>Paginação fora da faixa da Premissa V (página ≥ 1; tamanho entre 1 e 100, padrão 10).</summary>
    public static AppError PaginacaoInvalida => new(
        ErrorClass.Validation,
        "paginacao-invalida",
        "Informe uma página a partir de 1 e um tamanho de página entre 1 e 100.");

    /// <summary>Filtro por nome acima do teto da lista de pacientes (HU-013): entrada externa sempre limitada.</summary>
    public static AppError FiltroNomeInvalido => new(
        ErrorClass.Validation,
        "filtro-nome-invalido",
        "Busque pelo nome com até 100 caracteres.",
        Field: "nome");

    /// <summary>Conteúdo em branco ou acima do teto da HU-012 (validação de campo na borda e no caso de uso).</summary>
    public static AppError ConteudoInvalido => new(
        ErrorClass.Validation,
        "conteudo-invalido",
        "Escreva o registro do atendimento com até 10.000 caracteres.",
        Field: "conteudo");

    /// <summary>Exames em branco ou acima do teto da HU-014 (2.000 caracteres sobre o texto aparado).</summary>
    public static AppError ExamesInvalidos => new(
        ErrorClass.Validation,
        "exames-invalidos",
        "Informe os exames pedidos com até 2.000 caracteres.",
        Field: "exames");

    /// <summary>Instruções acima do teto da HU-014 (4.000 caracteres sobre o texto aparado); ausentes são válidas.</summary>
    public static AppError InstrucoesInvalidas => new(
        ErrorClass.Validation,
        "instrucoes-invalidas",
        "Escreva as instruções com até 4.000 caracteres.",
        Field: "instrucoes");

    /// <summary>
    /// Pedido de exames inexistente, de outro paciente ou de outro autor (HU-014): os casos
    /// devolvem o mesmo erro — sem revelar autoria alheia (anti-enumeração).
    /// </summary>
    public static AppError PedidoExamesNaoEncontrado => new(
        ErrorClass.NotFound,
        "pedido-exames-nao-encontrado",
        "Pedido de exames não encontrado.");
}
