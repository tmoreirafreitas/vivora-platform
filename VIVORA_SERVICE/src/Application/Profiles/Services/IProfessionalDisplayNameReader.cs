namespace Vivora.Application.Profiles.Services;

/// <summary>
/// Contrato consumidor do módulo Profiles com o Identity (ADR-0001 R1/R2): o nome de
/// exibição do profissional mora em <c>users</c> (Identity) e o perfil é de Profiles — a
/// leitura entra por este contrato, implementado pelo adaptador do módulo dono, sem o
/// Profiles conhecer o repositório de contas. Devolve nulo quando a conta não existe
/// (quem chama decide o que isso significa no seu caso de uso).
/// </summary>
public interface IProfessionalDisplayNameReader
{
    Task<string?> GetDisplayNameAsync(Guid professionalId, CancellationToken cancellationToken);
}
