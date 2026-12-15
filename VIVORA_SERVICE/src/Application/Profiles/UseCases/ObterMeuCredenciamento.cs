using Vivora.Domain.Kernel;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Profiles.Responses;
using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.UseCases;

/// <summary>
/// AC4 (HU-003) + HU-005 AC3: o profissional consulta o próprio credenciamento para ver o
/// status na sua área — e, quando rejeitado, o motivo da última rejeição que diz o que
/// corrigir antes de reenviar. O dono vem sempre do access JWT (a borda extrai o sub) — não
/// há parâmetro de recurso a adulterar. Profissional autenticado sem credenciamento é estado
/// impossível (o cadastro grava conta e credenciamento na mesma transação): invariante
/// violada, não erro de negócio. Rejeitado sem análise de rejeição também é dado
/// inconsistente: invariante violada, nunca motivo inventado.
/// </summary>
public sealed class ObterMeuCredenciamento(
    ICredentialingRepository credentialingRepository,
    ICredentialingReviewRepository reviewRepository)
{
    public async Task<Result<CredenciamentoResumo>> ExecuteAsync(
        Guid professionalId, CancellationToken cancellationToken)
    {
        var credenciamento = await credentialingRepository.GetByProfessionalIdAsync(
            professionalId, cancellationToken);
        if (credenciamento is null)
            throw new InvariantViolationException(
                $"O profissional {professionalId} não possui credenciamento (invariante do cadastro).");

        string? motivoRejeicao = null;
        if (credenciamento.Status == CredentialingStatus.Rejected)
        {
            var ultimaAnalise = await reviewRepository.GetLatestByProfessionalIdAsync(
                professionalId, cancellationToken);
            if (ultimaAnalise is null ||
                ultimaAnalise.Decision != CredentialingDecision.Rejected ||
                ultimaAnalise.Reason is null)
            {
                throw new InvariantViolationException(
                    $"O profissional {professionalId} está rejeitado sem análise de rejeição (invariante da validação).");
            }

            motivoRejeicao = ultimaAnalise.Reason;
        }

        return Result<CredenciamentoResumo>.Ok(CredenciamentoResumo.From(credenciamento, motivoRejeicao));
    }
}
