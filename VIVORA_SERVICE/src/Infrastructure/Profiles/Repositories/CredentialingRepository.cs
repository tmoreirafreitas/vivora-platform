using Microsoft.EntityFrameworkCore;
using Vivora.Application.Kernel;
using Vivora.Application.Profiles.Repositories;
using Vivora.Domain.Catalog;
using Vivora.Domain.Identity;
using Vivora.Domain.Profiles;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Profiles.Repositories;

/// <summary>
/// Persistência de professional_credentialing (DER §1.4) e da fila de validação (HU-005).
/// A leitura do status do próprio profissional usa AsNoTracking: é consulta informativa
/// para DTO, sem alteração. As transições (aprovar/rejeitar/reenviar) usam a leitura
/// rastreada — a mutação é da entidade, o commit é do caso de uso. A fila pagina na origem
/// (Premissa V: filtro, ordenação FIFO com desempate determinístico e contagem no banco) e
/// monta a página com consultas em lote — contas, contagem de envios e especialidades por
/// conjunto de ids, nunca linha a linha (sem N+1).
/// </summary>
internal sealed class CredentialingRepository(VivoraDbContext context) : ICredentialingRepository
{
    public Task AddAsync(ProfessionalCredentialing credentialing, CancellationToken cancellationToken) =>
        context.Set<ProfessionalCredentialing>().AddAsync(credentialing, cancellationToken).AsTask();

    public Task<ProfessionalCredentialing?> GetByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken) =>
        context.Set<ProfessionalCredentialing>()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ProfessionalId == professionalId, cancellationToken);

    public Task<ProfessionalCredentialing?> GetByProfessionalIdTrackedAsync(
        Guid professionalId, CancellationToken cancellationToken) =>
        context.Set<ProfessionalCredentialing>()
            .FirstOrDefaultAsync(c => c.ProfessionalId == professionalId, cancellationToken);

    public async Task<PagedList<CredenciamentoPendenteLeitura>> ListPendingAsync(
        int pageNumber, int pageSize, CancellationToken cancellationToken)
    {
        var pagina = await context.Set<ProfessionalCredentialing>()
            .AsNoTracking()
            .Where(c => c.Status == CredentialingStatus.Pending)
            .OrderBy(c => c.SubmittedAt)
            .ThenBy(c => c.ProfessionalId)
            .ToPagedListAsync(pageNumber, pageSize, cancellationToken);

        if (pagina.Count == 0)
        {
            return new PagedList<CredenciamentoPendenteLeitura>(
                [], pagina.TotalCount, pagina.PageNumber, pagina.PageSize);
        }

        var professionalIds = pagina.Select(credenciamento => credenciamento.ProfessionalId).ToList();

        var contas = await CarregarContasAsync(professionalIds, cancellationToken);
        var enviosPorProfissional = await ContarEnviosAsync(professionalIds, cancellationToken);
        var especialidadesPorProfissional =
            await CarregarEspecialidadesAsync(professionalIds, cancellationToken);

        var itens = pagina.Select(credenciamento =>
        {
            // Conta da fila é invariante do cadastro (user + âncora + credenciamento na
            // mesma transação; FKs RESTRICT): ausência é dado inconsistente, não linha pulada.
            if (!contas.TryGetValue(credenciamento.ProfessionalId, out var conta))
            {
                throw new Vivora.Domain.Kernel.InvariantViolationException(
                    $"O credenciamento {credenciamento.ProfessionalId} está na fila sem a conta correspondente (invariante do cadastro).");
            }
            var totalEnvios = enviosPorProfissional.TryGetValue(
                credenciamento.ProfessionalId, out var total) ? total : 1;

            return new CredenciamentoPendenteLeitura(
                credenciamento.ProfessionalId,
                conta.FullName,
                conta.Email,
                credenciamento.CouncilName,
                credenciamento.CouncilRegistration,
                credenciamento.SubmittedAt,
                // O primeiro envio é o ato do cadastro; reenvio conta a partir do segundo.
                Math.Max(0, totalEnvios - 1),
                especialidadesPorProfissional.TryGetValue(
                    credenciamento.ProfessionalId, out var nomes) ? nomes : []);
        }).ToList();

        return new PagedList<CredenciamentoPendenteLeitura>(
            itens, pagina.TotalCount, pagina.PageNumber, pagina.PageSize);
    }

    private async Task<Dictionary<Guid, User>> CarregarContasAsync(
        List<Guid> professionalIds, CancellationToken cancellationToken) =>
        await context.Set<User>()
            .AsNoTracking()
            .Where(user => professionalIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, cancellationToken);

    private async Task<Dictionary<Guid, int>> ContarEnviosAsync(
        List<Guid> professionalIds, CancellationToken cancellationToken) =>
        await context.Set<CredentialingSubmission>()
            .AsNoTracking()
            .Where(submission => professionalIds.Contains(submission.ProfessionalId))
            .GroupBy(submission => submission.ProfessionalId)
            .Select(group => new { ProfessionalId = group.Key, Total = group.Count() })
            .ToDictionaryAsync(group => group.ProfessionalId, group => group.Total, cancellationToken);

    private async Task<Dictionary<Guid, IReadOnlyList<string>>> CarregarEspecialidadesAsync(
        List<Guid> professionalIds, CancellationToken cancellationToken)
    {
        var especialidades = await context.Set<ProfessionalSpecialty>()
            .AsNoTracking()
            .Where(link => professionalIds.Contains(link.ProfessionalId))
            .Join(
                context.Set<Specialty>(),
                link => link.SpecialtyId,
                specialty => specialty.Id,
                (link, specialty) => new { link.ProfessionalId, specialty.Name })
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);

        return especialidades
            .GroupBy(item => item.ProfessionalId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group.Select(item => item.Name).ToList());
    }
}
