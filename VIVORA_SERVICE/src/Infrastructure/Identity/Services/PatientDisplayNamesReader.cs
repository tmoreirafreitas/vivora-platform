using Vivora.Application.Identity.Repositories;
using Vivora.Application.Scheduling.Services;

namespace Vivora.Infrastructure.Identity.Services;

/// <summary>
/// Adaptador do dono (Identity) do contrato consumidor de Scheduling (ADR-0001 R1/R2): os nomes
/// de exibição dos pacientes de uma página da agenda do profissional (HU-009 AC1), lidos em lote
/// pelo repositório de contas — uma consulta para a página inteira, nunca um por item. Somente o
/// nome sai por este contrato: e-mail e hash nunca atravessam a fronteira.
/// </summary>
internal sealed class PatientDisplayNamesReader(
    IUserRepository userRepository) : IPatientDisplayNamesReader
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesByIdsAsync(
        IReadOnlyCollection<Guid> patientIds, CancellationToken cancellationToken)
    {
        if (patientIds.Count == 0)
            return new Dictionary<Guid, string>();

        var usuarios = await userRepository.ListByIdsAsync(patientIds, cancellationToken);
        return usuarios.ToDictionary(usuario => usuario.Id, usuario => usuario.FullName);
    }
}
