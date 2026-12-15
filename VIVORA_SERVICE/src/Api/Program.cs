using FluentValidation;
using Microsoft.AspNetCore.RateLimiting;
using Scalar.AspNetCore;
using Vivora.Api.Availability.Endpoints;
using Vivora.Api.Availability.Requests;
using Vivora.Api.Availability.Validators;
using Vivora.Api.Catalog.Endpoints;
using Vivora.Api.Clinical.Endpoints;
using Vivora.Api.Clinical.Requests;
using Vivora.Api.Clinical.Validators;
using Vivora.Api.Errors;
using Vivora.Api.Health.Endpoints;
using Vivora.Api.Identity.Endpoints;
using Vivora.Api.Identity.Requests;
using Vivora.Api.Identity.Validators;
using Vivora.Api.Notifications.Endpoints;
using Vivora.Api.Observability;
using Vivora.Api.Profiles.Endpoints;
using Vivora.Api.Profiles.Requests;
using Vivora.Api.Profiles.Validators;
using Vivora.Api.Scheduling.Endpoints;
using Vivora.Api.Scheduling.Requests;
using Vivora.Api.Scheduling.Validators;
using Vivora.Api.Security;
using Vivora.Application.Availability.Repositories;
using Vivora.Application.Availability.Services;
using Vivora.Application.Availability.UseCases;
using Vivora.Application.Catalog.UseCases;
using Vivora.Application.Clinical.UseCases;
using Vivora.Application.Identity.UseCases;
using Vivora.Application.Notifications.UseCases;
using Vivora.Application.Profiles.UseCases;
using Vivora.Application.Scheduling.UseCases;
using Vivora.Infrastructure;
using Vivora.Infrastructure.Notifications.Workers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddVivoraInfrastructure(builder.Configuration);

// ADR-0008 regra 4: os validadores FluentValidation ficam registrados no composition
// root — a borda consome IValidator<>, nunca a implementação diretamente.
builder.Services.AddSingleton<IValidator<CadastroPacienteRequest>, CadastroPacienteValidator>();
builder.Services.AddSingleton<IValidator<CadastroProfissionalRequest>, CadastroProfissionalValidator>();
builder.Services.AddSingleton<IValidator<SalvarMeuPerfilRequest>, SalvarMeuPerfilValidator>();
builder.Services.AddSingleton<IValidator<RejeitarCredenciamentoRequest>, RejeitarCredenciamentoValidator>();
builder.Services.AddSingleton<IValidator<ReenviarCredenciamentoRequest>, ReenviarCredenciamentoValidator>();
builder.Services.AddSingleton<IValidator<SalvarMinhaGradeRequest>, SalvarMinhaGradeValidator>();
builder.Services.AddSingleton<IValidator<CriarExcecaoRequest>, CriarExcecaoValidator>();
builder.Services.AddSingleton<IValidator<AgendarConsultaRequest>, AgendarConsultaValidator>();
builder.Services.AddSingleton<IValidator<RemarcarMinhaConsultaRequest>, RemarcarMinhaConsultaValidator>();
builder.Services.AddSingleton<IValidator<SalvarRegistroAtendimentoRequest>, SalvarRegistroAtendimentoValidator>();
builder.Services.AddSingleton<IValidator<SalvarPedidoExamesRequest>, SalvarPedidoExamesValidator>();
builder.Services.AddSingleton<IValidator<LoginRequest>, LoginValidator>();
builder.Services.AddSingleton<IValidator<RecuperacaoRequest>, RecuperacaoValidator>();
builder.Services.AddSingleton<IValidator<RedefinicaoRequest>, RedefinicaoValidator>();

