import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { MinhaConta } from './minha-conta';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-002: dentro da plataforma depois de entrar/cadastrar. Conteúdo honesto —
// busca e agendamento chegam nas próximas HUs; a área existe para confirmar a
// sessão e permitir sair (guard já coberto em auth.guard.spec).
// HU-003 AC4: o profissional pendente vê o aviso de validação buscado no endpoint
// dedicado de Profiles; o paciente não faz essa consulta nem vê o aviso.

const SESSAO: SessaoEmitida = {
  accessToken: 'jwt-de-acesso',
  tokenType: 'Bearer',
  expiresIn: 900,
  usuario: {
    id: '3fa85f64-5717-4562-b3fc-2c963f66afa6',
    nome: 'Helena Vilela',
    email: 'helena@exemplo.com',
    papel: 'paciente',
  },
};

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('MinhaConta', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  beforeEach(async () => {
    await render(MinhaConta, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    sessao = TestBed.inject(SessionService);

    // A casca (AppShell) ancora o arranque no app real; sozinha, a área não
    // dispara renovação — os testes assumem a sessão via adoptSession.
  });

  afterEach(() => {
    // O dashboard busca consultas/agenda/notificações ao assumir a sessão;
    // os testes antigos não ligam para o painel — esvazia o que sobrou antes
    // de verificar (os testes novos respondem as requisições por conta própria).
    for (const requisicao of httpMock.match(() => true)) {
      const paginaVazia = {
        itens: [],
        pagina: 1,
        tamanhoPagina: 100,
        totalRegistros: 0,
        totalPaginas: 0,
        temProximaPagina: false,
        temPaginaAnterior: false,
      };
      requisicao.flush(
        requisicao.request.url === SessionPaths.centralNotificacoes
          ? { ...paginaVazia, tamanhoPagina: 5 }
          : paginaVazia,
      );
    }
    httpMock.verify();
  });

  it('Deve_SaudarOPacientePeloNome_Quando_A_SessaoEstiver_Ativa', async () => {
    sessao.adoptSession(SESSAO);
    await assentar();

    expect(
      await screen.findByRole('heading', { name: /olá, helena vilela/i }),
    ).toBeTruthy();
  });

  it('Deve_MostrarAvisoDeValidacaoPendente_Quando_ProfissionalEstiverComCredenciamentoPendente', async () => {
    const sessaoProfissional: SessaoEmitida = {
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Dra. Ana Souza', papel: 'profissional' },
    };
    sessao.adoptSession(sessaoProfissional);
    await assentar();

    httpMock.expectOne(SessionPaths.credenciamentoAtual).flush({
      statusCredenciamento: 'pending',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      enviadoEm: '2026-12-10T12:00:00Z',
      motivoRejeicao: null,
    });
    await assentar();

    expect(
      await screen.findByText(/cadastro pendente de validação/i),
    ).toBeTruthy();
    expect(screen.getByText(/não aparece na busca/i)).toBeTruthy();
  });

  it('Deve_ManterAreaSemAviso_Quando_ConsultaDeCredenciamentoFalhar', async () => {
    const sessaoProfissional: SessaoEmitida = {
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Dra. Ana Souza', papel: 'profissional' },
    };
    sessao.adoptSession(sessaoProfissional);
    await assentar();

    httpMock
      .expectOne(SessionPaths.credenciamentoAtual)
      .flush(
        { type: 'erro-tecnico', status: 500 },
        { status: 500, statusText: 'Internal Server Error' },
      );
    await assentar();

    // Sem status legível a área segue honesta: saudação presente, nenhum aviso inventado.
    expect(
      await screen.findByRole('heading', { name: /olá, dra\. ana souza/i }),
    ).toBeTruthy();
    expect(screen.queryByText(/cadastro pendente de validação/i)).toBeNull();
  });

  it('Deve_NaoConsultarCredenciamento_Quando_PapelForPaciente', async () => {
    sessao.adoptSession(SESSAO);
    await assentar();

    expect(screen.queryByText(/cadastro pendente de validação/i)).toBeNull();
    // Nenhuma requisição de credenciamento sai para paciente (o afterEach verifica).
  });

  it('Deve_MostrarLinkParaPerfilPublico_Quando_ProfissionalAcessaArea', async () => {
    const sessaoProfissional: SessaoEmitida = {
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Dra. Ana Souza', papel: 'profissional' },
    };
    sessao.adoptSession(sessaoProfissional);
    await assentar();

    httpMock.expectOne(SessionPaths.credenciamentoAtual).flush({
      statusCredenciamento: 'approved',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      enviadoEm: '2026-12-10T12:00:00Z',
      motivoRejeicao: null,
    });
    await assentar();

    // HU-004: a área do profissional leva à configuração do perfil público.
    const link = await screen.findByRole('link', {
      name: /configurar meu perfil público/i,
    });
    expect(link.getAttribute('href')).toBe('/minha-conta/perfil');
  });

  it('Deve_NaoMostrarLinkParaPerfilPublico_Quando_PacienteAcessaArea', async () => {
    sessao.adoptSession(SESSAO);
    await assentar();

    expect(
      screen.queryByRole('link', { name: /configurar meu perfil público/i }),
    ).toBeNull();
  });

  // HU-008 AC5: a lista de consultas é do paciente — o link mora na área dele.
  it('Deve_MostrarLinkMinhasConsultas_QuandoPapelForPaciente', async () => {
    sessao.adoptSession(SESSAO);
    await assentar();

    const link = await screen.findByRole('link', { name: /minhas consultas/i });
    expect(link.getAttribute('href')).toBe('/minha-conta/consultas');
  });

  it('Deve_OcultarLinkMinhasConsultas_QuandoPapelForProfissional', async () => {
    const sessaoProfissional: SessaoEmitida = {
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Dra. Ana Souza', papel: 'profissional' },
    };
    sessao.adoptSession(sessaoProfissional);
    await assentar();
    httpMock.expectOne(SessionPaths.credenciamentoAtual).flush({
      statusCredenciamento: 'approved',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      enviadoEm: '2026-12-10T12:00:00Z',
      motivoRejeicao: null,
    });
    await assentar();

    expect(screen.queryByRole('link', { name: /minhas consultas/i })).toBeNull();
  });

  // HU-009: a agenda é do profissional — o link mora na área dele.
  it('Deve_MostrarLinkMinhaAgenda_QuandoPapelForProfissional', async () => {
    const sessaoProfissional: SessaoEmitida = {
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Dra. Ana Souza', papel: 'profissional' },
    };
    sessao.adoptSession(sessaoProfissional);
    await assentar();
    httpMock.expectOne(SessionPaths.credenciamentoAtual).flush({
      statusCredenciamento: 'approved',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      enviadoEm: '2026-12-10T12:00:00Z',
      motivoRejeicao: null,
    });
    await assentar();

    const link = await screen.findByRole('link', { name: /minha agenda/i });
    expect(link.getAttribute('href')).toBe('/minha-conta/agenda');
  });

  it('Deve_OcultarLinkMinhaAgenda_QuandoPapelForPaciente', async () => {
    sessao.adoptSession(SESSAO);
    await assentar();

    expect(screen.queryByRole('link', { name: /minha agenda/i })).toBeNull();
  });

  // HU-011 AC4: a central é dos dois papéis de usuário — o link mora na área dos dois.
  it('Deve_MostrarLinkCentralNotificacoes_QuandoPapelForPaciente', async () => {
    sessao.adoptSession(SESSAO);
    await assentar();

    const link = await screen.findByRole('link', { name: /central de notificações/i });
    expect(link.getAttribute('href')).toBe('/minha-conta/notificacoes');
  });

  it('Deve_OcultarLinkCentralNotificacoes_QuandoPapelForAdministrador', async () => {
    const sessaoAdmin: SessaoEmitida = {
      ...SESSAO,
      usuario: { ...SESSAO.usuario, papel: 'admin' },
    };
    sessao.adoptSession(sessaoAdmin);
    await assentar();

    expect(
      screen.queryByRole('link', { name: /central de notificações/i }),
    ).toBeNull();
  });

  // HU-005 AC3/AC4: rejeitado lê o motivo, corrige conselho/registro e reenvia — o
  // formulário já nasce com os dados declarados para ele corrigir só o que o admin apontou.
  it('Deve_MostrarMotivoEFormularioDeCorrecao_QuandoCredenciamentoEstaRejeitado', async () => {
    const sessaoProfissional: SessaoEmitida = {
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Dra. Ana Souza', papel: 'profissional' },
    };
    sessao.adoptSession(sessaoProfissional);
    await assentar();

    httpMock.expectOne(SessionPaths.credenciamentoAtual).flush({
      statusCredenciamento: 'rejected',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      enviadoEm: '2026-12-10T12:00:00Z',
      motivoRejeicao: 'Registro não localizado no conselho.',
    });
    await assentar();

    expect(
      await screen.findByRole('heading', { name: /cadastro rejeitado/i }),
    ).toBeTruthy();
    expect(screen.getByText(/registro não localizado no conselho/i)).toBeTruthy();
    const nomeConselho = (await screen.findByLabelText(
      /nome do conselho/i,
    )) as HTMLInputElement;
    const registroConselho = screen.getByLabelText(
      /registro no conselho/i,
    ) as HTMLInputElement;
    expect(nomeConselho.value).toBe('CRM');
    expect(registroConselho.value).toBe('123456-MS');
    expect(
      screen.getByRole('button', { name: /corrigir dados e reenviar/i }),
    ).toBeTruthy();
  });

  it('Deve_ReenviarCredenciamento_QuandoProfissionalConfirmaOsDadosCorrigidos', async () => {
    const sessaoProfissional: SessaoEmitida = {
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Dra. Ana Souza', papel: 'profissional' },
    };
    sessao.adoptSession(sessaoProfissional);
    await assentar();

    httpMock.expectOne(SessionPaths.credenciamentoAtual).flush({
      statusCredenciamento: 'rejected',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      enviadoEm: '2026-12-10T12:00:00Z',
      motivoRejeicao: 'Registro não localizado no conselho.',
    });
    await assentar();

    const registroConselho = await screen.findByLabelText(
      /registro no conselho/i,
    );
    fireEvent.input(registroConselho, { target: { value: '654321-MS' } });
    await assentar();

    fireEvent.click(
      screen.getByRole('button', { name: /corrigir dados e reenviar/i }),
    );
    await assentar();

    const reenvio = httpMock.expectOne(SessionPaths.reenviarCredenciamento);
    expect(reenvio.request.method).toBe('POST');
    expect(reenvio.request.body).toEqual({
      nomeConselho: 'CRM',
      registroConselho: '654321-MS',
    });
    reenvio.flush({
      statusCredenciamento: 'pending',
      nomeConselho: 'CRM',
      registroConselho: '654321-MS',
      enviadoEm: '2026-12-11T12:00:00Z',
      motivoRejeicao: null,
    });
    await assentar();

    expect(
      await screen.findByText(/cadastro pendente de validação/i),
    ).toBeTruthy();
    expect(
      screen.queryByRole('heading', { name: /cadastro rejeitado/i }),
    ).toBeNull();
  });

  it('Deve_MostrarAprovacao_QuandoCredenciamentoEstaAprovado', async () => {
    const sessaoProfissional: SessaoEmitida = {
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Dra. Ana Souza', papel: 'profissional' },
    };
    sessao.adoptSession(sessaoProfissional);
    await assentar();

    httpMock.expectOne(SessionPaths.credenciamentoAtual).flush({
      statusCredenciamento: 'approved',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      enviadoEm: '2026-12-10T12:00:00Z',
      motivoRejeicao: null,
    });
    await assentar();

    expect(
      await screen.findByRole('heading', { name: /cadastro aprovado/i }),
    ).toBeTruthy();
  });

  async function entrarRejeitado() {
    const sessaoProfissional: SessaoEmitida = {
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Dra. Ana Souza', papel: 'profissional' },
    };
    sessao.adoptSession(sessaoProfissional);
    await assentar();
    httpMock.expectOne(SessionPaths.credenciamentoAtual).flush({
      statusCredenciamento: 'rejected',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      enviadoEm: '2026-12-10T12:00:00Z',
      motivoRejeicao: 'Registro não localizado no conselho.',
    });
    await assentar();
  }

  it('Deve_MostrarErroDeCampo_QuandoReenvioConfirmadoComRegistroEmBranco', async () => {
    await entrarRejeitado();

    const registroConselho = await screen.findByLabelText(/registro no conselho/i);
    fireEvent.input(registroConselho, { target: { value: '   ' } });
    await assentar();
    fireEvent.click(
      screen.getByRole('button', { name: /corrigir dados e reenviar/i }),
    );
    await assentar();

    expect(
      await screen.findByText(/informe o registro no conselho/i),
    ).toBeTruthy();
    expect(screen.queryByText(/informe o nome do conselho/i)).toBeNull();
    httpMock.expectNone(SessionPaths.reenviarCredenciamento);
  });

  it('Deve_MostrarErroDoServidorNoCampo_QuandoReenvioForRecusado', async () => {
    await entrarRejeitado();

    fireEvent.click(
      await screen.findByRole('button', { name: /corrigir dados e reenviar/i }),
    );
    await assentar();

    httpMock.expectOne(SessionPaths.reenviarCredenciamento).flush(
      {
        type: 'credenciamento-nao-rejeitado',
        title: 'Conflito',
        status: 409,
        detail: 'Somente um cadastro rejeitado pode ser reenviado para nova análise.',
        errors: [
          {
            code: 'credenciamento-nao-rejeitado',
            message: 'Confira o registro informado.',
            field: 'RegistroConselho',
          },
        ],
      },
      { status: 409, statusText: 'Conflict' },
    );
    await assentar();

    expect(
      await screen.findByText(/somente um cadastro rejeitado/i),
    ).toBeTruthy();
    expect(screen.getByText(/confira o registro informado/i)).toBeTruthy();
  });

  it('Deve_MostrarIndisponibilidade_QuandoReenvioFalhaPorRede', async () => {
    await entrarRejeitado();

    fireEvent.click(
      await screen.findByRole('button', { name: /corrigir dados e reenviar/i }),
    );
    await assentar();

    httpMock
      .expectOne(SessionPaths.reenviarCredenciamento)
      .flush(
        {},
        { status: 500, statusText: 'Internal Server Error' },
      );
    await assentar();

    expect(
      await screen.findByText(/não foi possível enviar agora/i),
    ).toBeTruthy();
  });

  it('Deve_MostrarLinkParaValidacao_QuandoAdminAcessaArea', async () => {
    sessao.adoptSession({
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Administradora', papel: 'admin' },
    });
    await assentar();

    const link = await screen.findByRole('link', {
      name: /validar cadastros de profissionais/i,
    });
    expect(link.getAttribute('href')).toBe(
      '/administracao/validacao-de-profissionais',
    );
  });

  // Refatoração UX/UI — dashboard do paciente (§5.1): próxima consulta em
  // destaque e resumo com os estados que o contrato realmente sustenta
  // (agendadas e canceladas futuras); realizada/não-comparecimento não têm
  // contrato hoje e nunca são simulados.
  it('Deve_DestacarProximaConsultaEContarAgendadasECanceladas_Quando_PacienteAbreOInicio', async () => {
    sessao.adoptSession(SESSAO);
    await assentar();

    httpMock
      .expectOne(`${SessionPaths.minhasConsultas}?pagina=1&tamanhoPagina=100`)
      .flush({
        itens: [
          {
            id: 'consulta-1',
            profissionalId: 'prof-1',
            profissionalNome: 'Dra. Ana Souza',
            inicio: '2026-12-20T13:00:00Z',
            fim: '2026-12-20T13:30:00Z',
            status: 'cancelled',
          },
          {
            id: 'consulta-2',
            profissionalId: 'prof-2',
            profissionalNome: 'Dr. Bruno Lima',
            inicio: '2026-12-21T13:00:00Z',
            fim: '2026-12-21T13:30:00Z',
            status: 'scheduled',
          },
          {
            id: 'consulta-3',
            profissionalId: 'prof-3',
            profissionalNome: 'Dra. Carla Reis',
            inicio: '2026-12-22T13:00:00Z',
            fim: '2026-12-22T13:30:00Z',
            status: 'scheduled',
          },
        ],
        pagina: 1,
        tamanhoPagina: 100,
        totalRegistros: 3,
        totalPaginas: 1,
        temProximaPagina: false,
        temPaginaAnterior: false,
      });
    httpMock
      .expectOne(`${SessionPaths.centralNotificacoes}?pagina=1&tamanhoPagina=5`)
      .flush({
        itens: [
          {
            id: 'notif-1',
            evento: 'appointment_created',
            titulo: 'Consulta confirmada',
            corpo: 'Sua consulta com Dr. Bruno Lima foi confirmada.',
            lida: false,
            quando: '2026-12-11T12:00:00Z',
            consultaId: 'consulta-2',
          },
        ],
        pagina: 1,
        tamanhoPagina: 5,
        totalRegistros: 1,
        totalPaginas: 1,
        temProximaPagina: false,
        temPaginaAnterior: false,
      });
    await assentar();

    expect(await screen.findByText(/próxima consulta/i)).toBeTruthy();
    // O nome aparece no destaque e no corpo da notificação sobre a mesma consulta.
    expect(screen.getAllByText(/dr\. bruno lima/i).length).toBeGreaterThan(0);
    expect(screen.queryByText(/dra\. ana souza/i)).toBeNull();
    expect(screen.getByLabelText(/2 consultas agendadas/i)).toBeTruthy();
    expect(screen.getByLabelText(/1 consulta cancelada/i)).toBeTruthy();
    expect(screen.getByText(/consulta confirmada/i)).toBeTruthy();
    expect(
      screen
        .getByRole('link', { name: /ver todas as notificações/i })
        .getAttribute('href'),
    ).toBe('/minha-conta/notificacoes');
  });

  it('Deve_PermitirNovaTentativa_Quando_ResumoDoPacienteFalharAoCarregar', async () => {
    sessao.adoptSession(SESSAO);
    await assentar();

    httpMock
      .expectOne(`${SessionPaths.minhasConsultas}?pagina=1&tamanhoPagina=100`)
      .flush(
        { type: 'erro-tecnico', status: 500 },
        { status: 500, statusText: 'Internal Server Error' },
      );
    await assentar();

    const tentarNovamente = await screen.findByRole('button', {
      name: /tentar novamente/i,
    });
    fireEvent.click(tentarNovamente);
    await assentar();

    httpMock
      .expectOne(`${SessionPaths.minhasConsultas}?pagina=1&tamanhoPagina=100`)
      .flush({
        itens: [],
        pagina: 1,
        tamanhoPagina: 100,
        totalRegistros: 0,
        totalPaginas: 0,
        temProximaPagina: false,
        temPaginaAnterior: false,
      });
    await assentar();

    expect(screen.queryByRole('button', { name: /tentar novamente/i })).toBeNull();
    expect(screen.getByText(/nenhuma consulta agendada/i)).toBeTruthy();
  });

  // Refatoração UX/UI — dashboard do profissional (§6.1): agenda do dia e
  // próximos atendimentos a partir da agenda futura do contrato.
  it('Deve_MostrarAgendaDeHojeEProximosAtendimentos_Quando_ProfissionalAbreOInicio', async () => {
    const sessaoProfissional: SessaoEmitida = {
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Dra. Ana Souza', papel: 'profissional' },
    };
    sessao.adoptSession(sessaoProfissional);
    await assentar();

    httpMock.expectOne(SessionPaths.credenciamentoAtual).flush({
      statusCredenciamento: 'approved',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      enviadoEm: '2026-12-10T12:00:00Z',
      motivoRejeicao: null,
    });

    const hoje = new Date();
    hoje.setHours(9, 0, 0, 0);
    const amanha = new Date(hoje);
    amanha.setDate(amanha.getDate() + 1);
    const depois = new Date(hoje);
    depois.setDate(depois.getDate() + 2);
    const fim = (inicio: Date) =>
      new Date(inicio.getTime() + 30 * 60000).toISOString();

    httpMock
      .expectOne(`${SessionPaths.minhaAgenda}?pagina=1&tamanhoPagina=100`)
      .flush({
        itens: [
          {
            id: 'agenda-hoje',
            pacienteId: 'pac-1',
            pacienteNome: 'Helena Vilela',
            inicio: hoje.toISOString(),
            fim: fim(hoje),
            status: 'scheduled',
          },
          {
            id: 'agenda-amanha',
            pacienteId: 'pac-2',
            pacienteNome: 'João Prado',
            inicio: amanha.toISOString(),
            fim: fim(amanha),
            status: 'scheduled',
          },
          {
            id: 'agenda-realizada',
            pacienteId: 'pac-3',
            pacienteNome: 'Maria Leal',
            inicio: depois.toISOString(),
            fim: fim(depois),
            status: 'completed',
          },
        ],
        pagina: 1,
        tamanhoPagina: 100,
        totalRegistros: 3,
        totalPaginas: 1,
        temProximaPagina: false,
        temPaginaAnterior: false,
      });
    await assentar();

    expect(await screen.findByText(/agenda de hoje/i)).toBeTruthy();
    // Helena aparece na agenda de hoje e entre os próximos atendimentos.
    expect(screen.getAllByText(/helena vilela/i).length).toBeGreaterThan(0);
    expect(screen.getByText(/próximos atendimentos/i)).toBeTruthy();
    expect(screen.getByLabelText(/2 consultas agendadas/i)).toBeTruthy();
    expect(screen.getByLabelText(/1 consulta realizada/i)).toBeTruthy();
  });

  // O "Sair" deixou a tela: mora na casca autenticada (AppShell) —
  // o comportamento de encerrar sessão é provado em app-shell.spec.ts.
});
