import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { MinhaAgenda } from './minha-agenda';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-009 — a agenda do profissional: futuras por data, com paciente, horário e status;
// cancelar pede confirmação inline e libera o horário, marcar realizada pede confirmação
// nomeada; erro tipado do servidor volta como alerta e a agenda recarrega. Conta que não é
// de profissional vê o aviso da área sem nenhuma chamada da agenda.

const PROFISSIONAL_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa9';
const PACIENTE_1 = '3fa85f64-5717-4562-b3fc-2c963f66afb1';
const PACIENTE_2 = '3fa85f64-5717-4562-b3fc-2c963f66afb2';

const SESSAO_PROFISSIONAL: SessaoEmitida = {
  accessToken: 'jwt-de-acesso',
  tokenType: 'Bearer',
  expiresIn: 900,
  usuario: {
    id: PROFISSIONAL_ID,
    nome: 'Dra. Ana Souza',
    email: 'dra@exemplo.com',
    papel: 'profissional',
  },
};

const SESSAO_PACIENTE: SessaoEmitida = {
  ...SESSAO_PROFISSIONAL,
  usuario: { ...SESSAO_PROFISSIONAL.usuario, papel: 'paciente' },
};

const CONSULTA_1 = {
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc1',
  pacienteId: PACIENTE_1,
  pacienteNome: 'Paciente Um',
  inicio: '2026-12-14T11:00:00Z',
  fim: '2026-12-14T11:30:00Z',
  status: 'scheduled',
};

const CONSULTA_2 = {
  ...CONSULTA_1,
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc2',
  pacienteId: PACIENTE_2,
  pacienteNome: 'Paciente Dois',
  inicio: '2026-12-14T12:00:00Z',
  fim: '2026-12-14T12:30:00Z',
};

const CONSULTA_3 = {
  ...CONSULTA_1,
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc3',
  pacienteNome: 'Paciente Três',
  inicio: '2026-12-15T14:00:00Z',
  fim: '2026-12-15T14:30:00Z',
  status: 'cancelled',
};

const CONSULTA_4 = {
  ...CONSULTA_3,
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc4',
  pacienteNome: 'Paciente Quatro',
  inicio: '2026-12-15T15:00:00Z',
  fim: '2026-12-15T15:30:00Z',
  status: 'completed',
};

function pagina(
  itens: typeof CONSULTA_1[],
  overrides: Partial<{ totalRegistros: number; totalPaginas: number; temProximaPagina: boolean }> = {},
) {
  return {
    itens,
    pagina: 1,
    tamanhoPagina: 10,
    totalRegistros: overrides.totalRegistros ?? itens.length,
    totalPaginas: overrides.totalPaginas ?? 1,
    temProximaPagina: overrides.temProximaPagina ?? false,
    temPaginaAnterior: false,
  };
}

/** Cabeçalho do dia esperado na tela (Intl pt-BR, fuso local de quem lê). */
function rotuloDiaEsperado(inicio: string): string {
  const dia = new Intl.DateTimeFormat('pt-BR', {
    weekday: 'long',
    day: 'numeric',
    month: 'long',
  }).format(new Date(inicio));
  return dia.charAt(0).toUpperCase() + dia.slice(1);
}

