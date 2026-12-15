import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRoute,
  Router,
  convertToParamMap,
  provideRouter,
} from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { of } from 'rxjs';
import { PedidoDeExames } from './pedido-exames';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-014 — tela do pedido de exames: sem pedido no caminho, cria (exames obrigatórios,
// instruções opcionais); com pedido, abre preenchido para o autor editar. Salvar volta ao
// prontuário do paciente, onde o pedido entra na ordem cronológica.

const PROFISSIONAL_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa9';
const PACIENTE_ID = '3fa85f64-5717-4562-b3fc-2c963f66afb1';
const PEDIDO_ID = '3fa85f64-5717-4562-b3fc-2c963f66afe1';
const CONSULTA_ID = '3fa85f64-5717-4562-b3fc-2c963f66afc7';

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

const PEDIDO_EXISTENTE = {
  id: PEDIDO_ID,
  pacienteId: PACIENTE_ID,
  autorId: PROFISSIONAL_ID,
  exames: 'Hemograma completo.',
  instrucoes: 'Jejum de 8 horas.',
  criadoEm: '2026-12-14T11:30:00Z',
  atualizadoEm: '2026-12-14T11:30:00Z',
  consultaId: null as string | null,
};

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

function problema(type: string, status: number, detail: string, errors: unknown[] = []) {
  return { type, title: 'Erro', status, detail, errors };
}

describe('PedidoDeExames', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;
  let router: Router;

  const caminhoCriar = SessionPaths.pedidosExames(PACIENTE_ID);
  const caminhoPedido = SessionPaths.pedidoExames(PACIENTE_ID, PEDIDO_ID);
  const destino = `/minha-conta/prontuario/${PACIENTE_ID}`;

  async function montar(pedidoId: string | null, consulta: Record<string, string> = {}): Promise<void> {
    const parametros: Record<string, string> = { pacienteId: PACIENTE_ID };
    if (pedidoId) {
      parametros['pedidoId'] = pedidoId;
    }
    await render(PedidoDeExames, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: of(convertToParamMap(parametros)),
            queryParamMap: of(convertToParamMap(consulta)),
          },
        },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    sessao = TestBed.inject(SessionService);
    router = TestBed.inject(Router);
    httpMock
      .expectOne(SessionPaths.renew)
      .flush(
        { type: 'sessao-invalida', status: 401 },
        { status: 401, statusText: 'Unauthorized' },
      );
    await assentar();
  }

  async function entrarComoProfissional(): Promise<void> {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();
  }

  async function preencher(rotulo: RegExp, valor: string): Promise<HTMLTextAreaElement> {
    const campo = (await screen.findByLabelText(rotulo)) as HTMLTextAreaElement;
    fireEvent.input(campo, { target: { value: valor } });
    await assentar();
    return campo;
  }

  async function salvar(): Promise<void> {
    fireEvent.click(screen.getByRole('button', { name: /salvar pedido/i }));
    await assentar();
  }

  afterEach(() => httpMock.verify());

  it('Deve_CriarPedidoEVoltarAoProntuario_QuandoProfissionalPreencheExamesEInstrucoes', async () => {
    await montar(null);
    const navegar = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    await entrarComoProfissional();

    expect(await screen.findByRole('heading', { name: /novo pedido de exames/i })).toBeTruthy();
    await preencher(/exames pedidos/i, 'Hemograma completo.');
    await preencher(/instruções ao paciente/i, 'Jejum de 8 horas.');
    await salvar();

    const criacao = httpMock.expectOne(caminhoCriar);
    expect(criacao.request.method).toBe('POST');
    expect(criacao.request.body).toEqual({
      exames: 'Hemograma completo.',
      instrucoes: 'Jejum de 8 horas.',
    });
    criacao.flush(PEDIDO_EXISTENTE, { status: 201, statusText: 'Created' });
    await assentar();

    expect(navegar).toHaveBeenCalledWith(destino);
  });

  it('Deve_EnviarInstrucoesNulas_QuandoCampoDeInstrucoesFicaEmBranco', async () => {
    await montar(null);
    vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    await entrarComoProfissional();

    await preencher(/exames pedidos/i, 'Raio X de tórax.');
    await preencher(/instruções ao paciente/i, '   ');
    await salvar();

    const criacao = httpMock.expectOne(caminhoCriar);
    expect(criacao.request.body).toEqual({ exames: 'Raio X de tórax.', instrucoes: null });
    criacao.flush({ ...PEDIDO_EXISTENTE, instrucoes: null });
    await assentar();
  });

  it('Deve_ImpedirSalvar_QuandoExamesEstaoEmBranco', async () => {
    await montar(null);
    await entrarComoProfissional();

    await preencher(/exames pedidos/i, '   ');
    await salvar();

    expect(await screen.findByText(/informe os exames pedidos/i)).toBeTruthy();
    httpMock.expectNone(caminhoCriar);
  });

  it('Deve_MostrarContadoresComOsTetos_QuandoFormularioAbre', async () => {
    await montar(null);
    await entrarComoProfissional();

    await preencher(/exames pedidos/i, 'Hemograma');

    expect(await screen.findByText('9 de 2000 caracteres')).toBeTruthy();
    expect(screen.getByText('0 de 4000 caracteres')).toBeTruthy();
  });

  it('Deve_AbrirPreenchidoEEditarNoLugar_QuandoPedidoJaExiste', async () => {
    await montar(PEDIDO_ID);
    const navegar = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    await entrarComoProfissional();
    httpMock.expectOne(caminhoPedido).flush(PEDIDO_EXISTENTE);
    await assentar();

    expect(await screen.findByRole('heading', { name: /editar pedido de exames/i })).toBeTruthy();
    const exames = (await screen.findByLabelText(/exames pedidos/i)) as HTMLTextAreaElement;
    expect(exames.value).toBe('Hemograma completo.');
    expect((screen.getByLabelText(/instruções ao paciente/i) as HTMLTextAreaElement).value)
      .toBe('Jejum de 8 horas.');

    await preencher(/exames pedidos/i, 'Hemograma e TSH.');
    await salvar();

    const edicao = httpMock.expectOne(caminhoPedido);
    expect(edicao.request.method).toBe('PUT');
    expect(edicao.request.body).toEqual({ exames: 'Hemograma e TSH.', instrucoes: 'Jejum de 8 horas.' });
    edicao.flush({ ...PEDIDO_EXISTENTE, exames: 'Hemograma e TSH.' });
    await assentar();

    expect(navegar).toHaveBeenCalledWith(destino);
  });

  it('Deve_MostrarAvisoSemFormulario_QuandoPedidoNaoEDoAutor', async () => {
    await montar(PEDIDO_ID);
    await entrarComoProfissional();
    httpMock.expectOne(caminhoPedido).flush(
      problema('pedido-exames-nao-encontrado', 404, 'Pedido de exames não encontrado.'),
      { status: 404, statusText: 'Not Found' },
    );
    await assentar();

    expect(await screen.findByText(/pedido de exames não encontrado/i)).toBeTruthy();
    expect(screen.queryByLabelText(/exames pedidos/i)).toBeNull();
    const voltar = screen.getByRole('link', { name: /voltar para o prontuário/i });
    expect(voltar.getAttribute('href')).toBe(destino);
  });

  it('Deve_OferecerNovaTentativa_QuandoCargaDoPedidoFalhaPorRede', async () => {
    await montar(PEDIDO_ID);
    await entrarComoProfissional();
    httpMock.expectOne(caminhoPedido).error(new ProgressEvent('error'));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /tentar novamente/i }));
    await assentar();
    httpMock.expectOne(caminhoPedido).flush(PEDIDO_EXISTENTE);
    await assentar();

    expect(await screen.findByLabelText(/exames pedidos/i)).toBeTruthy();
  });

  it('Deve_MostrarAvisoDoServidor_QuandoProfissionalNaoTemVinculo', async () => {
    await montar(null);
    await entrarComoProfissional();

    await preencher(/exames pedidos/i, 'Hemograma.');
    await salvar();
    httpMock.expectOne(caminhoCriar).flush(
      problema('prontuario-nao-encontrado', 404, 'Prontuário não encontrado.'),
      { status: 404, statusText: 'Not Found' },
    );
    await assentar();

    expect(await screen.findByText(/prontuário não encontrado/i)).toBeTruthy();
  });

  it('Deve_MostrarErroNoCampo_QuandoServidorRecusaInstrucoes', async () => {
    await montar(null);
    await entrarComoProfissional();

    await preencher(/exames pedidos/i, 'Hemograma.');
    await salvar();
    httpMock.expectOne(caminhoCriar).flush(
      problema('validacao-de-campo', 400, 'Revise os campos.', [
        {
          code: 'validacao-de-campo',
          message: 'As instruções podem ter no máximo 4000 caracteres.',
          field: 'Instrucoes',
        },
      ]),
      { status: 400, statusText: 'Bad Request' },
    );
    await assentar();

    const campo = screen.getByLabelText(/instruções ao paciente/i);
    expect(campo.getAttribute('aria-invalid')).toBe('true');
    expect(await screen.findByText(/as instruções podem ter no máximo 4000/i)).toBeTruthy();
  });

  it('Deve_ManterTextosComAviso_QuandoSalvarFalharPorRede', async () => {
    await montar(null);
    await entrarComoProfissional();

    const campo = await preencher(/exames pedidos/i, 'Hemograma.');
    await salvar();
    httpMock.expectOne(caminhoCriar).error(new ProgressEvent('error'));
    await assentar();

    expect(await screen.findByText(/não foi possível salvar agora/i)).toBeTruthy();
    expect(campo.value).toBe('Hemograma.');
  });

  it('Deve_MostrarAvisoDaArea_QuandoContaNaoForDeProfissional', async () => {
    await montar(null);
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();

    expect(
      await screen.findByText(/o pedido de exames fica na conta do profissional/i),
    ).toBeTruthy();
    expect(screen.queryByLabelText(/exames pedidos/i)).toBeNull();
  });

  // HU-015 AC4: o pedido pode nascer vinculado ao atendimento de onde o profissional partiu.
  it('Deve_VincularAoAtendimento_QuandoPedidoParteDeUmAtendimento', async () => {
    await montar(null, { consultaId: CONSULTA_ID, inicio: '2026-12-07T11:00:00Z', fim: '2026-12-07T11:30:00Z' });
    vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    await entrarComoProfissional();

    expect(await screen.findByText(/este pedido fica vinculado ao atendimento de/i)).toBeTruthy();
    await preencher(/exames pedidos/i, 'Hemograma.');
    await salvar();

    const criacao = httpMock.expectOne(caminhoCriar);
    expect(criacao.request.body).toEqual({ exames: 'Hemograma.', instrucoes: null, consultaId: CONSULTA_ID });
    criacao.flush({ ...PEDIDO_EXISTENTE, consultaId: CONSULTA_ID }, { status: 201, statusText: 'Created' });
    await assentar();
  });

  it('Deve_CriarPedidoAvulso_QuandoProfissionalDesvinculaDoAtendimento', async () => {
    await montar(null, { consultaId: CONSULTA_ID, inicio: '2026-12-07T11:00:00Z', fim: '2026-12-07T11:30:00Z' });
    vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    await entrarComoProfissional();

    fireEvent.click(await screen.findByRole('button', { name: /desvincular do atendimento/i }));
    await assentar();
    expect(screen.queryByText(/este pedido fica vinculado ao atendimento de/i)).toBeNull();
    await preencher(/exames pedidos/i, 'Hemograma.');
    await salvar();

    const criacao = httpMock.expectOne(caminhoCriar);
    expect(criacao.request.body).toEqual({ exames: 'Hemograma.', instrucoes: null });
    criacao.flush(PEDIDO_EXISTENTE, { status: 201, statusText: 'Created' });
    await assentar();
  });

  it('Deve_IndicarVinculo_QuandoAutorEditaPedidoVinculado', async () => {
    await montar(PEDIDO_ID);
    await entrarComoProfissional();
    httpMock.expectOne(caminhoPedido).flush({ ...PEDIDO_EXISTENTE, consultaId: CONSULTA_ID });
    await assentar();

    expect(await screen.findByText(/este pedido está vinculado a um atendimento/i)).toBeTruthy();
    expect(screen.queryByRole('button', { name: /desvincular do atendimento/i })).toBeNull();
  });
});
