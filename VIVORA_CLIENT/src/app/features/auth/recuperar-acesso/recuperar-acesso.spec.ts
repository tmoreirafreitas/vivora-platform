import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { RecuperarAcesso } from './recuperar-acesso';
import { SESSION_BRIDGE, SessionBridge } from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';

// HU-002 AC5 — recuperação: a resposta é a mesma com conta ou sem conta
// (SEG-A11, sem enumeração); o e-mail chega pelo outbox/worker da Fase 4.

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

// Zoneless: um macrotask permite ao agendador refletir os signals no DOM.
function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('RecuperarAcesso', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await render(RecuperarAcesso, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('Deve_ConfirmarEnvioSemRevelarSeContaExiste_Quando_EmailFor_Enviado', async () => {
    fireEvent.input(screen.getByLabelText('E-mail'), {
      target: { value: 'desconhecido@exemplo.com' },
    });
    fireEvent.click(
      screen.getByRole('button', { name: 'Enviar link de redefinição' }),
    );
    await assentar();

    const requisicao = httpMock.expectOne(SessionPaths.recovery);
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.body).toEqual({
      email: 'desconhecido@exemplo.com',
    });
    requisicao.flush('', { status: 202, statusText: 'Accepted' });
    await assentar();

    expect(
      await screen.findByText(/se este e-mail tiver uma conta/i),
    ).toBeTruthy();
    expect(
      await screen.findByRole('link', { name: /entrar no vivora/i }),
    ).toBeTruthy();
  });

  it('Deve_AvisarSemEnumerarConta_Quando_O_EnvioFalhar_Por_Indisponibilidade', async () => {
    fireEvent.input(screen.getByLabelText('E-mail'), {
      target: { value: 'helena@exemplo.com' },
    });
    fireEvent.click(
      screen.getByRole('button', { name: 'Enviar link de redefinição' }),
    );
    await assentar();

    httpMock
      .expectOne(SessionPaths.recovery)
      .flush(
        { type: 'falha-tecnica', title: 'Erro', status: 500, detail: 'Tente novamente.' },
        { status: 500, statusText: 'Server Error' },
      );
    await assentar();

    expect(
      await screen.findByText(/tente novamente/i),
    ).toBeTruthy();
    expect(
      screen.queryByText(/se este e-mail tiver uma conta/i),
    ).toBeNull();
  });

  it('Deve_DestacarOCampoVazio_Quando_EnviarSem_Email', async () => {
    fireEvent.click(
      screen.getByRole('button', { name: 'Enviar link de redefinição' }),
    );
    await assentar();

    expect(
      (await screen.findByLabelText('E-mail') as HTMLInputElement).getAttribute(
        'aria-invalid',
      ),
    ).toBe('true');
    httpMock.verify();
  });
});