/** Faixa de relógio esperada na linha (Intl pt-BR, fuso local de quem lê). */
function faixaEsperada(inicio: string, fim: string): string {
  const horaInicio = new Intl.DateTimeFormat('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(new Date(inicio));
  const horaFim = new Intl.DateTimeFormat('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(new Date(fim));
  return `${horaInicio}–${horaFim}`;
}

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('MinhaAgenda', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  const urlPagina1 = `${SessionPaths.minhaAgenda}?pagina=1&tamanhoPagina=10`;
  const urlPagina2 = `${SessionPaths.minhaAgenda}?pagina=2&tamanhoPagina=10`;

  beforeEach(async () => {
    await render(MinhaAgenda, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    sessao = TestBed.inject(SessionService);
    httpMock
      .expectOne(SessionPaths.renew)
      .flush(
        { type: 'sessao-invalida', status: 401 },
        { status: 401, statusText: 'Unauthorized' },
      );
    await assentar();
  });

  afterEach(() => httpMock.verify());

  async function entrarComoProfissional(): Promise<void> {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();
  }

  it('Deve_ListarAgendaPorDataComPacienteHorarioEStatus_QuandoProfissionalCarregar', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1, CONSULTA_2, CONSULTA_3, CONSULTA_4]));
    await assentar();

    expect(await screen.findByRole('heading', { name: rotuloDiaEsperado(CONSULTA_1.inicio) })).toBeTruthy();
    expect(screen.getByRole('heading', { name: rotuloDiaEsperado(CONSULTA_3.inicio) })).toBeTruthy();
    expect(screen.getByText('Paciente Um')).toBeTruthy();
    expect(screen.getByText('Paciente Dois')).toBeTruthy();
    expect(screen.getByText(faixaEsperada(CONSULTA_1.inicio, CONSULTA_1.fim))).toBeTruthy();
    expect(screen.getAllByText('Agendada')).toHaveLength(2);
    expect(screen.getByText('Cancelada')).toBeTruthy();
    expect(screen.getByText('Realizada')).toBeTruthy();
    // Ações só na agendada: cancelar e marcar realizada, uma por consulta de pé.
    expect(screen.getAllByRole('button', { name: /cancelar consulta de/i })).toHaveLength(2);
    expect(screen.getAllByRole('button', { name: /marcar como realizada a consulta de/i })).toHaveLength(2);
    expect(screen.queryByRole('button', { name: /cancelar consulta de Paciente Três/i })).toBeNull();
    expect(screen.queryByRole('button', { name: /marcar como realizada a consulta de Paciente Quatro/i })).toBeNull();
  });

  it('Deve_CancelarConsulta_QuandoProfissionalConfirmarCancelamento', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1]));
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /cancelar consulta de Paciente Um/i }));
    await assentar();
    expect(await screen.findByText(/cancelar esta consulta\?/i)).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /sim, cancelar consulta/i }));
    await assentar();
    const confirmando = screen.getByRole('button', { name: /sim, cancelar consulta/i }) as HTMLButtonElement;
    expect(confirmando.disabled).toBe(true);

    httpMock.expectOne(SessionPaths.cancelarConsulta(CONSULTA_1.id)).flush({
      id: CONSULTA_1.id,
      pacienteId: PACIENTE_1,
      inicio: CONSULTA_1.inicio,
      fim: CONSULTA_1.fim,
      status: 'cancelled',
    });
    await assentar();

    expect(await screen.findByText(/consulta cancelada\. o horário voltou a ficar livre/i)).toBeTruthy();
    expect(screen.getByText('Cancelada')).toBeTruthy();
    expect(screen.queryByRole('button', { name: /cancelar consulta de Paciente Um/i })).toBeNull();
  });

  it('Deve_DesistirDoCancelamento_QuandoProfissionalVoltar', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1]));
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /cancelar consulta de Paciente Um/i }));
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /voltar/i }));
    await assentar();

    expect(screen.getByRole('button', { name: /cancelar consulta de Paciente Um/i })).toBeTruthy();
    expect(screen.getByText('Agendada')).toBeTruthy();
    httpMock.expectNone(SessionPaths.cancelarConsulta(CONSULTA_1.id));
  });

  it('Deve_ManterConfirmacaoAbertaComAviso_QuandoEncerramentoFalharPorRede', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1]));
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /cancelar consulta de Paciente Um/i }));
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /sim, cancelar consulta/i }));
    await assentar();
    httpMock.expectOne(SessionPaths.cancelarConsulta(CONSULTA_1.id)).error(new ProgressEvent('error'));
    await assentar();

    // Sem resposta tipada, a confirmação fica aberta (com o aviso junto) para tentar de novo
    // ou desistir — o estado no servidor não foi presumido pela tela.
    expect(await screen.findByText(/não foi possível concluir agora/i)).toBeTruthy();
    expect(screen.getByRole('button', { name: /sim, cancelar consulta/i })).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /voltar/i }));
    await assentar();
    expect(screen.getByText('Agendada')).toBeTruthy();
  });

  it('Deve_MarcarComoRealizada_QuandoProfissionalConfirmarRealizacao', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1]));
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /marcar como realizada a consulta de Paciente Um/i }));
    await assentar();
    expect(await screen.findByText(/marcar esta consulta como realizada\?/i)).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /sim, marcar como realizada/i }));
    await assentar();
    httpMock.expectOne(SessionPaths.marcarRealizada(CONSULTA_1.id)).flush({
      id: CONSULTA_1.id,
      pacienteId: PACIENTE_1,
      inicio: CONSULTA_1.inicio,
      fim: CONSULTA_1.fim,
      status: 'completed',
    });
    await assentar();

    expect(await screen.findByText(/consulta marcada como realizada/i)).toBeTruthy();
    expect(screen.getByText('Realizada')).toBeTruthy();
    expect(screen.queryByRole('button', { name: /marcar como realizada a consulta de Paciente Um/i })).toBeNull();
  });

  it('Deve_MostrarErroTipadoERecarregar_QuandoEncerramentoForRecusadoPeloServidor', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1]));
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /cancelar consulta de Paciente Um/i }));
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /sim, cancelar consulta/i }));
    await assentar();
    httpMock.expectOne(SessionPaths.cancelarConsulta(CONSULTA_1.id)).flush(
      {
        type: 'consulta-ja-encerrada',
        title: 'Conflito',
        status: 409,
        detail: 'Esta consulta já foi encerrada e não pode ser alterada.',
        errors: [],
      },
      { status: 409, statusText: 'Conflict' },
    );
    await assentar();

    expect(await screen.findByText(/já foi encerrada e não pode ser alterada/i)).toBeTruthy();
    // O estado no servidor manda: a agenda recarrega e mostra o desfecho real.
    httpMock.expectOne(urlPagina1).flush(pagina([{ ...CONSULTA_1, status: 'cancelled' }]));
    await assentar();
    expect(screen.getByText('Cancelada')).toBeTruthy();
  });

  it('Deve_MostrarVazio_QuandoNenhumaConsultaFuturaEstiverNaAgenda', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([], { totalRegistros: 0 }));
    await assentar();

    expect(await screen.findByText(/não tem consultas futuras na agenda/i)).toBeTruthy();
  });

  it('Deve_PermitirNovaTentativa_QuandoCargaFalhar', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).error(new ProgressEvent('error'));
    await assentar();

    expect(await screen.findByRole('alert')).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await assentar();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1]));
    await assentar();

    expect(await screen.findByText('Paciente Um')).toBeTruthy();
  });

  it('Deve_AnexarProximaPagina_QuandoMostrarMaisForClicado', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1], {
      totalRegistros: 2,
      totalPaginas: 2,
      temProximaPagina: true,
    }));
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /mostrar mais consultas/i }));
    await assentar();
    httpMock.expectOne(urlPagina2).flush({
      ...pagina([CONSULTA_3]),
      pagina: 2,
      temPaginaAnterior: true,
    });
    await assentar();

    expect(await screen.findByText('Paciente Três')).toBeTruthy();
    expect(screen.getByRole('heading', { name: rotuloDiaEsperado(CONSULTA_3.inicio) })).toBeTruthy();
  });

  it('Deve_OferecerRegistroNaRealizadaEProntuarioEmTodasAsLinhas_QuandoAgendaCarrega', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1, CONSULTA_4]));
    await assentar();

    // Registro do atendimento só na realizada (HU-012 AC1); prontuário em todas (AC5).
    const registro = await screen.findByRole('link', { name: /registro do atendimento de Paciente Quatro/i });
    expect(registro.getAttribute('href')).toBe(`/minha-conta/agenda/${CONSULTA_4.id}/registro`);
    expect(screen.queryByRole('link', { name: /registro do atendimento de Paciente Um/i })).toBeNull();

    const prontuarioUm = screen.getByRole('link', { name: /ver prontuário de Paciente Um/i });
    expect(prontuarioUm.getAttribute('href')).toBe(`/minha-conta/prontuario/${PACIENTE_1}`);
    const prontuarioQuatro = screen.getByRole('link', { name: /ver prontuário de Paciente Quatro/i });
    expect(prontuarioQuatro.getAttribute('href')).toBe(`/minha-conta/prontuario/${CONSULTA_4.pacienteId}`);
  });

  it('Deve_MostrarAvisoDaArea_QuandoContaNaoForDeProfissional', async () => {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();

    expect(await screen.findByText(/agenda do profissional fica na conta do profissional/i))
      .toBeTruthy();
    httpMock.expectNone(urlPagina1);
  });

  // Refatoração UX/UI §6.2: a agenda ganha as vistas diária e semanal sobre
  // a lista futura já carregada (o contrato não filtra por data no servidor).
  it('Deve_MostrarSomenteADiaria_QuandoProfissionalEscolheADoDiaSelecionado', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1, CONSULTA_2, CONSULTA_3, CONSULTA_4]));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /^dia$/i }),
    );
    await assentar();

    // 2026-12-14T11:00Z cai no dia 14 para os fusos brasileiros (UTC-3).
    const data = screen.getByLabelText(/data/i) as HTMLInputElement;
    fireEvent.input(data, { target: { value: '2026-12-14' } });
    await assentar();

    // O nome aparece na linha da lista e no bloco da régua do dia.
    expect((await screen.findAllByText('Paciente Um')).length).toBeGreaterThan(0);
    expect(screen.getAllByText('Paciente Dois').length).toBeGreaterThan(0);
    expect(screen.queryByText('Paciente Três')).toBeNull();
    expect(screen.queryByText('Paciente Quatro')).toBeNull();
  });

  it('Deve_ResumirOsAtendimentosNaReguaDoDia_QuandoProfissionalEscolheAVisaoDiaria', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1, CONSULTA_2, CONSULTA_3, CONSULTA_4]));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /^dia$/i }));
    await assentar();
    const data = screen.getByLabelText(/data/i) as HTMLInputElement;
    fireEvent.input(data, { target: { value: '2026-12-14' } });
    await assentar();

    expect(await screen.findByRole('group', { name: /2 atendimentos/i })).toBeTruthy();
  });

  it('Deve_MostrarSeteDiasDaSemana_QuandoProfissionalEscolheAVisaoSemanal', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1, CONSULTA_3]));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /^semana$/i }),
    );
    await assentar();

    const data = screen.getByLabelText(/data/i) as HTMLInputElement;
    fireEvent.input(data, { target: { value: '2026-12-14' } });
    await assentar();

    expect(await screen.findByText('Paciente Um')).toBeTruthy();
    expect(screen.getByText('Paciente Três')).toBeTruthy();
    // A semana de 14/12/2026 cobre até 20/12/2026 — sete colunas com data.
    expect(screen.getByText(/20 de dezembro/i)).toBeTruthy();
  });
});
