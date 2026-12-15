import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { MeuCadastro } from './meu-cadastro';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// Refatoração UX/UI §5.2: o cadastro do paciente mostra os dados reais da
// conta vindos da sessão (nome/e-mail/papel). CPF, nascimento, telefone e
// endereço não existem no backend hoje — a tela não os simula.

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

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

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('MeuCadastro', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  beforeEach(async () => {
    await render(MeuCadastro, {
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
  });

  afterEach(() => httpMock.verify());

  it('Deve_MostrarDadosDaConta_Quando_PacienteAbreMeuCadastro', async () => {
    sessao.adoptSession(SESSAO);
    await assentar();

    expect(
      await screen.findByRole('heading', { name: /meu cadastro/i }),
    ).toBeTruthy();
    expect(screen.getByText(/helena vilela/i)).toBeTruthy();
    expect(screen.getByText(/helena@exemplo\.com/i)).toBeTruthy();
    expect(screen.getByText(/paciente/i)).toBeTruthy();
  });

  it('Deve_MostrarPapelDoProfissional_Quando_ProfissionalAbreMeuCadastro', async () => {
    sessao.adoptSession({
      ...SESSAO,
      usuario: { ...SESSAO.usuario, nome: 'Dra. Ana Souza', papel: 'profissional' },
    });
    await assentar();

    expect(
      await screen.findByText(/profissional de saúde/i),
    ).toBeTruthy();
  });

  it('Deve_NaoInventarDadosCadastrais_Quando_PacienteAbreMeuCadastro', async () => {
    sessao.adoptSession(SESSAO);
    await assentar();

    await screen.findByRole('heading', { name: /meu cadastro/i });
    expect(screen.queryByText(/cpf/i)).toBeNull();
    expect(screen.queryByText(/telefone/i)).toBeNull();
    expect(screen.queryByText(/data de nascimento/i)).toBeNull();
  });
});
