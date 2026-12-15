import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { HttpTestingController } from '@angular/common/http/testing';
import { fireEvent, screen, waitFor } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { App } from '../../app';
import { routes } from '../../app.routes';
import { SessionPaths } from '../../core/auth/session-paths';

// HU-001 CA2 — "criar conta" leva à escolha de perfil e segue para o cadastro.
// HU-001 CA3 — "entrar" leva ao acesso da plataforma.
// HU-002/HU-003 — os destinos deixaram de ser placeholders: formulários reais de
// cadastro de paciente e de profissional, e tela real de acesso.

const httpProviders = [provideHttpClient(), provideHttpClientTesting()];

async function abrirAplicacao() {
  const rendered = await render(App, {
    providers: [provideRouter(routes), ...httpProviders],
  });
  return { router: TestBed.inject(Router), ...rendered };
}

async function navegarEAssentar(router: Router, url: string) {
  await router.navigate([url]);
  await waitFor(() =>
    expect(router.url).toBe(url),
  );
}

describe('Entradas de cadastro e acesso (HU-001/HU-002)', () => {
  it('Deve_Exibir_AçõesCriarContaEEntrar_NoCabeçalhoDaPáginaInicial_Quando_VisitanteAbrir_A_PáginaInicial', async () => {
    const { router } = await abrirAplicacao();
    await navegarEAssentar(router, '/');

    expect(
      await screen.findByRole('link', { name: /criar conta/i }),
    ).toBeTruthy();
    expect(
      await screen.findByRole('link', { name: /^entrar$/i }),
    ).toBeTruthy();
  });

  it('Deve_LevarÀEscolhaDePerfil_Quando_VisitanteClicar_EmCriarConta', async () => {
    const { fixture, router } = await abrirAplicacao();
    await navegarEAssentar(router, '/');

    fireEvent.click(
      await screen.findByRole('link', { name: /criar conta/i }),
    );
    await fixture.whenStable();

    expect(router.url).toBe('/cadastro');
    expect(
      await screen.findByRole('heading', {
        level: 1,
        name: 'Quem vai criar a conta?',
      }),
    ).toBeTruthy();
    expect(
      await screen.findByRole('link', { name: /sou paciente/i }),
    ).toBeTruthy();
    expect(
      await screen.findByRole('link', {
        name: /sou profissional de saúde/i,
      }),
    ).toBeTruthy();
  });

  it('Deve_LevarAoFormularioDeCadastroDePaciente_Quando_VisitanteEscolher_Paciente', async () => {
    const { router } = await abrirAplicacao();
    await navegarEAssentar(router, '/cadastro');

    fireEvent.click(
      await screen.findByRole('link', { name: /sou paciente/i }),
    );
    await waitFor(() =>
      expect(router.url).toBe('/cadastro/paciente'),
    );

    expect(
      await screen.findByRole('heading', {
        level: 1,
        name: 'Cadastro de paciente',
      }),
    ).toBeTruthy();
    expect(
      await screen.findByLabelText('Nome completo'),
    ).toBeTruthy();
    expect(
      screen.queryByText(/este fluxo chega na próxima etapa do VIVORA/i),
    ).toBeNull();
  });

  it('Deve_LevarAoFormularioDeCadastroDeProfissional_Quando_VisitanteEscolher_ProfissionalDeSaúde', async () => {
    const { router } = await abrirAplicacao();
    await navegarEAssentar(router, '/cadastro');

    fireEvent.click(
      await screen.findByRole('link', { name: /sou profissional de saúde/i }),
    );
    await waitFor(() =>
      expect(router.url).toBe('/cadastro/profissional'),
    );

    expect(
      await screen.findByRole('heading', {
        level: 1,
        name: 'Cadastro de profissional de saúde',
      }),
    ).toBeTruthy();
    expect(
      await screen.findByLabelText('Nome completo'),
    ).toBeTruthy();
    expect(
      screen.queryByText(/este fluxo chega na próxima etapa do VIVORA/i),
    ).toBeNull();
  });

  it('Deve_LevarAoFormularioDeAcesso_Quando_VisitanteClicar_EmEntrar', async () => {
    const { fixture, router } = await abrirAplicacao();
    await navegarEAssentar(router, '/');

    fireEvent.click(
      await screen.findByRole('link', { name: /^entrar$/i }),
    );
    await fixture.whenStable();

    expect(router.url).toBe('/acesso');
    expect(
      await screen.findByRole('heading', {
        level: 1,
        name: 'Entrar no VIVORA',
      }),
    ).toBeTruthy();
    expect(await screen.findByLabelText('E-mail')).toBeTruthy();
  });

  it('Deve_LevarAoAcesso_Quando_AnonimoTentar_Abrir_MinhaConta', async () => {
    const { router } = await abrirAplicacao();
    // Sem await: a navegação só resolve quando o guard terminar — e o guard
    // espera a renovação que este teste atende em seguida.
    void router.navigate(['/minha-conta']);
    await new Promise((resolve) => setTimeout(resolve, 50)); // deixa o guard disparar o POST

    // O guard ancora a renovação silenciosa; sem cookie válido, a área
    // protegida devolve o visitante ao acesso.
    const requisicao = TestBed.inject(HttpTestingController).expectOne(
      SessionPaths.renew,
    );
    requisicao.flush(
      { type: 'sessao-invalida', status: 401 },
      { status: 401, statusText: 'Unauthorized' },
    );

    await waitFor(() =>
      expect(router.url).toBe('/acesso'),
    );
  });
});
