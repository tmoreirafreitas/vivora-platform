namespace Vivora.Application.Scheduling.Services;

/// <summary>
/// Contrato consumidor de Scheduling (ADR-0001 R1/R2): os nomes de exibição dos profissionais de
/// uma página de consultas — o nome mora em <c>users</c> (Identity) e a consulta é de Scheduling.
/// Um único lote, nunca um por item (Premissa V): ids sem conta simplesmente não voltam no
/// dicionário. Somente o nome sai por este contrato — e-mail e hash nunca atravessam a fronteira.
/// A implementação é do dono dos dados (Identity), na Infrastructure.
/// </summary>
public interface IProfessionalDisplayNamesReader
{
    Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesByIdsAsync(
        IReadOnlyCollection<Guid> professionalIds, CancellationToken cancellationToken);
}
