using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.Responses;

/// <summary>
/// Credenciamento do próprio profissional autenticado (AC4 / HU-003, HU-005): situação vigente
/// (pending, approved, rejected), conselho e registro declarados, instante do envio inicial
/// do ciclo vigente e — só quando rejeitado — o motivo da última rejeição, para o profissional
/// saber o que corrigir e reenviar. É o que a área do profissional exibe como
/// "pendente de validação" — a sessão de Identity deliberadamente não carrega este dado
/// (fronteira Profiles × Identity).
/// </summary>
/// <param name="ProfessionalId">Identificador do profissional dono do credenciamento.</param>
/// <param name="StatusCredenciamento">pending, approved ou rejected.</param>
/// <param name="NomeConselho">Conselho declarado no cadastro.</param>
/// <param name="RegistroConselho">Registro declarado no cadastro.</param>
/// <param name="EnviadoEm">Envio que abriu o ciclo de análise vigente.</param>
/// <param name="MotivoRejeicao">Motivo da rejeição vigente; nulo fora do status rejected.</param>
public sealed record CredenciamentoResumo(
    Guid ProfessionalId,
    string StatusCredenciamento,
    string NomeConselho,
    string RegistroConselho,
    DateTimeOffset EnviadoEm,
    string? MotivoRejeicao)
{
    /// <summary>Monta o resumo a partir da entidade e do motivo vigente já resolvido pelo caso de uso.</summary>
    public static CredenciamentoResumo From(ProfessionalCredentialing credentialing, string? motivoRejeicao) =>
        new(
            credentialing.ProfessionalId,
            credentialing.Status,
            credentialing.CouncilName,
            credentialing.CouncilRegistration,
            credentialing.SubmittedAt,
            motivoRejeicao);
}
