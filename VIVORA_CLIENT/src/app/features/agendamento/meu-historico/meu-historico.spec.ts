import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen, within } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { MeuHistorico } from './meu-historico';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-015 AC1/AC4 — histórico de consultas do paciente: todas as situações, da mais recente à
// mais antiga, com data, horário e profissional; filtro por situação feito no servidor; o
// presente marcado entre as próximas e as anteriores; a consulta realizada abre o que foi
// registrado naquele atendimento. Conta que não é de paciente vê o aviso da área, sem chamada.

const PACIENTE_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa9';

const SESSAO_PACIENTE: SessaoEmitida = {
  accessToken: 'jwt-de-acesso',
  tokenType: 'Bearer',
  expiresIn: 900,
  usuario: { id: PACIENTE_ID, nome: 'Paciente Teste', email: 'p@exemplo.com', papel: 'paciente' },
};

const SESSAO_PROFISSIONAL: SessaoEmitida = {
  ...SESSAO_PACIENTE,
  usuario: { ...SESSAO_PACIENTE.usuario, papel: 'profissional' },
};

const FUTURA = {
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc1',
  profissionalId: '3fa85f64-5717-4562-b3fc-2c963f66afa6',
  profissionalNome: 'Dra. Ana Souza',
  inicio: '2099-03-10T12:00:00Z',
  fim: '2099-03-10T12:30:00Z',
  status: 'scheduled',
};

const REALIZADA = {
  ...FUTURA,
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc2',
  profissionalNome: 'Dr. Breno Lima',
  inicio: '2020-05-04T12:00:00Z',
  fim: '2020-05-04T12:30:00Z',
  status: 'completed',
};

const CANCELADA = {
  ...REALIZADA,
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc3',
  inicio: '2020-04-01T12:00:00Z',
  fim: '2020-04-01T12:30:00Z',
  status: 'cancelled',
};

function pagina(itens: (typeof FUTURA)[], temProximaPagina = false, numero = 1) {
  return {
    itens,
    pagina: numero,
    tamanhoPagina: 10,
    totalRegistros: temProximaPagina ? 11 : itens.length,
    totalPaginas: temProximaPagina ? 2 : 1,
    temProximaPagina,
    temPaginaAnterior: numero > 1,
  };
}

