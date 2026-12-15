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
import { RegistroAtendimento } from './registro-atendimento';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-012 — tela do registro de atendimento: abrir sem registro leva ao modo de criação
// (404 tipado próprio), com registro abre preenchido para editar; consulta não realizada
// volta como alerta do servidor. Salvar navega ao prontuário do paciente.

const PROFISSIONAL_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa9';
const PACIENTE_ID = '3fa85f64-5717-4562-b3fc-2c963f66afb1';
const CONSULTA_ID = '3fa85f64-5717-4562-b3fc-2c963f66afc1';
const REGISTRO_ID = '3fa85f64-5717-4562-b3fc-2c963f66afd1';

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

const REGISTRO_EXISTENTE = {
  id: REGISTRO_ID,
  consultaId: CONSULTA_ID,
  pacienteId: PACIENTE_ID,
  profissionalId: PROFISSIONAL_ID,
  conteudo: 'Paciente avaliado; conduta mantida.',
  criadoEm: '2026-12-14T11:30:00Z',
  atualizadoEm: '2026-12-14T11:30:00Z',
};

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('RegistroAtendimento', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;
  let router: Router;

  const caminho = SessionPaths.registroAtendimento(CONSULTA_ID);

  beforeEach(async () => {
    await render(RegistroAtendimento, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
        {
          provide: ActivatedRoute,
          useValue: { paramMap: of(convertToParamMap({ consultaId: CONSULTA_ID })) },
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
  });

  afterEach(() => httpMock.verify());

  async function entrarComoProfissional(): Promise<void> {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();
  }

  function responderSemRegistro(): void {
    httpMock.expectOne(caminho).flush(
      {
        type: 'registro-nao-encontrado',
        title: 'Não encontrado',
        status: 404,
        detail: 'Registro de atendimento não encontrado.',
        errors: [],
      },
      { status: 404, statusText: 'Not Found' },
    );
  }

  it('Deve_AbrirEmModoCriacao_QuandoRegistroAindaNaoExiste', async () => {
    const navegar = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    await entrarComoProfissional();
    responderSemRegistro();
    await assentar();

    const campo = await screen.findByLabelText(/o que foi avaliado, combinado e conduzido/i);
    expect((campo as HTMLTextAreaElement).value).toBe('');

    fireEvent.input(campo, { target: { value: 'Conduta nova registrada.' } });
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /salvar registro/i }));
    await assentar();

    const criacao = httpMock.expectOne(caminho);
    expect(criacao.request.method).toBe('POST');
    expect(criacao.request.body).toEqual({ conteudo: 'Conduta nova registrada.' });
    criacao.flush({ ...REGISTRO_EXISTENTE, conteudo: 'Conduta nova registrada.' });
    await assentar();

    expect(navegar).toHaveBeenCalledWith(`/minha-conta/prontuario/${PACIENTE_ID}`);
  });

  it('Deve_AbrirPreenchidoParaEditar_QuandoRegistroJaExiste', async () => {
    const navegar = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    await entrarComoProfissional();
    httpMock.expectOne(caminho).flush(REGISTRO_EXISTENTE);
    await assentar();

    const campo = await screen.findByLabelText(/o que foi avaliado, combinado e conduzido/i);
    expect((campo as HTMLTextAreaElement).value).toBe('Paciente avaliado; conduta mantida.');

    fireEvent.input(campo, { target: { value: 'Texto editado pelo autor.' } });
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /salvar registro/i }));
    await assentar();

    const edicao = httpMock.expectOne(caminho);
    expect(edicao.request.method).toBe('PUT');
    expect(edicao.request.body).toEqual({ conteudo: 'Texto editado pelo autor.' });
    edicao.flush({ ...REGISTRO_EXISTENTE, conteudo: 'Texto editado pelo autor.' });
    await assentar();

    expect(navegar).toHaveBeenCalledWith(`/minha-conta/prontuario/${PACIENTE_ID}`);
  });

  it('Deve_ImpedirSalvarEmBranco_QuandoTextoSoTemEspacos', async () => {
    await entrarComoProfissional();
    responderSemRegistro();
    await assentar();

    const campo = await screen.findByLabelText(/o que foi avaliado, combinado e conduzido/i);
    fireEvent.input(campo, { target: { value: '   ' } });
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /salvar registro/i }));
    await assentar();

    expect(
      await screen.findByText(/escreva o que foi avaliado, combinado e conduzido/i),
    ).toBeTruthy();
    httpMock.expectNone({ method: 'POST' });
  });

  it('Deve_MostrarAlertaDoServidor_QuandoConsultaNaoFoiRealizada', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminho).flush(
      {
        type: 'consulta-nao-realizada',
        title: 'Conflito',
        status: 409,
        detail: 'Esta consulta ainda não foi marcada como realizada.',
        errors: [],
      },
      { status: 409, statusText: 'Conflict' },
    );
    await assentar();

    expect(
      await screen.findByText(/ainda não foi marcada como realizada/i),
    ).toBeTruthy();
    expect(screen.queryByLabelText(/o que foi avaliado/i)).toBeNull();
    const voltar = screen.getByRole('link', { name: /voltar para a agenda/i });
    expect(voltar.getAttribute('href')).toBe('/minha-conta/agenda');
  });

  it('Deve_OferecerNovaTentativa_QuandoCargaFalhaPorRede', async () => {
    await entrarComoProfissional();
    httpMock.expectOne(caminho).error(new ProgressEvent('error'));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /tentar novamente/i }));
    await assentar();
    httpMock.expectOne(caminho).flush(REGISTRO_EXISTENTE);
    await assentar();

    expect(
      await screen.findByLabelText(/o que foi avaliado, combinado e conduzido/i),
    ).toBeTruthy();
  });

  it('Deve_ManterFormularioComAviso_QuandoSalvarFalharPorRede', async () => {
    await entrarComoProfissional();
    responderSemRegistro();
    await assentar();

    const campo = await screen.findByLabelText(/o que foi avaliado, combinado e conduzido/i);
    fireEvent.input(campo, { target: { value: 'Texto para salvar.' } });
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /salvar registro/i }));
    await assentar();
    httpMock.expectOne(caminho).error(new ProgressEvent('error'));
    await assentar();

    expect(await screen.findByText(/não foi possível salvar agora/i)).toBeTruthy();
    expect((campo as HTMLTextAreaElement).value).toBe('Texto para salvar.');
  });

  it('Deve_TrocarParaEdicao_QuandoSalvarColideComRegistroExistente', async () => {
    const navegar = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    await entrarComoProfissional();
    responderSemRegistro();
    await assentar();

    const campo = await screen.findByLabelText(/o que foi avaliado, combinado e conduzido/i);
    fireEvent.input(campo, { target: { value: 'Texto da corrida.' } });
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /salvar registro/i }));
    await assentar();
    httpMock.expectOne(caminho).flush(
      {
        type: 'registro-ja-existe',
        title: 'Conflito',
        status: 409,
        detail: 'Esta consulta já tem um registro de atendimento.',
        errors: [],
      },
      { status: 409, statusText: 'Conflict' },
    );
    await assentar();
    expect(await screen.findByText(/já tem um registro de atendimento/i)).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /salvar registro/i }));
    await assentar();
    const edicao = httpMock.expectOne(caminho);
    expect(edicao.request.method).toBe('PUT');
    edicao.flush({ ...REGISTRO_EXISTENTE, conteudo: 'Texto da corrida.' });
    await assentar();

    expect(navegar).toHaveBeenCalledWith(`/minha-conta/prontuario/${PACIENTE_ID}`);
  });

  it('Deve_MostrarAvisoDaArea_QuandoContaNaoForDeProfissional', async () => {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();

    expect(await screen.findByText(/registro do atendimento do profissional fica na conta do profissional/i))
      .toBeTruthy();
    httpMock.expectNone(caminho);
  });
});
