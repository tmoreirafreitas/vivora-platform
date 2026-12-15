import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { RedefinirAcesso } from './redefinir-acesso';
import { SESSION_BRIDGE, SessionBridge } from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';

// HU-002 AC5 — redefinição: o token chega pela ROTA (SEG-L06/T03 — nunca em
// query-string); token inválido orienta a pedir novo link; sucesso aponta para
// o acesso. Campos do contrato: e-mail, token (rota), senha.

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

const TOKEN = 'token-de-recuperacao-xyz';

// Zoneless: um macrotask permite ao agendador refletir os signals no DOM.
function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('RedefinirAcesso', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await render(RedefinirAcesso, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: { paramMap: new Map([['token', TOKEN]]) },
          },
        },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  async function enviar(email: string, senha: string): Promise<void> {
    fireEvent.input(screen.getByLabelText('E-mail'), {
      target: { value: email },
    });
    fireEvent.input(screen.getByLabelText('Nova senha'), {
      target: { value: senha },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Salvar nova senha' }));
    await assentar();
  }

  it('Deve_RedefinirSenhaComOTokenDaRota_Quando_OsDadosForem_Aceitos', async () => {
    await enviar('helena@exemplo.com', 'nova-senha-forte-123');

    const requisicao = httpMock.expectOne(SessionPaths.reset);
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.body).toEqual({
      email: 'helena@exemplo.com',
      token: TOKEN,
      senha: 'nova-senha-forte-123',
    });
    requisicao.flush('', { status: 204, statusText: 'No Content' });
    await assentar();

    expect(await screen.findByText(/nova senha definida/i)).toBeTruthy();
    expect(
      await screen.findByRole('link', { name: /entrar no vivora/i }),
    ).toBeTruthy();
  });

  it('Deve_OferecerNovoLink_Quando_O_TokenFor_InvalidoOuExpirado', async () => {
    await enviar('helena@exemplo.com', 'nova-senha-forte-123');

    httpMock
      .expectOne(SessionPaths.reset)
      .flush(
        {
          type: 'token-invalido',
          title: 'Link inválido',
          status: 422,
          detail: 'Link de recuperação inválido ou expirado. Solicite um novo.',
        },
        { status: 422, statusText: 'Unprocessable Entity' },
      );
    await assentar();

    expect(
      await screen.findByText(/inválido ou expirado/i),
    ).toBeTruthy();
    expect(
      await screen.findByRole('link', { name: /solicitar novo link/i }),
    ).toBeTruthy();
  });

  it('Deve_MarcarOCampoDeSenha_Quando_A_SenhaFor_Igual_A_Atual', async () => {
    await enviar('helena@exemplo.com', 'mesma-senha-anterior');

    httpMock
      .expectOne(SessionPaths.reset)
      .flush(
        {
          type: 'validacao-invalida',
          title: 'Dados inválidos',
          status: 422,
          detail: 'Um ou mais campos precisam de correção.',
          errors: [
            {
              code: 'senha-igual-atual',
              message: 'A nova senha deve ser diferente da atual.',
              field: 'Senha',
            },
          ],
        },
        { status: 422, statusText: 'Unprocessable Entity' },
      );
    await assentar();

    expect(
      await screen.findByText('A nova senha deve ser diferente da atual.'),
    ).toBeTruthy();
    expect(
      (screen.getByLabelText('Nova senha') as HTMLInputElement).getAttribute(
        'aria-invalid',
      ),
    ).toBe('true');
  });
});
