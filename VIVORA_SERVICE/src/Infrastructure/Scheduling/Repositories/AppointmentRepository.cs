using Microsoft.EntityFrameworkCore;
using Npgsql;
using Vivora.Application.Kernel;
using Vivora.Application.Scheduling.Errors;
using Vivora.Application.Scheduling.Repositories;
using Vivora.Domain.Kernel;
using Vivora.Domain.Notifications;
using Vivora.Domain.Scheduling;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Scheduling.Repositories;

/// <summary>
/// Persistência de appointments (DER §2.4): leituras sempre limitadas ao sujeito e ao período,
/// sem tracking (são informativas). A confirmação executa numa única transação — consulta e
/// vínculo — porque o vínculo nasce do agendamento e nunca sobrevive a uma consulta que não
/// persistiu (HU-008 AC6). A disputa simultânea é decidida pelas EXCLUDE do banco
/// (ex_appointments_no_overlap_*): a violação 23P01 é fluxo normal, convertido aqui, na borda,
/// no erro de negócio da constraint violada (ADR-0005 item 5) — a exceção de persistência não
/// sobe para a Application. A contenção simultânea do gist pode ainda deadlockar (40P01) em vez
/// de esperar: nesse caso a transação inteira é refeita (limitada) e a nova tentativa esbarra
/// na EXCLUDE já commitada pelo vencedor, voltando o mesmo erro tipado.
/// </summary>
internal sealed class AppointmentRepository(VivoraDbContext context) : IAppointmentRepository
{
    private const string ExclusionViolationSqlState = "23P01";
    private const string DeadlockSqlState = "40P01";
    private const string ProfessionalOverlapConstraint = "ex_appointments_no_overlap_professional";
    private const string PatientOverlapConstraint = "ex_appointments_no_overlap_patient";

    /// <summary>Tentativas da escrita disputada quando a contenção simultânea deadlocka (40P01).</summary>
    private const int MaxTentativasEscritaDisputada = 3;

