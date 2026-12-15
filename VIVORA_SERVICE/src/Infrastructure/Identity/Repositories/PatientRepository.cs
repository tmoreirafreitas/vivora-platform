using Microsoft.EntityFrameworkCore;
using Vivora.Application.Identity.Repositories;
using Vivora.Domain.Identity;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Identity.Repositories;

/// <summary>
/// Repositório de persistência da tabela-âncora patients (DER §1.2 / M4): o id é o do user — a âncora
/// nunca gera id próprio (ValueGeneratedNever no mapeamento). A leitura por id serve ao
/// login (AC3): é a âncora que declara o papel do access JWT.
/// </summary>
internal sealed class PatientRepository(VivoraDbContext context) : IPatientRepository
{
    public Task AddAsync(Patient patient, CancellationToken cancellationToken) =>
        context.Set<Patient>().AddAsync(patient, cancellationToken).AsTask();

    public Task<Patient?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Set<Patient>().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
}
