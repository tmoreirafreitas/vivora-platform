import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRoute,
  convertToParamMap,
  provideRouter,
} from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { of } from 'rxjs';
import { ItemDoProntuario } from '../services/registro-api.service';
import { Prontuario } from './prontuario';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-012 — prontuário do paciente para o profissional com vínculo: registros de todos os
// autores em ordem cronológica identificados por autor e consulta (o próprio com ação de
// editar), e as consultas realizadas suas ainda sem registro com a ação de registrar.
// Sem vínculo, o 404 tipado vira o aviso da área.

const PROFISSIONAL_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa9';
const OUTRO_PROFISSIONAL_ID = '3fa85f64-5717-4562-b3fc-2c963f66afb9';
const PACIENTE_ID = '3fa85f64-5717-4562-b3fc-2c963f66afb1';
const CONSULTA_1 = '3fa85f64-5717-4562-b3fc-2c963f66afc1';
const CONSULTA_2 = '3fa85f64-5717-4562-b3fc-2c963f66afc2';
const CONSULTA_3 = '3fa85f64-5717-4562-b3fc-2c963f66afc3';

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

const REGISTRO_PROPRIO: ItemDoProntuario = {
  tipo: 'registro',
  exames: null,
  instrucoes: null,
  id: '3fa85f64-5717-4562-b3fc-2c963f66afd1',
  consultaId: CONSULTA_1,
  consultaInicio: '2026-12-14T11:00:00Z',
  consultaFim: '2026-12-14T11:30:00Z',
  autorId: PROFISSIONAL_ID,
  autorNome: 'Dra. Ana Souza',
  conteudo: 'Registro da própria profissional.',
  criadoEm: '2026-12-14T11:35:00Z',
  atualizadoEm: '2026-12-14T11:35:00Z',
};

const REGISTRO_DE_OUTRO: ItemDoProntuario = {
  ...REGISTRO_PROPRIO,
  id: '3fa85f64-5717-4562-b3fc-2c963f66afd2',
  consultaId: CONSULTA_2,
  autorId: OUTRO_PROFISSIONAL_ID,
  autorNome: 'Dr. Breno Lima',
  conteudo: 'Registro de outro profissional.',
  criadoEm: '2026-12-15T11:35:00Z',
  atualizadoEm: '2026-12-15T11:35:00Z',
};

const PEDIDO_PROPRIO: ItemDoProntuario = {
  tipo: 'pedido-exames',
  id: '3fa85f64-5717-4562-b3fc-2c963f66afe1',
  autorId: PROFISSIONAL_ID,
  autorNome: 'Dra. Ana Souza',
  consultaId: null,
  consultaInicio: null,
  consultaFim: null,
  conteudo: null,
  exames: 'Hemograma completo; glicemia de jejum.',
  instrucoes: 'Jejum de 8 horas.',
  criadoEm: '2026-12-14T15:00:00Z',
  atualizadoEm: '2026-12-14T15:00:00Z',
};

const PEDIDO_DE_OUTRO: ItemDoProntuario = {
  ...PEDIDO_PROPRIO,
  id: '3fa85f64-5717-4562-b3fc-2c963f66afe2',
  autorId: OUTRO_PROFISSIONAL_ID,
  autorNome: 'Dr. Breno Lima',
  exames: 'Ecocardiograma.',
  instrucoes: null,
  criadoEm: '2026-12-15T15:00:00Z',
};

const REALIZADA_SEM_REGISTRO = {
  id: CONSULTA_3,
  inicio: '2026-12-16T11:00:00Z',
  fim: '2026-12-16T11:30:00Z',
};

function paginaProntuario(itens: ItemDoProntuario[], temProximaPagina = false) {
  return {
    pacienteId: PACIENTE_ID,
    pacienteNome: 'Paciente Teste',
    itens,
    pagina: 1,
    tamanhoPagina: 10,
    totalRegistros: itens.length,
    totalPaginas: 1,
    temProximaPagina,
    temPaginaAnterior: false,
  };
}

