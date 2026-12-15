import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { fireEvent, screen, within } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { vi } from 'vitest';
import { SiteHeader } from './site-header';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../core/auth/session.service';
import { SessionPaths } from '../../core/auth/session-paths';
import { SessaoEmitida } from '../../core/auth/models';

// HU-002: o cabeçalho reflete a sessão (D11). Anônimo/carregando: entradas de
// cadastro e acesso (nunca CTAs mortos). Autenticado: "Minha conta" + "Sair";
// "Sair" revoga no servidor (SEG-A09) e leva ao início.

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

// Zoneless: o teste espera o agendador + a entrega (delay 0) do mock HTTP
// antes das asserções de DOM.
function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('SiteHeader', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;
  let navegar: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    await render(SiteHeader, {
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

  it('Deve_ExibirEntrarECriarConta_Quando_O_USUARIOFor_Anonimo', async () => {
    httpMock
      .expectOne(SessionPaths.renew)
      .flush(
        { type: 'sessao-invalida', status: 401 },
        { status: 401, statusText: 'Unauthorized' },
      );

    const acoes = within(await screen.findByRole('navigation', { name: 'Ações da conta' }));

    expect(
      acoes.getByRole('link', { name: /^entrar$/i }),
    ).toBeTruthy();
    expect(
      acoes.getByRole('link', { name: /criar conta/i }),
    ).toBeTruthy();
    expect(acoes.queryByRole('button', { name: /sair/i })).toBeNull();
  });

  it('Deve_ExibirBuscarProfissionais_Quando_O_USUARIOFor_Anonimo', async () => {
    // HU-006 AC5: a vitrine é pública — o visitante encontra a busca no cabeçalho
    // sem sessão, ao lado das entradas de acesso.
    httpMock
      .expectOne(SessionPaths.renew)
      .flush(
        { type: 'sessao-invalida', status: 401 },
        { status: 401, statusText: 'Unauthorized' },
      );

    const acoes = within(await screen.findByRole('navigation', { name: 'Ações da conta' }));
    const link = acoes.getByRole('link', { name: /buscar profissionais/i });
    expect(link.getAttribute('href')).toContain('/busca');
  });

  it('Deve_ExibirMinhaContaESair_Quando_A_SESSAOEstiver_Ativa', async () => {
    httpMock
      .expectOne(SessionPaths.renew)
      .flush(
        { type: 'sessao-invalida', status: 401 },
        { status: 401, statusText: 'Unauthorized' },
      );
    sessao.adoptSession(SESSAO);
    await assentar();

    const acoes = within(
      await screen.findByRole('navigation', { name: 'Ações da conta' }),
    );
    expect(
      acoes.getByRole('link', { name: /minha conta/i }),
    ).toBeTruthy();
    expect(acoes.getByRole('button', { name: /sair/i })).toBeTruthy();
    expect(acoes.queryByRole('link', { name: /criar conta/i })).toBeNull();
  });

  it('Deve_RestaurarAcoesDeAutenticado_Quando_O_ArranqueRenovar_A_Sessao', async () => {
    // O cabeçalho ancora a renovação silenciosa no arranque (F5 com cookie).
    const requisicao = httpMock.expectOne(SessionPaths.renew);
    expect(requisicao.request.headers.get('X-Vivora-CSRF')).toBeTruthy();
    requisicao.flush(SESSAO);
    await assentar();

    const acoes = within(
      await screen.findByRole('navigation', { name: 'Ações da conta' }),
    );
    expect(
      await acoes.findByRole('link', { name: /minha conta/i }),
    ).toBeTruthy();
  });

  it('Deve_RevogarNoServidorEVoltarAoInicio_Quando_O_UsuarioClicar_EmSair', async () => {
    httpMock
      .expectOne(SessionPaths.renew)
      .flush(
        { type: 'sessao-invalida', status: 401 },
        { status: 401, statusText: 'Unauthorized' },
      );
    sessao.adoptSession(SESSAO);
    await assentar();

    const acoes = within(
      await screen.findByRole('navigation', { name: 'Ações da conta' }),
    );
    fireEvent.click(acoes.getByRole('button', { name: /sair/i }));
    await assentar();

    const requisicao = httpMock.expectOne(SessionPaths.logout);
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.headers.get('X-Vivora-CSRF')).toBeTruthy();
    requisicao.flush(null);
    await assentar();

    expect(sessao.state()).toBe('anonymous');
    expect(navegar).toHaveBeenCalledWith(['/']);
  });
});