// ADR-0002: casos de uso do módulo de identidade (R5 do ADR-0001 — endpoint fino consome
// o caso de uso). Scoped: os repositórios dependem do DbContext também scoped.
builder.Services.AddScoped<RegisterPatient>();
builder.Services.AddScoped<Authenticate>();
builder.Services.AddScoped<RefreshSession>();
builder.Services.AddScoped<EndSession>();
builder.Services.AddScoped<GetCurrentSession>();
builder.Services.AddScoped<RequestPasswordRecovery>();
builder.Services.AddScoped<ResetPassword>();
builder.Services.AddScoped<ListSpecialties>();
builder.Services.AddScoped<RegisterProfessional>();
builder.Services.AddScoped<ObterMeuCredenciamento>();
builder.Services.AddScoped<ObterMeuPerfil>();
builder.Services.AddScoped<ObterPerfilPublico>();
builder.Services.AddScoped<SalvarMeuPerfil>();
builder.Services.AddScoped<ListarCredenciamentosPendentes>();
builder.Services.AddScoped<AprovarCredenciamento>();
builder.Services.AddScoped<RejeitarCredenciamento>();
builder.Services.AddScoped<ReenviarMeuCredenciamento>();
builder.Services.AddScoped<BuscarProfissionais>();
builder.Services.AddScoped<ObterMinhaDisponibilidade>();
builder.Services.AddScoped<SalvarMinhaGrade>();
builder.Services.AddScoped<CriarExcecao>();
builder.Services.AddScoped<RemoverExcecao>();
builder.Services.AddScoped<ListarMinhasExcecoes>();
// HU-007: o horizonte visível dos horários livres é parâmetro de configuração (ADR-0006
// item 7) — 60 dias por padrão; abaixo de 1 a composição falha na hora.
var horizonteDisponibilidadeDias = builder.Configuration.GetValue("Disponibilidade:HorizonteDias", 60);
if (horizonteDisponibilidadeDias < 1)
    throw new InvalidOperationException("Disponibilidade:HorizonteDias must be at least 1.");
builder.Services.AddScoped<ListarHorariosLivres>(sp => new ListarHorariosLivres(
    sp.GetRequiredService<IProfessionalPublicationReader>(),
    sp.GetRequiredService<IProfessionalTimezoneReader>(),
    sp.GetRequiredService<IAvailabilitySettingsRepository>(),
    sp.GetRequiredService<IWeeklyScheduleRepository>(),
    sp.GetRequiredService<IAvailabilityExceptionRepository>(),
    sp.GetRequiredService<IProfessionalAppointmentsReader>(),
    sp.GetRequiredService<TimeProvider>(),
    horizonteDisponibilidadeDias));
builder.Services.AddScoped<AgendarConsulta>();
builder.Services.AddScoped<ListarMinhasConsultas>();
builder.Services.AddScoped<ListarMeuHistorico>();
builder.Services.AddScoped<ListarMinhaAgenda>();
builder.Services.AddScoped<CancelarConsulta>();
builder.Services.AddScoped<MarcarConsultaRealizada>();
builder.Services.AddScoped<CancelarMinhaConsulta>();
builder.Services.AddScoped<RemarcarMinhaConsulta>();
builder.Services.AddScoped<CriarRegistroAtendimento>();
builder.Services.AddScoped<CriarPedidoExames>();
builder.Services.AddScoped<ObterPedidoExames>();
builder.Services.AddScoped<EditarPedidoExames>();
builder.Services.AddScoped<ObterRegistroAtendimento>();
builder.Services.AddScoped<EditarRegistroAtendimento>();
builder.Services.AddScoped<ListarProntuario>();
builder.Services.AddScoped<ListarMeuProntuario>();
builder.Services.AddScoped<ListarConsultasRealizadasSemRegistro>();
builder.Services.AddScoped<ListarMeusPacientes>();

// ADR-0009: caso de uso do worker de e-mail (executa em lote limitado; em teste de canal é
// executado direto com relógio controlado). O polling em si é o serviço hospedado abaixo —
// ligado por configuração (desligado nos hosts de teste: SEG-T02 proíbe SMTP real em teste).
builder.Services.AddScoped<EntregarEmailsPendentes>();
builder.Services.AddScoped<ListarNotificacoes>();
builder.Services.AddScoped<MarcarNotificacaoLida>();
builder.Services.AddScoped<MarcarTodasComoLidas>();
if (builder.Configuration.GetValue("Email:Worker:Enabled", true))
    builder.Services.AddHostedService<EmailDeliveryWorker>();

