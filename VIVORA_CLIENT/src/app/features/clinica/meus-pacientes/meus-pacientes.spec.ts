import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { MeusPacientes } from './meus-pacientes';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-013 — "Meus pacientes": só os pacientes com vínculo de atendimento, da consulta mais
// recente do par à mais antiga, cada um levando ao prontuário. Filtro por nome feito pelo
// servidor; a linha do "hoje" separa quem tem consulta marcada de quem já foi atendido.

const PACIENTE_FUTURO = '3fa85f64-5717-4562-b3fc-2c963f66afb1';
const PACIENTE_PASSADO = '3fa85f64-5717-4562-b3fc-2c963f66afb2';

const SESSAO_PROFISSIONAL: SessaoEmitida = {
  accessToken: 'jwt-de-acesso',
  tokenType: 'Bearer',
  expiresIn: 900,
  usuario: {
    id: '3fa85f64-5717-4562-b3fc-2c963f66afa9',
    nome: 'Dra. Ana Souza',
    email: 'dra@exemplo.com',
    papel: 'profissional',
  },
};

const SESSAO_PACIENTE: SessaoEmitida = {
  ...SESSAO_PROFISSIONAL,
  usuario: { ...SESSAO_PROFISSIONAL.usuario, papel: 'paciente' },
};

const COM_CONSULTA_MARCADA = {
  pacienteId: PACIENTE_FUTURO,
  pacienteNome: 'Marcos Prado',
  consultaMaisRecenteInicio: '2099-01-05T12:00:00Z',
  totalRegistros: 0,
};

const JA_ATENDIDA = {
  pacienteId: PACIENTE_PASSADO,
  pacienteNome: 'Júlia Antunes',
  consultaMaisRecenteInicio: '2020-03-02T12:00:00Z',
  totalRegistros: 3,
};

function pagina(itens: (typeof JA_ATENDIDA)[], numero = 1, temProximaPagina = false) {
  return {
    itens,
    pagina: numero,
    tamanhoPagina: 10,
    totalRegistros: itens.length,
    totalPaginas: temProximaPagina ? numero + 1 : numero,
    temProximaPagina,
    temPaginaAnterior: numero > 1,
  };
}

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(ms = 50): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

