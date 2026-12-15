namespace Vivora.Application.Profiles.Responses;

/// <summary>
/// Perfil editável do próprio profissional autenticado (HU-004 AC1/AC5): nome de exibição,
/// situação do credenciamento, especialidades já vinculadas, o local único quando
/// configurado e os derivados de publicação (completo/publicado pela política única de
/// Profiles). O dono vê o próprio perfil em qualquer situação — inclusive incompleto —
/// para configurá-lo; é a visão pública (PerfilPublicoResumo) que só existe quando
/// publicado.
/// </summary>
/// <param name="Nome">Nome de exibição da conta.</param>
/// <param name="StatusCredenciamento">pending, approved ou rejected.</param>
/// <param name="PerfilCompleto">Local cadastrado e ao menos uma especialidade.</param>
/// <param name="Publicado">Credenciamento aprovado com o perfil completo (regra R09).</param>
/// <param name="Especialidades">Especialidades vinculadas, por nome.</param>
/// <param name="Local">Local único configurado; nulo enquanto não configurado.</param>
public sealed record MeuPerfilResumo(
    string Nome,
    string StatusCredenciamento,
    bool PerfilCompleto,
    bool Publicado,
    IReadOnlyList<EspecialidadeVinculadaResumo> Especialidades,
    LocalAtendimentoResumo? Local);
