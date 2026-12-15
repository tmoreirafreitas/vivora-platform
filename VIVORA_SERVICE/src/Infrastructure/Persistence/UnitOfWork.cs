using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Vivora.Application.Identity.Errors;

namespace Vivora.Infrastructure.Persistence;

/// <summary>
/// Unit of work da persistência: um único SaveChangesAsync por caso de uso de identidade. A violação
/// da constraint ux_users_email (SqlState 23505) é condição previsível de negócio — vira
/// o erro tipado email-duplicado (AC2) com rollback automático da transação do provedor,
/// sem conta criada. Qualquer outra falha de persistência é falha técnica (exceção de
/// base a — ADR-0008 regra 7) e sobe para o middleware único da Api.
/// </summary>
internal sealed class UnitOfWork(VivoraDbContext context) : IUnitOfWork
{
    public async Task<Result> CommitAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return Result.Ok();
        }
        catch (DbUpdateException excecao) when (
            excecao.InnerException is PostgresException
            {
                SqlState: "23505",
                ConstraintName: "ux_users_email",
            })
        {
            // AC2: corrida entre cadastros simultâneos do mesmo e-mail — o índice único
            // fecha a janela que a verificação antecipada não cobre; rollback implícito.
            return Result.Fail(IdentityErrors.EmailDuplicado);
        }
        catch (DbUpdateException excecao)
        {
            throw new TechnicalFailureException(
                "Falha de persistência ao consolidar a operação de identidade.",
                excecao);
        }
    }
}
