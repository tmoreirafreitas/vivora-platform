namespace Vivora.Application.Profiles.Responses;

/// <summary>
/// Um resultado da busca pública (HU-006 AC1/AC3): profissional publicado com as
/// especialidades que atende e o local único de atendimento. Carrega o identificador
/// para a tela ligar à página pública do profissional — e nada além do mínimo público
/// do perfil (HU-004): sem e-mail, conselho, registro ou dado clínico.
/// </summary>
/// <param name="ProfissionalId">Identificador público do profissional (página `/profissionais/{id}`).</param>
/// <param name="Nome">Nome de exibição.</param>
/// <param name="Especialidades">Especialidades vinculadas, por nome.</param>
/// <param name="Local">Local único de atendimento.</param>
public sealed record ProfissionalEncontradoResumo(
    Guid ProfissionalId,
    string Nome,
    IReadOnlyList<EspecialidadeVinculadaResumo> Especialidades,
    LocalAtendimentoResumo Local);
