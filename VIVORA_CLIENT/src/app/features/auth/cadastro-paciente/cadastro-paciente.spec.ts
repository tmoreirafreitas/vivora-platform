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
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { vi } from 'vitest';
import { CadastroPaciente } from './cadastro-paciente';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-002 AC1/AC2 — cadastro de paciente: nome/e-mail/senha criam a conta e a
// sessão chega no corpo (entrada imediata); e-mail em uso orienta para entrar;
// erros ProblemDetails viram estados de tela (ADR-0008 item 9).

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

function preencher(nome: string, email: string, senha: string): void {
  fireEvent.input(screen.getByLabelText('Nome completo'), {
    target: { value: nome },
  });
  fireEvent.input(screen.getByLabelText('E-mail'), { target: { value: email } });
  fireEvent.input(screen.getByLabelText('Senha'), { target: { value: senha } });
}

async function enviarFormulario(): Promise<void> {
  fireEvent.click(screen.getByRole('button', { name: 'Criar minha conta' }));
  await assentar();
}

// A aplicação é zoneless: um macrotask dá ao agendador a chance de refletir os
// signals no DOM antes das asserções.
function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('CadastroPaciente', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;
  let navegar: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    await render(CadastroPaciente, {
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

  it('Deve_CriarContaEEntrarNaPlataforma_Quando_FormularioValidoFor_Enviado', async () => {
    preencher('Helena Vilela', 'helena@exemplo.com', 'senha-forte-123');
    await enviarFormulario();

    const requisicao = httpMock.expectOne(SessionPaths.cadastroPaciente);
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.body).toEqual({
      nome: 'Helena Vilela',
      email: 'helena@exemplo.com',
      senha: 'senha-forte-123',
    });
    requisicao.flush(SESSAO);
    await assentar();

    expect(sessao.state()).toBe('authenticated');
    expect(navegar).toHaveBeenCalledWith(['/minha-conta']);
  });

  it('Deve_MostrarBotaoOcupado_Quando_A_ContaEsta_SendoCriada', async () => {
    preencher('Helena Vilela', 'helena@exemplo.com', 'senha-forte-123');
    await enviarFormulario();
    httpMock.expectOne(SessionPaths.cadastroPaciente);

    const botao = screen.getByRole('button', { name: /criando/i });    expect(botao).toBeTruthy();
    expect((botao as HTMLButtonElement).disabled).toBe(true);
    expect(botao.getAttribute('aria-busy')).toBe('true');

    // Drena a requisição pendente com sucesso (não viola o verify()).
    httpMock
      .match(SessionPaths.cadastroPaciente)
      .forEach((r) => r.flush(SESSAO));
  });

  it('Deve_OrientarAEntrar_Quando_EmailJaEsta_EmUso', async () => {
    preencher('Helena Vilela', 'helena@exemplo.com', 'senha-forte-123');
    await enviarFormulario();

    const requisicao = httpMock.expectOne(SessionPaths.cadastroPaciente);
    requisicao.flush(
      {
        type: 'email-duplicado',
        title: 'Conflito',
        status: 409,
        detail: 'Este e-mail já está em uso. Tente entrar ou recuperar o acesso.',
        errors: [{ code: 'email-duplicado', message: 'Este e-mail já está em uso.', field: 'email' }],
      },
      { status: 409, statusText: 'Conflict' },
    );
    await assentar();

    expect(
      await screen.findByText(/tente entrar ou recuperar o acesso/i),
    ).toBeTruthy();
    expect(
      await screen.findByRole('link', { name: /entrar na conta existente/i }),
    ).toBeTruthy();
  });

  it('Deve_MarcarOCampoRelacionado_Quando_O_ServidorDevolver_ErroDeCampo', async () => {
    preencher('Helena Vilela', 'helena@exemplo.com', 'senha-forte-123');
    await enviarFormulario();

    const requisicao = httpMock.expectOne(SessionPaths.cadastroPaciente);
    requisicao.flush(
      {
        type: 'validacao-invalida',
        title: 'Dados inválidos',
        status: 422,
        detail: 'Um ou mais campos precisam de correção.',
        errors: [
          { code: 'email-invalido', message: 'Informe um e-mail válido.', field: 'Email' },
        ],
      },
      { status: 422, statusText: 'Unprocessable Entity' },
    );
    await assentar();

    expect(
      await screen.findByText('Informe um e-mail válido.'),
    ).toBeTruthy();
    expect(
      (screen.getByLabelText('E-mail') as HTMLInputElement).getAttribute('aria-invalid'),
    ).toBe('true');
  });

  it('Deve_DestacarCamposVaziosSemChamaraApi_Quando_EnviarFormulario_Vazio', async () => {
    await enviarFormulario();

    expect(
      (await screen.findByLabelText('Nome completo') as HTMLInputElement).getAttribute('aria-invalid'),
    ).toBe('true');
    httpMock.verify(); // nenhuma requisição deve ter saído
  });
});

// HU-008 AC4 — quem chega ao cadastro vindo de um horário volta à página do profissional
// ao criar a conta (a sessão já chega no corpo); sem retorno válido, cai na área padrão.
describe('CadastroPaciente com retorno do agendamento', () => {
  it('Deve_VoltarParaPaginaDoProfissional_QuandoCadastroVierDoAgendamento', async () => {
    const retorno = '/profissionais/3fa85f64-5717-4562-b3fc-2c963f66afa6';
    await render(CadastroPaciente, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: { queryParamMap: convertToParamMap({ returnUrl: retorno }) },
          },
        },
      ],
    });
    const httpMock = TestBed.inject(HttpTestingController);
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate');

    preencher('Helena Vilela', 'helena@exemplo.com', 'senha-forte-123');
    await enviarFormulario();
    httpMock.expectOne(SessionPaths.cadastroPaciente).flush(SESSAO);
    await assentar();

    expect(navegar).toHaveBeenCalledWith([retorno]);
    httpMock.verify();
  });
});
