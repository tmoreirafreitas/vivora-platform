using Vivora.Domain.Clinical;

namespace Vivora.Application.Clinical.Repositories;

/// <summary>
/// Porta de exam_requests (DER §3.2): o pedido nasce e é editado pelo autor na fronteira
/// transacional do caso de uso; a leitura avulsa é sempre recortada por paciente e autor —
/// o pedido de outro autor não se confirma (anti-enumeração).
/// </summary>
public interface IExamRequestRepository
{
    /// <summary>Marca o pedido novo para entrar na transação corrente do caso de uso.</summary>
    Task AddAsync(ExamRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// O pedido deste paciente escrito por este autor, sem rastreio; nulo quando não existe
    /// ou pertence a outro paciente ou autor.
    /// </summary>
    Task<ExamRequest?> GetForAuthorAsync(
        Guid patientId, Guid examRequestId, Guid authorId, CancellationToken cancellationToken);

    /// <summary>O mesmo recorte de <see cref="GetForAuthorAsync"/>, rastreado para o autor editar.</summary>
    Task<ExamRequest?> GetForAuthorTrackedAsync(
        Guid patientId, Guid examRequestId, Guid authorId, CancellationToken cancellationToken);
}