describe('MeusPacientes', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  const caminho = (pag = 1, nome?: string) =>
    `${SessionPaths.meusPacientes}?pagina=${pag}&tamanhoPagina=10` +
    (nome ? `&nome=${encodeURIComponent(nome)}` : '');

  beforeEach(async () => {
    await render(MeusPacientes, {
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

  async function abrirComo(itens: (typeof JA_ATENDIDA)[]): Promise<void> {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();
    httpMock.expectOne(caminho()).flush(pagina(itens));
    await assentar();
  }

  it('Deve_ListarPacientesComLinkParaProntuario_QuandoProfissionalTemVinculos', async () => {
    await abrirComo([COM_CONSULTA_MARCADA, JA_ATENDIDA]);

    expect(await screen.findByRole('heading', { name: /^pacientes$/i })).toBeTruthy();
    const linkJulia = screen.getByRole('link', { name: /júlia antunes/i });
    expect(linkJulia.getAttribute('href')).toBe(`/minha-conta/prontuario/${PACIENTE_PASSADO}`);
    expect(
      screen.getByRole('link', { name: /marcos prado/i }).getAttribute('href'),
    ).toBe(`/minha-conta/prontuario/${PACIENTE_FUTURO}`);
    expect(screen.getByText(/3 registros no prontuário/i)).toBeTruthy();
    expect(screen.getByText(/nenhum registro no prontuário/i)).toBeTruthy();
    expect(screen.getByText(/2 pacientes/i)).toBeTruthy();
  });

  it('Deve_SepararConsultaMarcadaDeAtendidos_QuandoHaFuturaEPassada', async () => {
    await abrirComo([COM_CONSULTA_MARCADA, JA_ATENDIDA]);

    expect(await screen.findByText(/próxima consulta/i)).toBeTruthy();
    expect(screen.getByText(/última consulta/i)).toBeTruthy();
    const itens = screen.getAllByRole('listitem');
    expect(itens).toHaveLength(3);
    expect(itens[1].textContent).toMatch(/hoje/i);
  });

  it('Deve_OmitirLinhaDoHoje_QuandoTodosJaForamAtendidos', async () => {
    await abrirComo([JA_ATENDIDA]);

    await screen.findByRole('link', { name: /júlia antunes/i });
    expect(screen.getAllByRole('listitem')).toHaveLength(1);
    expect(screen.getByText(/1 paciente$/i)).toBeTruthy();
  });

  it('Deve_ConvidarParaAgenda_QuandoAindaNaoHaPacientes', async () => {
    await abrirComo([]);

    expect(await screen.findByText(/a partir do primeiro agendamento/i)).toBeTruthy();
    expect(
      screen.getByRole('link', { name: /ver a agenda/i }).getAttribute('href'),
    ).toBe('/minha-conta/agenda');
  });

  it('Deve_BuscarNoServidorPeloNome_QuandoProfissionalDigitaNaBusca', async () => {
    await abrirComo([COM_CONSULTA_MARCADA, JA_ATENDIDA]);

    const busca = screen.getByRole('searchbox', { name: /buscar paciente pelo nome/i });
    fireEvent.input(busca, { target: { value: '  júlia ' } });
    await assentar(400);
    httpMock.expectOne(caminho(1, 'júlia')).flush(pagina([JA_ATENDIDA]));
    await assentar();

    expect(screen.queryByRole('link', { name: /marcos prado/i })).toBeNull();
    expect(screen.getByRole('link', { name: /júlia antunes/i })).toBeTruthy();
  });

  it('Deve_OferecerLimparBusca_QuandoFiltroNaoEncontraPaciente', async () => {
    await abrirComo([JA_ATENDIDA]);

    const busca = screen.getByRole('searchbox', { name: /buscar paciente pelo nome/i });
    fireEvent.input(busca, { target: { value: 'zé' } });
    await assentar(400);
    httpMock.expectOne(caminho(1, 'zé')).flush(pagina([]));
    await assentar();

    expect(screen.getByText(/nenhum paciente com “zé”/i)).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: /limpar busca/i }));
    await assentar(400);
    httpMock.expectOne(caminho()).flush(pagina([JA_ATENDIDA]));
    await assentar();

    expect(screen.getByRole('link', { name: /júlia antunes/i })).toBeTruthy();
    expect((busca as HTMLInputElement).value).toBe('');
  });

  it('Deve_AnexarProximaPagina_QuandoMostraMaisPacientes', async () => {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();
    httpMock.expectOne(caminho()).flush(pagina([COM_CONSULTA_MARCADA], 1, true));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /mostrar mais pacientes/i }));
    await assentar();
    httpMock.expectOne(caminho(2)).flush(pagina([JA_ATENDIDA], 2));
    await assentar();

    expect(screen.getByRole('link', { name: /marcos prado/i })).toBeTruthy();
    expect(screen.getByRole('link', { name: /júlia antunes/i })).toBeTruthy();
    expect(screen.queryByRole('button', { name: /mostrar mais pacientes/i })).toBeNull();
  });

  it('Deve_DescartarPaginaDoFiltroAnterior_QuandoBuscaMudaDuranteMostrarMais', async () => {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();
    httpMock.expectOne(caminho()).flush(pagina([COM_CONSULTA_MARCADA], 1, true));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /mostrar mais pacientes/i }));
    await assentar();
    const paginaAntiga = httpMock.expectOne(caminho(2));
    fireEvent.input(screen.getByRole('searchbox', { name: /buscar paciente pelo nome/i }), {
      target: { value: 'júlia' },
    });
    await assentar(400);
    httpMock.expectOne(caminho(1, 'júlia')).flush(pagina([JA_ATENDIDA]));
    await assentar();

    expect(paginaAntiga.cancelled).toBe(true);
    expect(screen.queryByRole('link', { name: /marcos prado/i })).toBeNull();
    expect(screen.getByRole('link', { name: /júlia antunes/i })).toBeTruthy();
  });

  it('Deve_MostrarErroComTentarNovamente_QuandoListaFalha', async () => {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();
    httpMock
      .expectOne(caminho())
      .flush({ status: 500 }, { status: 500, statusText: 'Server Error' });
    await assentar();

    expect((await screen.findByRole('alert')).textContent).toMatch(/não foi possível carregar/i);
    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await assentar();
    httpMock.expectOne(caminho()).flush(pagina([JA_ATENDIDA]));
    await assentar();

    expect(screen.queryByRole('alert')).toBeNull();
    expect(screen.getByRole('link', { name: /júlia antunes/i })).toBeTruthy();
  });

  it('Deve_AvisarAreaDoProfissionalSemChamarApi_QuandoSessaoEDePaciente', async () => {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();

    expect(await screen.findByText(/área do profissional/i)).toBeTruthy();
    httpMock.expectNone(caminho());
  });
});