function paginaProntuarioVazia() {
  return {
    pacienteId: PACIENTE_ID,
    pacienteNome: 'Paciente Teste',
    itens: [],
    pagina: 1,
    tamanhoPagina: 10,
    totalRegistros: 0,
    totalPaginas: 0,
    temProximaPagina: false,
    temPaginaAnterior: false,
  };
}

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('MeuHistorico', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  const url = (pagina: number, situacao?: string) =>
    `${SessionPaths.meuHistorico}?pagina=${pagina}&tamanhoPagina=10${situacao ? `&situacao=${situacao}` : ''}`;

  beforeEach(async () => {
    await render(MeuHistorico, {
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
      .flush({ type: 'sessao-invalida', status: 401 }, { status: 401, statusText: 'Unauthorized' });
    await assentar();
  });

  afterEach(() => httpMock.verify());

  async function entrarComoPaciente(): Promise<void> {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();
  }

  it('Deve_ListarConsultasDeTodasAsSituacoes_QuandoPacienteAbreOHistorico', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([FUTURA, REALIZADA, CANCELADA]));
    await assentar();

    expect(await screen.findByText('Dra. Ana Souza')).toBeTruthy();
    expect(screen.getAllByText('Dr. Breno Lima')).toHaveLength(2);
    expect(screen.getByText('Agendada')).toBeTruthy();
    expect(screen.getByText('Realizada')).toBeTruthy();
    expect(screen.getByText('Cancelada')).toBeTruthy();
  });

  it('Deve_SepararProximasDasAnteriores_QuandoHistoricoCruzaOPresente', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([FUTURA, REALIZADA]));
    await assentar();

    const hoje = await screen.findByRole('separator', { name: /hoje/i });
    const listas = screen.getAllByRole('list');
    expect(listas).toHaveLength(2);
    expect(within(listas[0]).getByText('Dra. Ana Souza')).toBeTruthy();
    expect(within(listas[1]).getByText('Dr. Breno Lima')).toBeTruthy();
    expect(listas[0].compareDocumentPosition(hoje) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('Deve_BuscarNoServidor_QuandoPacienteFiltraPorSituacao', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([FUTURA, REALIZADA]));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: 'Realizadas' }));
    httpMock.expectOne(url(1, 'completed')).flush(pagina([REALIZADA]));
    await assentar();

    expect(screen.getByRole('button', { name: 'Realizadas' }).getAttribute('aria-pressed')).toBe('true');
    expect(screen.queryByText('Dra. Ana Souza')).toBeNull();
    expect(screen.getByText('Dr. Breno Lima')).toBeTruthy();
  });

  it('Deve_AvisarFiltroVazio_QuandoNenhumaConsultaTemASituacao', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([FUTURA]));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: 'Canceladas' }));
    httpMock.expectOne(url(1, 'cancelled')).flush(pagina([]));
    await assentar();

    expect(await screen.findByText(/nenhuma consulta cancelada/i)).toBeTruthy();
  });

  it('Deve_MostrarOQueFoiRegistrado_QuandoPacienteAbreConsultaRealizada', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([REALIZADA]));
    await assentar();

    const abrir = await screen.findByRole('button', { name: /ver o que foi registrado/i });
    fireEvent.click(abrir);
    // O detalhe é um componente próprio: nasce na detecção seguinte ao clique e então busca.
    await assentar();
    httpMock
      .expectOne(`${SessionPaths.meuProntuario}?consultaId=${REALIZADA.id}&pagina=1&tamanhoPagina=10`)
      .flush(paginaProntuarioVazia());
    await assentar();

    expect(abrir.getAttribute('aria-expanded')).toBe('true');
    expect(await screen.findByText(/nada foi registrado neste atendimento/i)).toBeTruthy();

    fireEvent.click(abrir);
    await assentar();
    expect(abrir.getAttribute('aria-expanded')).toBe('false');
    expect(screen.queryByText(/nada foi registrado neste atendimento/i)).toBeNull();
  });

  it('Deve_OferecerDetalheSoNaRealizada_QuandoConsultaAgendadaOuCancelada', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([FUTURA, CANCELADA]));
    await assentar();

    await screen.findByText('Dra. Ana Souza');
    expect(screen.queryByRole('button', { name: /ver o que foi registrado/i })).toBeNull();
  });

  it('Deve_AnexarConsultasAnteriores_QuandoPacientePedeMais', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([REALIZADA], true));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /mostrar consultas anteriores/i }));
    httpMock.expectOne(url(2)).flush(pagina([CANCELADA], false, 2));
    await assentar();

    expect(screen.getAllByText('Dr. Breno Lima')).toHaveLength(2);
    expect(screen.queryByRole('button', { name: /mostrar consultas anteriores/i })).toBeNull();
  });

  it('Deve_PermitirNovaTentativa_QuandoCargaFalhar', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).error(new ProgressEvent('error'));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /tentar novamente/i }));
    httpMock.expectOne(url(1)).flush(pagina([FUTURA]));
    await assentar();

    expect(await screen.findByText('Dra. Ana Souza')).toBeTruthy();
  });

  it('Deve_ManterFiltroSemListaAntiga_QuandoBuscaDoFiltroFalhar', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([FUTURA]));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: 'Canceladas' }));
    httpMock.expectOne(url(1, 'cancelled')).error(new ProgressEvent('error'));
    await assentar();

    expect(screen.queryByText('Dra. Ana Souza')).toBeNull();
    expect(screen.getByRole('button', { name: 'Canceladas' }).getAttribute('aria-pressed')).toBe('true');
    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    httpMock.expectOne(url(1, 'cancelled')).flush(pagina([CANCELADA]));
    await assentar();

    expect(screen.getByText('Dr. Breno Lima')).toBeTruthy();
  });

  it('Deve_ConvidarABuscar_QuandoPacienteAindaNaoTemConsultas', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([]));
    await assentar();

    expect(await screen.findByText(/ainda não tem consultas/i)).toBeTruthy();
    expect(screen.getByRole('link', { name: /buscar profissionais/i }).getAttribute('href')).toBe('/busca');
  });

  it('Deve_MostrarAvisoDaArea_QuandoContaNaoEDePaciente', async () => {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();

    expect(await screen.findByText(/área do paciente/i)).toBeTruthy();
    httpMock.expectNone((req) => req.url.startsWith(SessionPaths.meuHistorico));
  });
});