// Política de autorização padrão para as rotas com RequireAuthorization (SEG-A04); as
// políticas por papel crescem sobre isto: HU-003 exige a claim role=profissional nas rotas
// do profissional — paciente autenticado recebe 403 em Profiles; HU-005 exige
// role=admin na fila e nas análises — paciente e profissional recebem 403 (ADR-0007 item 7a).
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(
        ProfessionalEndpoints.ProfissionalPolicyName,
        policy => policy.RequireClaim("role", Vivora.Application.Identity.Security.IdentityRoles.Profissional));
    options.AddPolicy(
        CredentialingValidationEndpoints.AdminPolicyName,
        policy => policy.RequireClaim("role", Vivora.Application.Identity.Security.IdentityRoles.Admin));
    // HU-008: só o papel paciente agenda e vê as próprias consultas — profissional e
    // administrador recebem 403; visitante, 401 (levado ao login/cadastro pela tela).
    options.AddPolicy(
        SchedulingEndpoints.PacientePolicyName,
        policy => policy.RequireClaim("role", Vivora.Application.Identity.Security.IdentityRoles.Paciente));
    // HU-011: a central é dos dois papéis de usuário — paciente e profissional entram,
    // administrador recebe 403 e visitante, 401.
    options.AddPolicy(
        NotificationsEndpoints.PacienteOuProfissionalPolicyName,
        policy => policy.RequireAssertion(context =>
            context.User.HasClaim("role", Vivora.Application.Identity.Security.IdentityRoles.Paciente)
            || context.User.HasClaim("role", Vivora.Application.Identity.Security.IdentityRoles.Profissional)));
});

// CORS da SPA (ADR-0007 D11 / SEG-E01): origem explícita da configuração — nunca "*" —
// e AllowCredentials exigidos pelo transporte de tokens em cookie (refresh HttpOnly).
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? throw new InvalidOperationException("Cors:AllowedOrigins is not configured.");
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigins).AllowCredentials()));

builder.Services.AddOpenApi();

// ADR-0008 regras 6/7 pelo mecanismo do framework: o ProblemDetails de
// Microsoft.AspNetCore.Mvc (serialização e application/problem+json) é escrito pelo
// serviço registrado aqui; o TechnicalFailureHandler (IExceptionHandler) trata a
// exceção no limite e devolve o 500 genérico; o UseStatusCodePages cobre os erros
// sem corpo que o próprio pipeline produz (401/403/404/405/429 de transporte).
// A customização (ProblemDetailsCustomization) só completa o envelope do contrato
// nos problemas automáticos — detail pt-BR genérico e errors vazio — sem tocar nos
// já montados pelo conversor único (ResultProblemConverter) nem vazar recurso
// negado (SEG-Z14).
builder.Services.AddProblemDetails(
    options => options.CustomizeProblemDetails = ProblemDetailsCustomization.Customize);
builder.Services.AddExceptionHandler<TechnicalFailureHandler>();

// SEG-A12: limitador de IP nativo do ASP.NET Core (20 tentativas/hora) — a política é
// aplicada só aos endpoints de autenticação via EnableRateLimiting, nunca à API inteira.
builder.Services.AddVivoraAuthRateLimiting(builder.Configuration);

var app = builder.Build();

app.UseVivoraCorrelation();
// ADR-0008 regra 7 no limite, pelo framework: exceção não tratada vai ao
// TechnicalFailureHandler (500 genérico, sem pilha nem dado sensível) e o
// UseStatusCodePages preenche de ProblemDetails as respostas de erro sem corpo
// produzidas daqui para dentro (autenticação, autorização, limitador, rotas).
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
// SEG-A12: rejeições 429 + Retry-After saem pelo pipeline antes de qualquer execução.
app.UseRateLimiter();
// SEG-A04: autenticação JwtBearer (validação configurada em AddVivoraIdentity) antes das
// rotas — /sessoes/atual exige access válido; renovação/logout dispensam access (D11/SEG-A09).
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapIdentityEndpoints();
app.MapCatalogEndpoints();
app.MapProfessionalEndpoints();
app.MapCredentialingValidationEndpoints();
app.MapAvailabilityEndpoints();
app.MapSchedulingEndpoints();
app.MapNotificationsEndpoints();
app.MapClinicalEndpoints();
app.MapPedidoExamesEndpoints();
app.MapOpenApi();

// Injeção de falha controlada (só por configuração explícita — nunca em dev/produção).
if (builder.Configuration.GetValue<bool>("FaultInjection:Enabled"))
{
    app.MapFaultInjectionEndpoints();
}

if (app.Environment.IsDevelopment())
{
    app.MapScalarApiReference();

    // ADR-0012 item 2: schema exclusivamente por migration do app, aplicada no start de dev
    // pela própria Infrastructure — o DbContext nunca chega à Api.
    await app.Services.ApplyPendingMigrationsAsync();
}

// HU-005 (ADR-0007 D7): primeiro administrador por seed a partir da configuração — sem os
// valores Admin:* (ambiente) nenhum admin é criado; com eles, a conta nasce idempotente.
await app.Services.SeedAdministratorAsync();

app.Run();

// Visível para WebApplicationFactory nos testes de integração (host in-process).
public partial class Program;
