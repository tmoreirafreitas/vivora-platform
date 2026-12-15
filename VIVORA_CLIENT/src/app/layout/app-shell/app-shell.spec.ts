import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { vi } from 'vitest';
import { AppShell } from './app-shell';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../core/auth/session.service';
import { SessionPaths } from '../../core/auth/session-paths';
import { SessaoEmitida } from '../../core/auth/models';

// Refatoração UX/UI (Premissa XI): a casca autenticada é estrutural (rota-pai),
// com navegação própria por papel — nenhum item institucional (Benefícios,
// Funcionalidades, Como funciona, Entrar, Criar conta) aparece dentro dela.
// Na vitrine pública (anônimo), a casca é a pública de sempre.

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function sessaoDe(papel: string, nome = 'Helena Vilela'): SessaoEmitida {
  return {
    accessToken: 'jwt-de-acesso',
    tokenType: 'Bearer',
    expiresIn: 900,
    usuario: {
      id: '3fa85f64-5717-4562-b3fc-2c963f66afa6',
      nome,
      email: 'helena@exemplo.com',
      papel,
    },
  };
}

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('AppShell', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  beforeEach(async () => {
    await render(AppShell, {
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

  it('Deve_MostrarNavDoPaciente_Quando_SessaoEDePaciente', async () => {
    sessao.adoptSession(sessaoDe('paciente'));
    await assentar();

    const nav = await screen.findByRole('navigation', {
      name: /navegação do paciente/i,
    });
    expect(nav).toBeTruthy();
    expect(screen.getByRole('link', { name: /início/i })).toBeTruthy();
    expect(
      screen.getByRole('link', { name: /buscar profissionais/i }).getAttribute('href'),
    ).toBe('/busca');
    expect(
      screen.getByRole('link', { name: /minhas consultas/i }).getAttribute('href'),
    ).toBe('/minha-conta/consultas');
    expect(
      screen.getByRole('link', { name: /meu cadastro/i }).getAttribute('href'),
    ).toBe('/minha-conta/cadastro');
    expect(
      screen.getByRole('link', { name: /notificações/i }).getAttribute('href'),
    ).toBe('/minha-conta/notificacoes');
    expect(screen.getByText(/helena vilela/i)).toBeTruthy();
  });

  // HU-015: histórico de consultas e prontuário do próprio paciente entram na navegação dele.
  it('Deve_LevarAoHistoricoEAoProntuario_Quando_SessaoEDePaciente', async () => {
    sessao.adoptSession(sessaoDe('paciente'));
    await assentar();

    await screen.findByRole('navigation', { name: /navegação do paciente/i });
    expect(
      screen.getByRole('link', { name: /histórico de consultas/i }).getAttribute('href'),
    ).toBe('/minha-conta/historico');
    expect(
      screen.getByRole('link', { name: /meu prontuário/i }).getAttribute('href'),
    ).toBe('/minha-conta/prontuario');
  });

  it('Deve_MostrarNavDoProfissional_Quando_SessaoEDeProfissional', async () => {
    sessao.adoptSession(sessaoDe('profissional', 'Dra. Ana Souza'));
    await assentar();

    expect(
      await screen.findByRole('navigation', { name: /navegação do profissional/i }),
    ).toBeTruthy();
    expect(
      screen.getByRole('link', { name: /agenda/i }).getAttribute('href'),
    ).toBe('/minha-conta/agenda');
    expect(
      screen.getByRole('link', { name: /pacientes/i }).getAttribute('href'),
    ).toBe('/minha-conta/pacientes');
    expect(
      screen.getByRole('link', { name: /disponibilidade/i }).getAttribute('href'),
    ).toBe('/minha-conta/disponibilidade');
    expect(
      screen.getByRole('link', { name: /perfil profissional/i }).getAttribute('href'),
    ).toBe('/minha-conta/perfil');
    expect(screen.queryByRole('link', { name: /minhas consultas/i })).toBeNull();
    expect(screen.queryByRole('link', { name: /meu cadastro/i })).toBeNull();
  });

  it('Deve_MostrarNavDaAdministracao_Quando_SessaoEDeAdministrador', async () => {
    sessao.adoptSession(sessaoDe('admin', 'Administradora'));
    await assentar();

    expect(
      await screen.findByRole('navigation', {
        name: /navegação da administração/i,
      }),
    ).toBeTruthy();
    expect(
      screen
        .getByRole('link', { name: /validação de cadastros/i })
        .getAttribute('href'),
    ).toBe('/administracao/validacao-de-profissionais');
    expect(screen.queryByRole('link', { name: /minhas consultas/i })).toBeNull();
    expect(screen.queryByRole('link', { name: /agenda/i })).toBeNull();
  });

  it('Deve_OcultarItensInstitucionais_Quando_SessaoEstaAutenticada', async () => {
    sessao.adoptSession(sessaoDe('paciente'));
    await assentar();

    await screen.findByRole('navigation', { name: /navegação do paciente/i });
    expect(screen.queryByText(/benefícios/i)).toBeNull();
    expect(screen.queryByText(/funcionalidades/i)).toBeNull();
    expect(screen.queryByText(/como funciona/i)).toBeNull();
    expect(screen.queryByRole('link', { name: /^entrar$/i })).toBeNull();
    expect(screen.queryByRole('link', { name: /criar conta/i })).toBeNull();
  });

  it('Deve_ManterUsuarioVisivelSemNav_Quando_PapelNaoForReconhecido', async () => {
    sessao.adoptSession(sessaoDe('desconhecido'));
    await assentar();

    expect(await screen.findByText(/helena vilela/i)).toBeTruthy();
    expect(
      screen.queryByRole('navigation', { name: /navegação do paciente/i }),
    ).toBeNull();
    expect(screen.getByRole('button', { name: /sair da conta/i })).toBeTruthy();
  });

  it('Deve_ManterCascaPublica_Quando_SessaoEAnonimaNaVitrine', async () => {
    await assentar();

    expect(
      await screen.findByRole('link', { name: /^entrar$/i }),
    ).toBeTruthy();
    expect(screen.getByRole('link', { name: /criar conta/i })).toBeTruthy();
    expect(
      screen.queryByRole('navigation', { name: /navegação do paciente/i }),
    ).toBeNull();
  });

  it('Deve_EncerrarSessaoEVoltarAoInicio_Quando_SairForClicadoNaCasca', async () => {
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate');
    sessao.adoptSession(sessaoDe('profissional', 'Dra. Ana Souza'));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /sair da conta/i }),
    );
    await assentar();

    httpMock.expectOne(SessionPaths.logout).flush(null);
    await assentar();

    expect(sessao.state()).toBe('anonymous');
    expect(navegar).toHaveBeenCalledWith(['/']);
  });
});
