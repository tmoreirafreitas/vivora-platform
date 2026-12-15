using Microsoft.EntityFrameworkCore;
using Vivora.Application.Clinical.Repositories;
using Vivora.Domain.Clinical;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Clinical.Repositories;

/// <summary>
/// Persistência de exam_requests (DER §3.2): o pedido entra na transação do caso de uso
/// (<c>AddAsync</c> só marca; quem comita é o <c>IUnitOfWork</c>). Nenhum conteúdo clínico
/// vai para log aqui.
/// </summary>
internal sealed class ExamRequestRepository(VivoraDbContext context) : IExamRequestRepository
{
    public async Task AddAsync(ExamRequest request, CancellationToken cancellationToken)
    {
        await context.Set<ExamRequest>().AddAsync(request, cancellationToken);
    }

    public Task<ExamRequest?> GetForAuthorAsync(
        Guid patientId, Guid examRequestId, Guid authorId, CancellationToken cancellationToken) =>
        DoAutor(patientId, examRequestId, authorId)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

    public Task<ExamRequest?> GetForAuthorTrackedAsync(
        Guid patientId, Guid examRequestId, Guid authorId, CancellationToken cancellationToken) =>
        DoAutor(patientId, examRequestId, authorId)
            .FirstOrDefaultAsync(cancellationToken);

    // Recorte único por paciente e autor: pedido alheio ou de outro prontuário não aparece.
    private IQueryable<ExamRequest> DoAutor(Guid patientId, Guid examRequestId, Guid authorId) =>
        context.Set<ExamRequest>()
            .Where(e => e.Id == examRequestId && e.PatientId == patientId && e.ProfessionalId == authorId);
}