function paginaRealizadas(itens: typeof REALIZADA_SEM_REGISTRO[]) {
  return {
    itens,
    pagina: 1,
    tamanhoPagina: 10,
    totalRegistros: itens.length,
    totalPaginas: 1,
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

describe('Prontuario', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  const caminhoProntuario = `${SessionPaths.prontuario(PACIENTE_ID)}?pagina=1&tamanhoPagina=10`;
  const caminhoRealizadas = `${SessionPaths.consultasRealizadasSemRegistro(PACIENTE_ID)}?pagina=1&tamanhoPagina=10`;

  beforeEach(async () => {
    await render(Prontuario, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
        {
          provide: ActivatedRoute,
          useValue: { paramMap: of(convertToParamMap({ pacienteId: PACIENTE_ID })) },
        },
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

  it('Deve_ListarRegistrosComAutorEConsulta_QuandoProfissionalComVinculoAbre', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminhoProntuario).flush(paginaProntuario([REGISTRO_PROPRIO, REGISTRO_DE_OUTRO]));
    await assentar();
    httpMock.expectOne(caminhoRealizadas).flush(paginaRealizadas([]));
    await assentar();

    expect(
      await screen.findByRole('heading', { name: /prontuário de Paciente Teste/i }),
    ).toBeTruthy();
    expect(screen.getByText('Dra. Ana Souza')).toBeTruthy();
    expect(screen.getByText('Dr. Breno Lima')).toBeTruthy();
    expect(screen.getByText('Registro da própria profissional.')).toBeTruthy();
    expect(screen.getByText('Registro de outro profissional.')).toBeTruthy();

    // Editar só o próprio registro; o de outro profissional é só leitura.
    const editar = screen.getByRole('link', { name: /editar registro da consulta de/i });
    expect(editar.getAttribute('href')).toBe(`/minha-conta/agenda/${CONSULTA_1}/registro`);
    expect(screen.getAllByRole('link', { name: /editar registro da consulta de/i }))
      .toHaveLength(1);
  });

  it('Deve_ListarRealizadasSemRegistroComAcaoRegistrar_QuandoHaPendentes', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminhoProntuario).flush(paginaProntuario([]));
    await assentar();
    httpMock.expectOne(caminhoRealizadas).flush(paginaRealizadas([REALIZADA_SEM_REGISTRO]));
    await assentar();

    expect(await screen.findByText(/nenhum registro ainda/i)).toBeTruthy();
    const registrar = screen.getByRole('link', { name: /registrar atendimento da consulta de/i });
    expect(registrar.getAttribute('href')).toBe(`/minha-conta/agenda/${CONSULTA_3}/registro`);
  });

  it('Deve_AnexarProximaPagina_QuandoMostraMaisRegistros', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminhoProntuario).flush(paginaProntuario([REGISTRO_PROPRIO], true));
    await assentar();
    httpMock.expectOne(caminhoRealizadas).flush(paginaRealizadas([]));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /mostrar mais registros/i }));
    await assentar();
    httpMock
      .expectOne(`${SessionPaths.prontuario(PACIENTE_ID)}?pagina=2&tamanhoPagina=10`)
      .flush({ ...paginaProntuario([REGISTRO_DE_OUTRO]), pagina: 2, temPaginaAnterior: true });
    await assentar();

    expect(await screen.findByText('Registro de outro profissional.')).toBeTruthy();
    expect(screen.getByText('Registro da própria profissional.')).toBeTruthy();
  });

  it('Deve_MostrarAvisoSemVinculo_QuandoServidorResponde404Tipado', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminhoProntuario).flush(
      {
        type: 'prontuario-nao-encontrado',
        title: 'Não encontrado',
        status: 404,
        detail: 'Prontuário não encontrado.',
        errors: [],
      },
      { status: 404, statusText: 'Not Found' },
    );
    await assentar();

    expect(
      await screen.findByText(/você não tem vínculo de atendimento com este paciente/i),
    ).toBeTruthy();
    httpMock.expectNone(caminhoRealizadas);
  });

  it('Deve_OferecerNovaTentativa_QuandoRealizadasFalhamPorRede', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminhoProntuario).flush(paginaProntuario([REGISTRO_PROPRIO]));
    await assentar();
    httpMock.expectOne(caminhoRealizadas).error(new ProgressEvent('error'));
    await assentar();

    expect(
      await screen.findByText(/não foi possível carregar as consultas realizadas/i),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await assentar();
    httpMock.expectOne(caminhoRealizadas).flush(paginaRealizadas([REALIZADA_SEM_REGISTRO]));
    await assentar();

    expect(
      await screen.findByRole('link', { name: /registrar atendimento da consulta de/i }),
    ).toBeTruthy();
  });

  it('Deve_MostrarAvisoDaArea_QuandoContaNaoForDeProfissional', async () => {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();

    expect(await screen.findByText(/prontuário do profissional fica na conta do profissional/i))
      .toBeTruthy();
    httpMock.expectNone(caminhoProntuario);
  });

  // Refatoração UX/UI §6.5: a timeline filtra os registros já carregados por
  // texto (autor ou conteúdo) sem nova requisição.
  it('Deve_FiltrarRegistrosCarregadosPorTexto_QuandoProfissionalBuscaNaTimeline', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminhoProntuario).flush(paginaProntuario([REGISTRO_PROPRIO, REGISTRO_DE_OUTRO]));
    await assentar();
    httpMock.expectOne(caminhoRealizadas).flush(paginaRealizadas([]));
    await assentar();

    const busca = await screen.findByLabelText(/buscar no prontuário/i);
    fireEvent.input(busca, { target: { value: 'Breno' } });
    await assentar();

    expect(screen.getByText('Registro de outro profissional.')).toBeTruthy();
    expect(screen.queryByText('Registro da própria profissional.')).toBeNull();

    fireEvent.input(busca, { target: { value: 'nada-combinante' } });
    await assentar();
    expect(screen.getByText(/nenhum registro corresponde à busca/i)).toBeTruthy();
  });

  it('Deve_IntercalarPedidosNaTimeline_ComExamesInstrucoesAutorEData', async () => {
    await entrarComoProfissional();
    httpMock
      .expectOne(caminhoProntuario)
      .flush(paginaProntuario([REGISTRO_PROPRIO, PEDIDO_PROPRIO, PEDIDO_DE_OUTRO]));
    await assentar();
    httpMock.expectOne(caminhoRealizadas).flush(paginaRealizadas([]));
    await assentar();

    const itens = await screen.findAllByRole('listitem');
    expect(itens[1].textContent).toContain('Pedido de exames de 14 de dezembro de 2026');
    expect(itens[1].textContent).toContain('Dra. Ana Souza');
    expect(screen.getByText('Hemograma completo; glicemia de jejum.')).toBeTruthy();
    expect(screen.getByText('Jejum de 8 horas.')).toBeTruthy();
    expect(itens[2].textContent).toContain('Dr. Breno Lima');
    expect(screen.getByText('Ecocardiograma.')).toBeTruthy();

    // Editar só o próprio pedido; o de outro profissional é só leitura.
    const editar = screen.getAllByRole('link', { name: /editar pedido de exames/i });
    expect(editar).toHaveLength(1);
    expect(editar[0].getAttribute('href')).toBe(
      `/minha-conta/prontuario/${PACIENTE_ID}/pedidos-exames/${PEDIDO_PROPRIO.id}`,
    );
  });

  it('Deve_OferecerNovoPedidoDeExames_QuandoProfissionalComVinculoAbre', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminhoProntuario).flush(paginaProntuario([]));
    await assentar();
    httpMock.expectOne(caminhoRealizadas).flush(paginaRealizadas([]));
    await assentar();

    const novo = await screen.findByRole('link', { name: /novo pedido de exames/i });
    expect(novo.getAttribute('href')).toBe(`/minha-conta/prontuario/${PACIENTE_ID}/pedidos-exames/novo`);
  });

  it('Deve_FiltrarPeloTextoDosExames_QuandoBuscaCasaUmPedido', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminhoProntuario).flush(paginaProntuario([REGISTRO_PROPRIO, PEDIDO_PROPRIO]));
    await assentar();
    httpMock.expectOne(caminhoRealizadas).flush(paginaRealizadas([]));
    await assentar();

    const busca = await screen.findByLabelText(/buscar no prontuário/i);
    fireEvent.input(busca, { target: { value: 'glicemia' } });
    await assentar();

    expect(screen.getByText('Hemograma completo; glicemia de jejum.')).toBeTruthy();
    expect(screen.queryByText('Registro da própria profissional.')).toBeNull();
  });

  // HU-015 AC4: do próprio atendimento registrado nasce o pedido vinculado a ele.
  it('Deve_OferecerPedidoDoAtendimento_QuandoRegistroOuRealizadaSaoDoProprioProfissional', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminhoProntuario).flush(paginaProntuario([REGISTRO_PROPRIO, REGISTRO_DE_OUTRO]));
    await assentar();
    httpMock.expectOne(caminhoRealizadas).flush(paginaRealizadas([REALIZADA_SEM_REGISTRO]));
    await assentar();

    const links = await screen.findAllByRole('link', { name: /pedir exames do atendimento/i });
    expect(links).toHaveLength(2);
    const href = links[0].getAttribute('href') ?? '';
    expect(href.startsWith(`/minha-conta/prontuario/${PACIENTE_ID}/pedidos-exames/novo?`)).toBe(true);
    expect(href).toContain(`consultaId=${CONSULTA_1}`);
    expect(links[1].getAttribute('href')).toContain(`consultaId=${REALIZADA_SEM_REGISTRO.id}`);
  });

  it('Deve_IndicarAtendimentoDeOrigem_QuandoPedidoEstaVinculado', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminhoProntuario).flush(
      paginaProntuario([
        { ...PEDIDO_PROPRIO, consultaId: CONSULTA_1, consultaInicio: '2026-12-14T11:00:00Z', consultaFim: '2026-12-14T11:30:00Z' },
      ]),
    );
    await assentar();
    httpMock.expectOne(caminhoRealizadas).flush(paginaRealizadas([]));
    await assentar();

    expect(await screen.findByText(/pedido no atendimento de/i)).toBeTruthy();
  });
});
