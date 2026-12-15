namespace Vivora.Application.Profiles.Responses;

/// <summary>
/// Item da fila de validação do administrador (HU-005 AC1): o cadastro pendente com os dados
/// pessoais e profissionais declarados — nome e e-mail da conta, conselho e registro,
/// especialidades vinculadas —, o envio que abriu o ciclo vigente e quantos reenvios o
/// cadastro já teve. Visível só para o papel admin (LGPD: só o necessário para decidir).
/// </summary>
/// <param name="ProfessionalId">Identificador do profissional dono do credenciamento.</param>
/// <param name="Nome">Nome declarado na conta.</param>
/// <param name="Email">E-mail da conta.</param>
/// <param name="NomeConselho">Conselho declarado no cadastro.</param>
/// <param name="RegistroConselho">Registro declarado no cadastro.</param>
/// <param name="EnviadoEm">Envio que abriu o ciclo de análise vigente.</param>
/// <param name="TotalReenvios">Reenvios já feitos neste cadastro (0 no primeiro envio).</param>
/// <param name="Especialidades">Nomes das especialidades vinculadas no cadastro/perfil.</param>
public sealed record CredenciamentoPendenteResumo(
    Guid ProfessionalId,
    string Nome,
    string Email,
    string NomeConselho,
    string RegistroConselho,
    DateTimeOffset EnviadoEm,
    int TotalReenvios,
    IReadOnlyList<string> Especialidades);
