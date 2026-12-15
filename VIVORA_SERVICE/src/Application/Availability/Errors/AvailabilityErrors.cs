using Vivora.Domain.Kernel;

namespace Vivora.Application.Availability.Errors;

/// <summary>
/// Catálogo de erros tipados do módulo Availability (ADR-0008: código estável por regra —
/// contrato com o frontend). Mensagens em pt-BR prontas para exibição; o campo aponta a
/// entrada responsável quando o erro se refere a um campo de entrada.
/// </summary>
public static class AvailabilityErrors
{
    /// <summary>
    /// Profissional não publicado (HU-007 AC1): inexistente, não aprovado ou sem perfil
    /// completo devolvem o mesmo erro — sem revelar cadastro, situação ou completude
    /// (anti-enumereração, como no perfil público da HU-004).
    /// </summary>
    public static AppError PerfilNaoEncontrado => new(
        ErrorClass.NotFound,
        "perfil-nao-encontrado",
        "Perfil não encontrado.");

    /// <summary>Paginação fora da faixa da Premissa V (página ≥ 1; tamanho entre 1 e 100, padrão 10).</summary>
    public static AppError PaginacaoInvalida => new(
        ErrorClass.Validation,
        "paginacao-invalida",
        "Informe uma página a partir de 1 e um tamanho de página entre 1 e 100.");

    /// <summary>Janela de horários livres invertida (fim não posterior ao início informado).</summary>
    public static AppError PeriodoInvalido => new(
        ErrorClass.Validation,
        "periodo-invalido",
        "O período informado precisa terminar depois de começar.",
        Field: "fim");

    /// <summary>Intervalo da exceção invertido depois da conversão para UTC (saltos de fuso).</summary>
    public static AppError PeriodoInvalidoExcecao => new(
        ErrorClass.Validation,
        "periodo-invalido",
        "O período informado precisa terminar depois de começar.",
        Field: "fimLocal");

    /// <summary>Faixas do mesmo dia se sobrepondo na grade salva (ADR-0006 item 8).</summary>
    public static AppError FaixaSobreposta => new(
        ErrorClass.BusinessRule,
        "faixa-sobreposta",
        "As faixas do mesmo dia não podem se sobrepor. Ajuste os horários e tente novamente.",
        Field: "faixas");

    /// <summary>Duração maior que a menor faixa da grade: a faixa não produziria nenhum horário (ADR-0006 item 8).</summary>
    public static AppError DuracaoMaiorQueMenorFaixa => new(
        ErrorClass.BusinessRule,
        "duracao-maior-que-a-menor-faixa",
        "A duração do atendimento precisa caber na menor faixa da grade.",
        Field: "duracaoMinutos");

    /// <summary>Exceção pretendida sobrepondo outra exceção já existente do profissional.</summary>
    public static AppError ExcecaoSobreposta => new(
        ErrorClass.Conflict,
        "excecao-sobreposta",
        "Você já tem um bloqueio nesse período. Remova o anterior ou escolha outro horário.");

    /// <summary>Exceção sobre período já encerrado: bloquear o passado não muda horário nenhum.</summary>
    public static AppError ExcecaoNoPassado => new(
        ErrorClass.Validation,
        "excecao-no-passado",
        "Este período já passou. Escolha um período futuro para bloquear.",
        Field: "inicioLocal");

    /// <summary>
    /// Bloqueio sobre período com consultas marcadas (HU-007 AC3): a exceção nunca cancela
    /// consulta — o profissional cancela as afetadas antes e bloqueia depois.
    /// </summary>
    public static AppError PeriodoComConsultas => new(
        ErrorClass.Conflict,
        "periodo-com-consultas",
        "Este período já tem consultas marcadas. Cancele as consultas afetadas antes de concluir o bloqueio.");

    /// <summary>Exceção inexistente ou de outro profissional: o mesmo erro, sem revelar existência (anti-enumeração).</summary>
    public static AppError ExcecaoNaoEncontrada => new(
        ErrorClass.NotFound,
        "excecao-nao-encontrada",
        "Bloqueio não encontrado.");

    /// <summary>Início local que não existe no fuso do profissional (salto de horário de verão).</summary>
    public static AppError InicioLocalInvalido => new(
        ErrorClass.Validation,
        "horario-local-invalido",
        "Este horário não existe no seu fuso (transição de horário de verão). Escolha outro horário.",
        Field: "inicioLocal");

    /// <summary>Fim local que não existe no fuso do profissional (salto de horário de verão).</summary>
    public static AppError FimLocalInvalido => new(
        ErrorClass.Validation,
        "horario-local-invalido",
        "Este horário não existe no seu fuso (transição de horário de verão). Escolha outro horário.",
        Field: "fimLocal");
}
