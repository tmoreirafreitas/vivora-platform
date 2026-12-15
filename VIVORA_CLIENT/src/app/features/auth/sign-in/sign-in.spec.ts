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
  Router,
} from '@angular/router';
import { fireEvent, screen, within } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { vi } from 'vitest';
import { SignIn } from './sign-in';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-002 AC3/AC4 — acesso: credenciais válidas entram na plataforma; as
// inválidas recebem o erro genérico único sem enumerar contas (SEG-A11); o
// bloqueio por tentativas orienta a esperar; falha de rede é indisponibilidade.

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

function preencher(email: string, senha: string): void {
  fireEvent.input(screen.getByLabelText('E-mail'), { target: { value: email } });
  fireEvent.input(screen.getByLabelText('Senha'), { target: { value: senha } });
}

async function enviarFormulario(nomeBotao = 'Entrar'): Promise<void> {
  fireEvent.click(screen.getByRole('button', { name: nomeBotao }));
  await assentar();
}

// Zoneless: um macrotask permite ao agendador refletir os signals no DOM.
function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('SignIn', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;
  let navegar: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    await render(SignIn, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    sessao = TestBed.inject(SessionService);
    navegar = vi.spyOn(TestBed.inject(Router), 'navigate');
  });

  afterEach(() => httpMock.verify());

  it('Deve_EntrarNaPlataforma_Quando_CredenciaisForem_Aceitas', async () => {
    preencher('helena@exemplo.com', 'senha-forte-123');
    await enviarFormulario();

    const requisicao = httpMock.expectOne(SessionPaths.sessions);
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.body).toEqual({
      email: 'helena@exemplo.com',
      senha: 'senha-forte-123',
    });
    requisicao.flush(SESSAO);
    await assentar();

    expect(sessao.state()).toBe('authenticated');
    expect(navegar).toHaveBeenCalledWith(['/minha-conta']);
  });

  it('Deve_ExibirErroGenericoComLinkDeRecuperacao_Quando_A_CredencialFor_Rejeitada', async () => {
    preencher('helena@exemplo.com', 'senha-errada-123456');
    await enviarFormulario();

    httpMock
      .expectOne(SessionPaths.sessions)
      .flush(
        {
          type: 'credenciais-invalidas',
          title: 'Erro',
          status: 422,
          detail: 'E-mail ou senha incorretos.',
        },
        { status: 422, statusText: 'Unprocessable Entity' },
      );
    await assentar();

    const faixa = await screen.findByRole('alert');
    expect(
      within(faixa).getByText(/E-mail ou senha incorretos\./),
    ).toBeTruthy();
    expect(
      within(faixa).getByRole('link', { name: /esqueci minha senha/i }),
    ).toBeTruthy();
    expect(sessao.state()).not.toBe('authenticated');
  });

  it('Deve_OrientarAguardar_Quando_A_ContaFor_Bloqueada_Por_Tentativas', async () => {
    preencher('helena@exemplo.com', 'senha-errada-123456');
    await enviarFormulario();

    httpMock
      .expectOne(SessionPaths.sessions)
      .flush(
        {
          type: 'login-bloqueado',
          title: 'Muitas tentativas',
          status: 429,
          detail: 'Muitas tentativas para esta conta. Aguarde alguns minutos.',
        },
        { status: 429, statusText: 'Too Many Requests' },
      );
    await assentar();

    expect(
      await screen.findByText(/aguarde alguns minutos/i),
    ).toBeTruthy();
  });

  it('Deve_AvisarIndisponibilidadeSemPerderOFomulario_Quando_A_ConexaoFalhar', async () => {
    preencher('helena@exemplo.com', 'senha-forte-123');
    await enviarFormulario();

    httpMock
      .expectOne(SessionPaths.sessions)
      .error(new ErrorEvent('network error'), {
        status: 0,
        statusText: 'Unknown Error',
      });
    await assentar();

    expect(
      await screen.findByText(/não foi possível conectar/i),
    ).toBeTruthy();
    const email = screen.getByLabelText('E-mail') as HTMLInputElement;
    expect(email.value).toBe('helena@exemplo.com');
  });

  it('Deve_MostrarBotaoOcupado_Quando_A_EntradaEsta_Em_Andamento', async () => {
    preencher('helena@exemplo.com', 'senha-forte-123');
    await enviarFormulario();
    httpMock
      .match(SessionPaths.sessions)
      .forEach((r) => r.flush(SESSAO));

    const ocupado = await screen.findByRole('button', { name: /entrando/i });
    expect(ocupado.getAttribute('aria-busy')).toBe('true');
  });
});

// HU-008 AC4 — o retorno do agendamento: quem clicou num horário sem sessão volta à página do
// profissional depois de entrar; retorno que aponta para fora da plataforma é ignorado
// (anti open-redirect) e cai na área padrão.
describe('SignIn com retorno do agendamento', () => {
  async function montarComRetorno(returnUrl: string) {
    await render(SignIn, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: { queryParamMap: convertToParamMap({ returnUrl }) },
          },
        },
      ],
    });
    return {
      httpMock: TestBed.inject(HttpTestingController),
      navegar: vi.spyOn(TestBed.inject(Router), 'navigate'),
    };
  }

  async function entrar(): Promise<void> {
    preencher('helena@exemplo.com', 'senha-forte-123');
    fireEvent.click(screen.getByRole('button', { name: 'Entrar' }));
    await assentar();
  }

  it('Deve_VoltarParaPaginaDoProfissional_QuandoLoginVierDoAgendamento', async () => {
    const retorno = '/profissionais/3fa85f64-5717-4562-b3fc-2c963f66afa6';
    const { httpMock, navegar } = await montarComRetorno(retorno);

    await entrar();
    httpMock.expectOne(SessionPaths.sessions).flush(SESSAO);
    await assentar();

    expect(navegar).toHaveBeenCalledWith([retorno]);
    httpMock.verify();
  });

  it('Deve_IgnorarRetornoExterno_QuandoReturnUrlApontaParaForaDaPlataforma', async () => {
    const { httpMock, navegar } = await montarComRetorno('https://exemplo.com/fake');

    await entrar();
    httpMock.expectOne(SessionPaths.sessions).flush(SESSAO);
    await assentar();

    expect(navegar).toHaveBeenCalledWith(['/minha-conta']);
    httpMock.verify();
  });
});
