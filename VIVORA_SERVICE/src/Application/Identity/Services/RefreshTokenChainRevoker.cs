using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Vivora.Domain.Identity;

using Vivora.Application.Identity.Repositories;
namespace Vivora.Application.Identity.Services;

/// <summary>
/// Revogação da FAMÍLIA de uma sessão de refresh (SEG-A07): percorre a cadeia de rotação
/// a partir de um token (ReplacedById, na direção dos substitutos) e revoga todos os elos
/// ainda ativos. Cada rotação revoga o elo anterior, então caminhar para frente a partir
/// do token reapresentado cobre exatamente os tokens que ainda tinham acesso. O commit é
/// do <see cref="IUnitOfWork"/> — um único SaveChanges por operação.
/// </summary>
public sealed class RefreshTokenChainRevoker(
    IRefreshTokenRepository refreshTokenRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result> RevogarApartirDeAsync(RefreshToken origem, CancellationToken cancellationToken)
    {
        var agora = timeProvider.GetUtcNow();
        var atual = origem;

        while (true)
        {
            atual.RevokeAt(agora);

            if (atual.ReplacedById is not { } substitutoId)
                break;

            var substituto = await refreshTokenRepository.GetByIdAsync(substitutoId, cancellationToken);
            if (substituto is null)
                break;

            atual = substituto;
        }

        // ADR-0008 regra 7: o commit devolve Result (condições previsíveis); falha técnica
        // real já sobe como exceção da Infrastructure e é tratada no limite da Api —
        // Application não lança a base (a), só propaga o resultado.
        return await unitOfWork.CommitAsync(cancellationToken);
    }
}
