using Vivora.Application.Identity.Repositories;
using Vivora.Application.Scheduling.Services;

namespace Vivora.Infrastructure.Identity.Services;

/// <summary>
/// Adaptador do dono (Identity) do contrato consumidor de Scheduling (ADR-0001 R1/R2): os nomes
/// de exibição dos profissionais de uma página de consultas do paciente (HU-008 AC5), lidos em
/// lote pelo repositório de contas — uma consulta para a página inteira, nunca um por item.
/// Somente o nome sai por este contrato: e-mail e hash nunca atravessam a fronteira.
/// </summary>
internal sealed class ProfessionalDisplayNamesReader(
    IUserRepository userRepository) : IProfessionalDisplayNamesReader
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesByIdsAsync(
        IReadOnlyCollection<Guid> professionalIds, CancellationToken cancellationToken)
    {
        if (professionalIds.Count == 0)
            return new Dictionary<Guid, string>();

        var usuarios = await userRepository.ListByIdsAsync(professionalIds, cancellationToken);
        return usuarios.ToDictionary(usuario => usuario.Id, usuario => usuario.FullName);
    }
}
