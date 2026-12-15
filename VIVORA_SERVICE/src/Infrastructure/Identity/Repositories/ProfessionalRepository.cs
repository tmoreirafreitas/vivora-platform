using Microsoft.EntityFrameworkCore;
using Vivora.Application.Identity.Repositories;
using Vivora.Domain.Identity;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Identity.Repositories;

/// <summary>
/// Repositório de persistência da tabela-âncora professionals (DER §1.2 / M4): o id é o do user —
/// a âncora nunca gera id próprio (ValueGeneratedNever no mapeamento). A leitura por id serve à
/// resolução do papel na sessão do profissional (login, renovação, sessão atual — HU-003).
/// </summary>
internal sealed class ProfessionalRepository(VivoraDbContext context) : IProfessionalRepository
{
    public Task AddAsync(Professional professional, CancellationToken cancellationToken) =>
        context.Set<Professional>().AddAsync(professional, cancellationToken).AsTask();

    public Task<Professional?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Set<Professional>().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
}
