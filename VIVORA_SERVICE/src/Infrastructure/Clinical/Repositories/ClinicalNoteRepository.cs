using Microsoft.EntityFrameworkCore;
using Vivora.Application.Clinical.Repositories;
using Vivora.Application.Clinical.Responses;
using Vivora.Application.Kernel;
using Vivora.Domain.Clinical;
using Vivora.Domain.Identity;
using Vivora.Domain.Scheduling;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Clinical.Repositories;

/// <summary>
/// Persistência de clinical_notes (DER §3.1): o registro entra na transação do caso de uso
/// (<c>AddAsync</c> só marca; quem comita é o <c>IUnitOfWork</c>) e as leituras são sem
/// rastreio, salvo a da edição pelo autor. Nenhum conteúdo clínico vai para log aqui.
/// </summary>
internal sealed class ClinicalNoteRepository(VivoraDbContext context) : IClinicalNoteRepository
{
    public async Task AddAsync(ClinicalNote note, CancellationToken cancellationToken)
    {
        await context.Set<ClinicalNote>().AddAsync(note, cancellationToken);
    }

    public Task<ClinicalNote?> GetByAppointmentIdAsync(
        Guid appointmentId, CancellationToken cancellationToken) =>
        context.Set<ClinicalNote>()
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.AppointmentId == appointmentId, cancellationToken);

    public Task<ClinicalNote?> GetByAppointmentIdTrackedAsync(
        Guid appointmentId, CancellationToken cancellationToken) =>
        context.Set<ClinicalNote>()
            .FirstOrDefaultAsync(n => n.AppointmentId == appointmentId, cancellationToken);

    // Leitura do prontuário (DER §Vistas, v_medical_record): registros (com o intervalo da
    // consulta de origem) e pedidos de exames do paciente num UNION ALL com o nome do autor,
    // ordenado e paginado no banco (Premissa V). As duas pernas projetam a mesma forma
    // anônima — o que falta a um tipo vai nulo —; a ordenação vem antes da projeção final
    // para o record, porque o EF não traduz OrderBy sobre membro de projeção com construtor.
    public Task<PagedList<ProntuarioItemLinha>> ListByPatientPageAsync(
        ProntuarioRecorte recorte, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        var itens = RegistrosDoRecorte(recorte).Concat(PedidosDoRecorte(recorte));
        var ordenados = recorte.MaisRecentesPrimeiro
            ? itens.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            : itens.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id);

        return ordenados
            .Select(x => new ProntuarioItemLinha(
                x.Kind, x.Id, x.ProfessionalId, x.AuthorName,
                x.AppointmentId, x.AppointmentStartsAt, x.AppointmentEndsAt,
                x.Content, x.Exams, x.Instructions, x.CreatedAt, x.UpdatedAt))
            .ToPagedListAsync(pagina, tamanhoPagina, cancellationToken);
    }

    // Perna dos registros: o intervalo da consulta de origem vem sempre (registro nasce de consulta).
    private IQueryable<ItemPlano> RegistrosDoRecorte(ProntuarioRecorte recorte)
    {
        var patientId = recorte.PatientId;
        var consultaId = recorte.AppointmentId;

        return context.Set<ClinicalNote>()
            .AsNoTracking()
            .Where(n => n.PatientId == patientId && (consultaId == null || n.AppointmentId == consultaId))
            .Join(context.Set<Appointment>(), n => n.AppointmentId, a => a.Id, (n, a) => new { Note = n, Appointment = a })
            .Join(context.Set<User>(), x => x.Note.ProfessionalId, u => u.Id, (x, u) => new ItemPlano
            {
                Kind = ProntuarioItemTipo.Registro,
                Id = x.Note.Id,
                ProfessionalId = x.Note.ProfessionalId,
                AuthorName = u.FullName,
                AppointmentId = x.Note.AppointmentId,
                AppointmentStartsAt = x.Appointment.StartsAt,
                AppointmentEndsAt = x.Appointment.EndsAt,
                Content = x.Note.Content,
                Exams = null,
                Instructions = null,
                CreatedAt = x.Note.CreatedAt,
                UpdatedAt = x.Note.UpdatedAt,
            });
    }

    // Perna dos pedidos: o vinculado a um atendimento (HU-015 AC4) traz o intervalo dele; o avulso, nulos.
    private IQueryable<ItemPlano> PedidosDoRecorte(ProntuarioRecorte recorte)
    {
        var patientId = recorte.PatientId;
        var consultaId = recorte.AppointmentId;

        return context.Set<ExamRequest>()
            .AsNoTracking()
            .Where(e => e.PatientId == patientId && (consultaId == null || e.AppointmentId == consultaId))
            .GroupJoin(context.Set<Appointment>(), e => e.AppointmentId, a => (Guid?)a.Id, (e, consultas) => new { e, consultas })
            .SelectMany(x => x.consultas.DefaultIfEmpty(), (x, a) => new { Pedido = x.e, Appointment = a })
            .Join(context.Set<User>(), x => x.Pedido.ProfessionalId, u => u.Id, (x, u) => new ItemPlano
            {
                Kind = ProntuarioItemTipo.PedidoExames,
                Id = x.Pedido.Id,
                ProfessionalId = x.Pedido.ProfessionalId,
                AuthorName = u.FullName,
                AppointmentId = x.Pedido.AppointmentId,
                AppointmentStartsAt = x.Appointment == null ? null : x.Appointment.StartsAt,
                AppointmentEndsAt = x.Appointment == null ? null : x.Appointment.EndsAt,
                Content = null,
                Exams = x.Pedido.ExamsText,
                Instructions = x.Pedido.InstructionsText,
                CreatedAt = x.Pedido.CreatedAt,
                UpdatedAt = x.Pedido.UpdatedAt,
            });
    }

    public Task<string?> GetPatientNameAsync(Guid patientId, CancellationToken cancellationToken) =>
        context.Set<User>()
            .AsNoTracking()
            .Where(u => u.Id == patientId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync(cancellationToken);

    // Realizadas deste profissional com este paciente sem registro: anti-junção na origem,
    // da mais recente à mais antiga (a tela de prontuário lista o que falta escrever).
    public Task<PagedList<ConsultaRealizadaSemRegistroLinha>> ListCompletedWithoutNotePageAsync(
        Guid professionalId, Guid patientId, int pagina, int tamanhoPagina, CancellationToken cancellationToken) =>
        context.Set<Appointment>()
            .AsNoTracking()
            .Where(a => a.ProfessionalId == professionalId
                && a.PatientId == patientId
                && a.Status == AppointmentStatus.Completed)
            .GroupJoin(
                context.Set<ClinicalNote>().AsNoTracking(),
                a => a.Id,
                n => n.AppointmentId,
                (a, notas) => new { Appointment = a, Notas = notas })
            .Where(x => !x.Notas.Any())
            .OrderByDescending(x => x.Appointment.StartsAt)
            .ThenByDescending(x => x.Appointment.Id)
            .Select(x => new ConsultaRealizadaSemRegistroLinha(
                x.Appointment.Id, x.Appointment.StartsAt, x.Appointment.EndsAt))
            .ToPagedListAsync(pagina, tamanhoPagina, cancellationToken);

    // Pacientes do profissional (HU-013 AC4): parte do vínculo (care_links) — nunca da base
    // inteira —, com o nome de users, a consulta mais recente do par e o total de itens do
    // prontuário (registros + pedidos de exames, HU-014) em subconsultas correlacionadas, numa ida ao banco e paginada na origem.
    // O filtro compara sem acento nem caixa; curingas do LIKE vindos do usuário são escapados.
    public Task<PagedList<PacienteVinculadoResumo>> ListLinkedPatientsPageAsync(
        Guid professionalId, string? nome, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        var vinculados = context.Set<CareLink>()
            .AsNoTracking()
            .Where(link => link.ProfessionalId == professionalId)
            .Join(context.Set<User>(), link => link.PatientId, u => u.Id, (link, u) => u);

        if (nome is not null)
        {
            var padrao = $"%{EscaparCuringas(nome)}%";
            vinculados = vinculados.Where(u => EF.Functions.ILike(
                EF.Functions.Unaccent(u.FullName), EF.Functions.Unaccent(padrao), "\\"));
        }

        return vinculados
            .Select(u => new
            {
                u.Id,
                u.FullName,
                MaisRecente = context.Set<Appointment>()
                    .Where(a => a.ProfessionalId == professionalId && a.PatientId == u.Id)
                    .Max(a => (DateTimeOffset?)a.StartsAt),
                Registros = context.Set<ClinicalNote>().Count(n => n.PatientId == u.Id)
                    + context.Set<ExamRequest>().Count(e => e.PatientId == u.Id),
            })
            .OrderByDescending(x => x.MaisRecente)
            .ThenBy(x => x.Id)
            .Select(x => new PacienteVinculadoResumo(x.Id, x.FullName, x.MaisRecente, x.Registros))
            .ToPagedListAsync(pagina, tamanhoPagina, cancellationToken);
    }

    private static string EscaparCuringas(string texto) =>
        texto.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    // Forma plana comum às duas pernas do UNION ALL do prontuário (tipo nomeado com
    // inicializador de membros: o EF traduz a ordenação sobre ele, ao contrário do record).
    private sealed class ItemPlano
    {
        public ProntuarioItemTipo Kind { get; init; }

        public Guid Id { get; init; }

        public Guid ProfessionalId { get; init; }

        public string AuthorName { get; init; } = string.Empty;

        public Guid? AppointmentId { get; init; }

        public DateTimeOffset? AppointmentStartsAt { get; init; }

        public DateTimeOffset? AppointmentEndsAt { get; init; }

        public string? Content { get; init; }

        public string? Exams { get; init; }

        public string? Instructions { get; init; }

        public DateTimeOffset CreatedAt { get; init; }

        public DateTimeOffset UpdatedAt { get; init; }
    }
}
