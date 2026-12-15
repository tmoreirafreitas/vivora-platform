namespace Vivora.Application.Profiles.Repositories;

/// <summary>
/// Linha da fila de validação já montada na leitura (HU-005 AC1): os dados pessoais e
/// profissionais declarados pelo profissional (nome e e-mail da conta, conselho e registro,
/// nomes das especialidades vinculadas), o envio que abriu o ciclo vigente e quantos
/// reenvios este cadastro já teve. É o modelo de leitura do repositório — o caso de uso o
/// traduz para a resposta da borda sem montar nada.
/// </summary>
public sealed record CredenciamentoPendenteLeitura(
    Guid ProfessionalId,
    string Nome,
    string Email,
    string NomeConselho,
    string RegistroConselho,
    DateTimeOffset EnviadoEm,
    int TotalReenvios,
    IReadOnlyList<string> Especialidades);
