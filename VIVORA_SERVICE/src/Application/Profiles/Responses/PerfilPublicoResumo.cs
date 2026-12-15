namespace Vivora.Application.Profiles.Responses;

/// <summary>
/// Visão pública do profissional (HU-004 AC2/AC5): somente nome de exibição,
/// especialidades e local único — nenhum dado pessoal (e-mail, conselho, registro) ou
/// clínico atravessa esta fronteira. Só é construída quando o perfil está publicado
/// (aprovado + completo, regra R09); fora disso o caso de uso devolve o não-encontrado,
/// indistinguível de um profissional inexistente.
/// </summary>
/// <param name="Nome">Nome de exibição do profissional.</param>
/// <param name="Especialidades">Especialidades vinculadas, por nome.</param>
/// <param name="Local">Local único de atendimento.</param>
public sealed record PerfilPublicoResumo(
    string Nome,
    IReadOnlyList<EspecialidadeVinculadaResumo> Especialidades,
    LocalAtendimentoResumo Local);
