namespace Vivora.Api.Profiles.Requests;

/// <summary>
/// Pedido de salvar o perfil do profissional (HU-004 AC1/AC4): o conjunto completo de
/// especialidades escolhidas no catálogo fixo e o local único de atendimento (cidade
/// obrigatória; região e endereço opcionais). A validação de formato é FluentValidation
/// na borda (ADR-0008 regra 4); a existência das especialidades no catálogo ativo é regra
/// de negócio do caso de uso (ProfilesErrors). Substituir é o contrato: o pedido traz o
/// conjunto final, não um delta.
/// </summary>
/// <param name="Especialidades">Ids das especialidades do catálogo (ao menos um).</param>
/// <param name="Cidade">Cidade do local de atendimento (não vazia, nem apenas espaços).</param>
/// <param name="Regiao">Região/localidade complementar; opcional.</param>
/// <param name="Endereco">Endereço de exibição no perfil público; opcional.</param>
public sealed record SalvarMeuPerfilRequest(
    IReadOnlyList<Guid>? Especialidades,
    string? Cidade,
    string? Regiao,
    string? Endereco);
