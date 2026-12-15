namespace Vivora.Application.Profiles.Commands;

/// <summary>
/// Comando de salvar o próprio perfil (HU-004 AC1/AC4): o conjunto final de especialidades
/// do catálogo e o local único de atendimento. O pedido traz o conjunto completo — salvar
/// substitui vínculos fora dele e cria os que entraram; o local é único por construção
/// (upsert). Cidade já validada na borda; endereço e região são opcionais.
/// </summary>
/// <param name="ProfessionalId">Profissional dono do perfil (extraído do access JWT pela borda).</param>
/// <param name="EspecialidadeIds">Ids escolhidos no catálogo (ao menos um, sem repetição).</param>
/// <param name="Endereco">Endereço de exibição; opcional.</param>
/// <param name="Cidade">Cidade do atendimento.</param>
/// <param name="Regiao">Região/localidade complementar; opcional.</param>
public sealed record SalvarMeuPerfilCommand(
    Guid ProfessionalId,
    IReadOnlyList<Guid> EspecialidadeIds,
    string? Endereco,
    string Cidade,
    string? Regiao);
