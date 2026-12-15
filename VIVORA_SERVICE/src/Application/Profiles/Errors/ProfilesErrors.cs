using Vivora.Domain.Kernel;

namespace Vivora.Application.Profiles.Errors;

/// <summary>
/// Catálogo de erros tipados do módulo Profiles (ADR-0008: código estável por regra —
/// contrato com o frontend). Mensagens em pt-BR prontas para exibição; o campo aponta a
/// entrada responsável quando o erro se refere a um campo de entrada.
/// </summary>
public static class ProfilesErrors
{
    /// <summary>
    /// Especialidade fora do catálogo ativo (HU-003 AC2): id inexistente ou de especialidade
    /// desativada — a escolha sempre cai dentro do catálogo fixo do produto. Um único erro
    /// para a lista inteira: a orientação é atualizar a seleção, sem apontar item a item.
    /// </summary>
    public static AppError EspecialidadeInvalida => new(
        ErrorClass.BusinessRule,
        "especialidade-invalida",
        "Uma ou mais especialidades selecionadas não estão disponíveis. Atualize a lista e tente novamente.",
        Field: "especialidades");

    /// <summary>
    /// Perfil público inexistente (HU-004 AC2/AC3): profissional desconhecido, não
    /// aprovado ou com o perfil incompleto devolvem o mesmo erro — sem revelar se o
    /// cadastro existe, está pendente ou só falta completá-lo.
    /// </summary>
    public static AppError PerfilNaoEncontrado => new(
        ErrorClass.NotFound,
        "perfil-nao-encontrado",
        "Perfil não encontrado.");

    /// <summary>
    /// Paginação da fila de validação fora da faixa da Premissa V (página ≥ 1; tamanho
    /// entre 1 e 100, padrão 10): nenhuma consulta retorna volume sem limite explícito.
    /// </summary>
    public static AppError PaginacaoInvalida => new(
        ErrorClass.Validation,
        "paginacao-invalida",
        "Informe uma página a partir de 1 e um tamanho de página entre 1 e 100.");

    /// <summary>
    /// Busca pública sem a especialidade (HU-006, decisão de produto): a especialidade do
    /// catálogo é o ponto de partida da busca — sem ela não há consulta a executar. A
    /// localidade é refinamento opcional; a especialidade, não.
    /// </summary>
    public static AppError EspecialidadeObrigatoria => new(
        ErrorClass.Validation,
        "especialidade-obrigatoria",
        "Informe a especialidade para buscar profissionais.",
        Field: "especialidadeId");

    /// <summary>
    /// Análise sobre profissional sem credenciamento (HU-005): o administrador agiu sobre um
    /// identificador inexistente — nada foi alterado.
    /// </summary>
    public static AppError CredenciamentoNaoEncontrado => new(
        ErrorClass.NotFound,
        "credenciamento-nao-encontrado",
        "Credenciamento não encontrado.");

    /// <summary>
    /// Análise sobre credenciamento que não está pendente (HU-005): já aprovado ou rejeitado
    /// neste ciclo — aprovar ou rejeitar de novo é conflito de estado, não nova análise.
    /// </summary>
    public static AppError CredenciamentoNaoPendente => new(
        ErrorClass.Conflict,
        "credenciamento-nao-pendente",
        "Este credenciamento não está pendente de análise.");

    /// <summary>
    /// Reenvio de credenciamento que não está rejeitado (HU-005): pendente já aguarda
    /// análise e aprovado não precisa reenviar.
    /// </summary>
    public static AppError CredenciamentoNaoRejeitado => new(
        ErrorClass.Conflict,
        "credenciamento-nao-rejeitado",
        "Somente um cadastro rejeitado pode ser reenviado para nova análise.");
}
