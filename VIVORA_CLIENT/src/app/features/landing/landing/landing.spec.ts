import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { render } from '@testing-library/angular/zoneless';
import { screen } from '@testing-library/dom';
import { Landing } from './landing';

// HU-001 CA1 — proposta de valor, benefícios e funcionalidades claros ao visitante.
// HU-001 CA5 — apenas funcionalidades da primeira entrega; nada de fases futuras.
// provideRouter: o cabeçalho da landing usa RouterLink (CA2/CA3), que exige Router.
// HU-002: o cabeçalho lê/inicia a sessão — HttpClient de teste atende a renovação.
const providers = [
  provideRouter([]),
  provideHttpClient(),
  provideHttpClientTesting(),
];

describe('Landing', () => {
  it('Deve_Exibir_PropostaDeValorBeneficiosEFuncionalidades_Quando_VisitanteAbrir_A_PáginaInicial', async () => {
    await render(Landing, { providers });

    expect(
      await screen.findByRole('heading', {
        level: 1,
        name: /o especialista certo.*confirmado na hora/i,
      }),
    ).toBeTruthy();

    const proposta = await screen.findByText(
      /conecta você a profissionais de saúde verificados/i,
    );
    expect(proposta).toBeTruthy();

    expect(
      await screen.findByRole('heading', { level: 2, name: 'Benefícios' }),
    ).toBeTruthy();
    expect(
      await screen.findByRole('heading', { level: 2, name: 'Funcionalidades' }),
    ).toBeTruthy();
  });

  it('Deve_Exibir_BenefíciosComoCartõesComTítulos_Quando_VisitanteAbrir_A_PáginaInicial', async () => {
    await render(Landing, { providers });

    const beneficios = await screen.findByRole('region', {
      name: 'Benefícios',
    });
    const titulos = Array.from(
      beneficios.querySelectorAll('h3'),
    ).map((titulo) => titulo.textContent?.trim());

    expect(titulos).toEqual(
      expect.arrayContaining([
        'O profissional certo',
        'Horário confirmado na hora',
        'Sem conflito de horário',
      ]),
    );
  });

  it('Deve_NaoMencionar_PagamentoProntuarioOExames_Quando_VisitanteLer_A_PáginaInicial', async () => {
    const { fixture } = await render(Landing, { providers });

    const conteudo = fixture.nativeElement.textContent ?? '';

    expect(conteudo).not.toMatch(/pagamento|pagar|prontuário|exames?\b/i);
  });

  // Redesign HU-001 (diretriz do produto): o cadastro tem UM único CTA na
  // landing, no cabeçalho fixo; proibido repetir "criar conta" nas seções.
  it('Deve_Exibir_UmÚnicoCtaDeCadastroNoCabeçalho_Quando_VisitanteAbrir_A_PáginaInicial', async () => {
    const { fixture } = await render(Landing, { providers });

    const cabecalho = await screen.findByRole('banner');
    const ctasCadastro = await screen.findAllByRole('link', {
      name: /criar conta/i,
    });

    expect(ctasCadastro).toHaveLength(1);
    expect(cabecalho.contains(ctasCadastro[0])).toBe(true);

    // A diretriz proíbe repetir a chamada de cadastro nas seções — inclusive
    // âncoras inativas que apontam para /cadastro (hero e faixa final).
    const ancorasParaCadastro = fixture.nativeElement.querySelectorAll(
      'a[href="/cadastro"], a[routerlink="/cadastro"]',
    );
    expect(ancorasParaCadastro).toHaveLength(1);
  });

  // HU-001 CA4 — passo a passo resumido do agendamento (fluxo do paciente).
  it('Deve_Exibir_PassoAPassoDoAgendamentoEmOrdem_Quando_VisitanteConsultar_SeçãoComoFunciona', async () => {
    await render(Landing, { providers });

    const comoFunciona = await screen.findByRole('region', {
      name: 'Como funciona',
    });
    // `ol > li` (e não `li` solto): a região não pode passar a validar qualquer
    // lista futura; a numeração decorativa é `aria-hidden` e não quebra o assert.
    const passos = Array.from(comoFunciona.querySelectorAll('ol > li')).map(
      (passo) => (passo.textContent ?? '').replace(/\s+/g, ' ').trim(),
    );

    expect(passos).toHaveLength(3);
    expect(passos[0]).toContain(
      'Busque o profissional pela especialidade e cidade ou região.',
    );
    expect(passos[1]).toContain('Escolha um horário livre na agenda dele.');
    expect(passos[2]).toContain('O horário é confirmado na hora do agendamento.');
  });
});
