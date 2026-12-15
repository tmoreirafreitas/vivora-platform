using Vivora.Application.Identity.Repositories;
using Vivora.Application.Profiles.Services;

namespace Vivora.Infrastructure.Identity.Services;

/// <summary>
/// Adaptador do dono (Identity) do contrato consumidor de Profiles (ADR-0001 R1/R2): lê o
/// nome de exibição da conta (users.full_name) para o perfil público do profissional.
/// Somente o nome sai por este contrato — e-mail e hash nunca atravessam a fronteira.
/// </summary>
internal sealed class ProfessionalDisplayNameReader(
    IUserRepository userRepository) : IProfessionalDisplayNameReader
{
    public async Task<string?> GetDisplayNameAsync(
        Guid professionalId, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdAsync(professionalId, cancellationToken);
        return user?.FullName;
    }
}