    public async Task<IReadOnlyList<Appointment>> ListOverlappingByProfessionalAsync(
        Guid professionalId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        await context.Set<Appointment>()
            .AsNoTracking()
            .Where(a => a.ProfessionalId == professionalId && a.Status == AppointmentStatus.Scheduled
                && a.StartsAt < to && a.EndsAt > from)
            .OrderBy(a => a.StartsAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Appointment>> ListOverlappingByPatientAsync(
        Guid patientId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        await context.Set<Appointment>()
            .AsNoTracking()
            .Where(a => a.PatientId == patientId && a.Status == AppointmentStatus.Scheduled
                && a.StartsAt < to && a.EndsAt > from)
            .OrderBy(a => a.StartsAt)
            .ToListAsync(cancellationToken);

    public Task<PagedList<Appointment>> ListUpcomingByPatientAsync(
        Guid patientId, DateTimeOffset now, int pagina, int tamanhoPagina, CancellationToken cancellationToken) =>
        context.Set<Appointment>()
            .AsNoTracking()
            .Where(a => a.PatientId == patientId
                && (a.Status == AppointmentStatus.Scheduled || a.Status == AppointmentStatus.Cancelled)
                && a.StartsAt >= now)
            .OrderBy(a => a.StartsAt)
            .ThenBy(a => a.Id)
            .ToPagedListAsync(pagina, tamanhoPagina, cancellationToken);

    public Task<PagedList<Appointment>> ListHistoryByPatientAsync(
        Guid patientId, string? status, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        var consultas = context.Set<Appointment>()
            .AsNoTracking()
            .Where(a => a.PatientId == patientId);

        if (status is not null)
            consultas = consultas.Where(a => a.Status == status);

        return consultas
            .OrderByDescending(a => a.StartsAt)
            .ThenByDescending(a => a.Id)
            .ToPagedListAsync(pagina, tamanhoPagina, cancellationToken);
    }

    public Task<PagedList<Appointment>> ListUpcomingByProfessionalAsync(
        Guid professionalId, DateTimeOffset now, int pagina, int tamanhoPagina, CancellationToken cancellationToken) =>
        context.Set<Appointment>()
            .AsNoTracking()
            .Where(a => a.ProfessionalId == professionalId && a.StartsAt >= now)
            .OrderBy(a => a.StartsAt)
            .ThenBy(a => a.Id)
            .ToPagedListAsync(pagina, tamanhoPagina, cancellationToken);

    public Task<Appointment?> GetByIdAndProfessionalIdTrackedAsync(
        Guid appointmentId, Guid professionalId, CancellationToken cancellationToken) =>
        context.Set<Appointment>()
            .FirstOrDefaultAsync(
                a => a.Id == appointmentId && a.ProfessionalId == professionalId,
                cancellationToken);

    public Task<Appointment?> GetByIdAndPatientIdTrackedAsync(
        Guid appointmentId, Guid patientId, CancellationToken cancellationToken) =>
        context.Set<Appointment>()
            .FirstOrDefaultAsync(
                a => a.Id == appointmentId && a.PatientId == patientId,
                cancellationToken);

    public Task<Appointment?> GetByIdAsync(
        Guid appointmentId, CancellationToken cancellationToken) =>
        context.Set<Appointment>()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

    public Task<bool> ExistsCareLinkAsync(
        Guid patientId, Guid professionalId, CancellationToken cancellationToken) =>
        context.Set<CareLink>()
            .AsNoTracking()
            .AnyAsync(
                link => link.PatientId == patientId && link.ProfessionalId == professionalId,
                cancellationToken);

    public Task<Result<Appointment>> SaveNewBookingAsync(
        Appointment appointment, CareLink careLink, IReadOnlyList<Notification> notificacoes,
        CancellationToken cancellationToken) =>
        ExecutarComRetryAsync(
            () => ConfirmarUmaVezAsync(appointment, careLink, notificacoes, cancellationToken),
            // Entre tentativas as entidades detached voltam a ser Added pela próxima tentativa.
            () =>
            {
                context.Entry(appointment).State = EntityState.Detached;
                foreach (var notificacao in notificacoes)
                    context.Entry(notificacao).State = EntityState.Detached;
            },
            "confirmar a consulta",
            cancellationToken);

    /// <summary>
    /// Uma tentativa da confirmação transacional (HU-008): a consulta entra, as notificações do
    /// evento (HU-011) entram e o vínculo nasce na mesma transação — a disputa perdida nunca
    /// deixa nenhum dos três para trás.
    /// </summary>
    private async Task<Result<Appointment>?> ConfirmarUmaVezAsync(
        Appointment appointment, CareLink careLink, IReadOnlyList<Notification> notificacoes,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.Set<Appointment>().Add(appointment);
        AdicionarNotificacoesNovas(notificacoes);

        return await SalvarUmaVezAsync(
            transaction, appointment,
            () => InserirVinculoSeAusenteAsync(careLink, cancellationToken),
            "confirmar a consulta", cancellationToken);
    }

    public Task<Result<Appointment>> SaveRescheduledBookingAsync(
        Appointment appointment, IReadOnlyList<Notification> notificacoesNovas,
        CancellationToken cancellationToken) =>
        // A entidade segue Modified com os novos valores entre tentativas — a nova tentativa
        // esbarra na EXCLUDE já commitada pelo vencedor, voltando o mesmo erro tipado.
        ExecutarComRetryAsync(
            () => RemarcarUmaVezAsync(appointment, notificacoesNovas, cancellationToken),
            () => { },
            "remarcar a consulta",
            cancellationToken);

    /// <summary>
    /// Uma tentativa da remarcação transacional (HU-010): o UPDATE do intervalo — antigo liberado
    /// e novo garantido no mesmo commit — junto das notificações novas do ato (HU-011); o
    /// lembrete re-marcado segue rastreado e entra no mesmo SaveChanges.
    /// </summary>
    private async Task<Result<Appointment>?> RemarcarUmaVezAsync(
        Appointment appointment, IReadOnlyList<Notification> notificacoesNovas,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        AdicionarNotificacoesNovas(notificacoesNovas);

        return await SalvarUmaVezAsync(
            transaction, appointment, null, "remarcar a consulta", cancellationToken);
    }

    /// <summary>Adiciona só as ainda detached — entre tentativas da remarcação as novas seguem Added.</summary>
    private void AdicionarNotificacoesNovas(IReadOnlyList<Notification> notificacoes)
    {
        var notificacoesDetached = notificacoes
            .Where(notificacao => context.Entry(notificacao).State == EntityState.Detached)
            .ToList();
        context.Set<Notification>().AddRange(notificacoesDetached);
    }

    /// <summary>
    /// Regime comum da escrita disputada (confirmar/remarcar): a contenção simultânea do gist
    /// pode deadlockar (40P01) em vez de esperar e cair no 23P01. Deadlock não é desfecho: a
    /// transação inteira é refeita (limitada) — o vencedor já commitou, então a nova tentativa
    /// esbarra na EXCLUDE e volta o erro tipado. <paramref name="entreTentativas"/> é o gesto
    /// de estado entre uma tentativa e outra (a confirmação destaca a entidade; a remarcação,
    /// Modified, nada precisa).
    /// </summary>
    private async Task<Result<Appointment>> ExecutarComRetryAsync(
        Func<Task<Result<Appointment>?>> umaVezAsync,
        Action entreTentativas,
        string acao,
        CancellationToken cancellationToken)
    {
        for (var tentativa = 1; tentativa <= MaxTentativasEscritaDisputada; tentativa++)
        {
            var resultado = await umaVezAsync();
            if (resultado is not null)
                return resultado.Value;

            entreTentativas();
        }

        throw new TechnicalFailureException(
            $"Falha de persistência ao {acao} após disputas simultâneas.");
    }

    /// <summary>
    /// Uma tentativa de salvar na transação aberta: sucesso (com o gesto pós-salvar, se houver)
    /// ou conflito tipado voltam como <c>Result</c>; deadlock (40P01) devolve nulo para o
    /// chamador repetir a transação — a execution strategy do EF o embrulha em
    /// <c>InvalidOperationException</c> dentro da transação explícita, então a varredura
    /// procura o SQLSTATE em toda a cadeia. O rollback desfaz a tentativa inteira (HU-008 AC2,
    /// HU-010 AC3). Qualquer outra falha de persistência é técnica e sobe como base (a).
    /// </summary>
    private async Task<Result<Appointment>?> SalvarUmaVezAsync(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction,
        Appointment appointment,
        Func<Task>? aposSalvarAsync,
        string acao,
        CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException excecao) when (EhConflito(excecao, ProfessionalOverlapConstraint))
        {
            await transaction.RollbackAsync(cancellationToken);
            return Result<Appointment>.Fail(SchedulingErrors.HorarioIndisponivel);
        }
        catch (DbUpdateException excecao) when (EhConflito(excecao, PatientOverlapConstraint))
        {
            await transaction.RollbackAsync(cancellationToken);
            return Result<Appointment>.Fail(SchedulingErrors.ConflitoNaSuaAgenda);
        }
        catch (Exception excecao) when (EhDeadlock(excecao))
        {
            await DescartarTransacaoAsync(transaction, cancellationToken);
            return null;
        }
        catch (Exception excecao) when (excecao is DbUpdateException or InvalidOperationException)
        {
            throw new TechnicalFailureException(
                $"Falha de persistência ao {acao}.", excecao);
        }

        if (aposSalvarAsync is not null)
            await aposSalvarAsync();

        await transaction.CommitAsync(cancellationToken);
        return Result<Appointment>.Ok(appointment);
    }

    private static bool EhConflito(DbUpdateException excecao, string constraint) =>
        excecao.InnerException is PostgresException pg
        && pg.SqlState == ExclusionViolationSqlState
        && pg.ConstraintName == constraint;

    private static bool EhDeadlock(Exception excecao)
    {
        for (var atual = excecao; atual is not null; atual = atual.InnerException)
        {
            if (atual is PostgresException { SqlState: DeadlockSqlState })
                return true;
        }

        return false;
    }

    private static async Task DescartarTransacaoAsync(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        try
        {
            await transaction.RollbackAsync(cancellationToken);
        }
        catch (InvalidOperationException)
        {
            // A execution strategy já encerrou a transação ao desistir da repetição interna.
        }
    }

    /// <summary>
    /// O vínculo é do par, não do ato: ON CONFLICT DO NOTHING dentro da mesma transação —
    /// a segunda consulta do mesmo par não duplica nem derruba a primeira, e a disputa
    /// perdida acima nunca deixa vínculo órfão para trás.
    /// </summary>
    private async Task InserirVinculoSeAusenteAsync(CareLink careLink, CancellationToken cancellationToken) =>
        await context.Database.ExecuteSqlAsync($"""
            INSERT INTO care_links (id, patient_id, professional_id, created_at)
            VALUES ({careLink.Id}, {careLink.PatientId}, {careLink.ProfessionalId}, {careLink.CreatedAt})
            ON CONFLICT (patient_id, professional_id) DO NOTHING
            """, cancellationToken);
}
