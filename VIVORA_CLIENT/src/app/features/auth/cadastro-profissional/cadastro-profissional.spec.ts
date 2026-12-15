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
import { CadastroProfissional } from './cadastro-profissional';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-003 AC1–AC3 — cadastro de profissional: dados pessoais + conselho + especialidades
// do catálogo criam a conta pendente e a sessão chega no corpo (entrada imediata);
// incompleto não envia; e-mail em uso orienta para entrar; a especialidade recusada pelo
// servidor aparece marcada no grupo.

const CARDIOLOGIA_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa6';
const PEDIATRIA_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa7';

const SESSAO: SessaoEmitida = {
  accessToken: 'jwt-de-acesso',
  tokenType: 'Bearer',
  expiresIn: 900,
  usuario: {
    id: '3fa85f64-5717-4562-b3fc-2c963f66afa8',
    nome: 'Dra. Ana Souza',
    email: 'ana@exemplo.com',
    papel: 'profissional',
  },
};

const CATALOGO = {
  itens: [
    { id: CARDIOLOGIA_ID, codigo: 'cardiology', nome: 'Cardiologia' },
    { id: PEDIATRIA_ID, codigo: 'pediatrics', nome: 'Pediatria' },
  ],
  pagina: 1,
  tamanhoPagina: 100,
  totalRegistros: 2,
  totalPaginas: 1,
  temProximaPagina: false,
  temPaginaAnterior: false,
};

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

async function atenderCatalogo(httpMock: HttpTestingController): Promise<void> {
  httpMock
    .expectOne(`${SessionPaths.especialidades}?pagina=1&tamanhoPagina=100`)
    .flush(CATALOGO);
  await assentar();
}

function preencherDadosPessoaisEConselho(): void {
  fireEvent.input(screen.getByLabelText('Nome completo'), {
    target: { value: 'Dra. Ana Souza' },
  });
  fireEvent.input(screen.getByLabelText('E-mail'), {
    target: { value: 'ana@exemplo.com' },
  });
  fireEvent.input(screen.getByLabelText('Senha'), {
    target: { value: 'senha-forte-123' },
  });
  fireEvent.input(screen.getByLabelText('Nome do conselho'), {
    target: { value: 'CRM' },
  });
  fireEvent.input(screen.getByLabelText('Registro no conselho'), {
    target: { value: '123456-MS' },
  });
}

async function enviarFormulario(): Promise<void> {
  fireEvent.click(screen.getByRole('button', { name: 'Criar minha conta' }));
  await assentar();
}

describe('CadastroProfissional', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;
  let navegar: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    await render(CadastroProfissional, {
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

  it('Deve_MostrarCarregandoEspecialidades_Quando_CatalogoAindaNaoRespondeu', async () => {
    expect(await screen.findByText(/carregando especialidades/i)).toBeTruthy();

    await atenderCatalogo(httpMock);
  });

  it('Deve_MostrarErroDeCatalogo_Quando_CarregamentoFalhar', async () => {
    httpMock
      .expectOne(`${SessionPaths.especialidades}?pagina=1&tamanhoPagina=100`)
      .flush(
        { type: 'erro-tecnico', status: 500 },
        { status: 500, statusText: 'Internal Server Error' },
      );
    await assentar();

    expect(
      await screen.findByText(/não foi possível carregar as especialidades/i),
    ).toBeTruthy();

    // A nova tentativa recarrega o catálogo e a escolha volta a existir.
    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await atenderCatalogo(httpMock);
    expect(await screen.findByLabelText('Cardiologia')).toBeTruthy();
  });

  it('Deve_CarregarTodasAsPaginasDoCatalogo_Quando_HouverProximaPagina', async () => {
    httpMock
      .expectOne(`${SessionPaths.especialidades}?pagina=1&tamanhoPagina=100`)
      .flush({
        ...CATALOGO,
        itens: [CATALOGO.itens[0]],
        totalRegistros: 2,
        totalPaginas: 2,
        temProximaPagina: true,
      });
    await assentar();

    httpMock
      .expectOne(`${SessionPaths.especialidades}?pagina=2&tamanhoPagina=100`)
      .flush({
        ...CATALOGO,
        itens: [CATALOGO.itens[1]],
        pagina: 2,
        temPaginaAnterior: true,
      });
    await assentar();

    // Nenhuma especialidade some em silêncio quando o catálogo passa de uma página.
    expect(await screen.findByLabelText('Cardiologia')).toBeTruthy();
    expect(screen.getByLabelText('Pediatria')).toBeTruthy();
  });

  it('Deve_CriarContaPendenteEEntrarNaPlataforma_Quando_FormularioValidoForEnviado', async () => {
    await atenderCatalogo(httpMock);

    preencherDadosPessoaisEConselho();
    fireEvent.click(screen.getByLabelText('Cardiologia'));
    fireEvent.click(screen.getByLabelText('Pediatria'));
    await enviarFormulario();

    const requisicao = httpMock.expectOne(SessionPaths.cadastroProfissional);
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.body).toEqual({
      nome: 'Dra. Ana Souza',
      email: 'ana@exemplo.com',
      senha: 'senha-forte-123',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      especialidades: [CARDIOLOGIA_ID, PEDIATRIA_ID],
    });
    requisicao.flush(SESSAO);
    await assentar();

    expect(sessao.state()).toBe('authenticated');
    expect(sessao.user()?.papel).toBe('profissional');
    expect(navegar).toHaveBeenCalledWith(['/minha-conta']);
  });

  it('Deve_RejeitarEnvioSemEspecialidade_Quando_NenhumaForSelecionada', async () => {
    await atenderCatalogo(httpMock);
    preencherDadosPessoaisEConselho();

    await enviarFormulario();

    expect(
      await screen.findByText(/selecione ao menos uma especialidade/i),
    ).toBeTruthy();
    httpMock.verify(); // nenhuma requisição de cadastro deve ter saído
  });

  it('Deve_RejeitarEnvioSemConselho_Quando_NomeDoConselhoEstiverVazio', async () => {
    await atenderCatalogo(httpMock);
    preencherDadosPessoaisEConselho();
    fireEvent.input(screen.getByLabelText('Nome do conselho'), {
      target: { value: '   ' },
    });
    fireEvent.click(screen.getByLabelText('Cardiologia'));

    await enviarFormulario();

    expect(
      await screen.findByText(/informe o nome do conselho/i),
    ).toBeTruthy();
    httpMock.verify();
  });

  it('Deve_OrientarAEntrar_Quando_EmailJaEstaEmUso', async () => {
    await atenderCatalogo(httpMock);
    preencherDadosPessoaisEConselho();
    fireEvent.click(screen.getByLabelText('Cardiologia'));
    await enviarFormulario();

    const requisicao = httpMock.expectOne(SessionPaths.cadastroProfissional);
    requisicao.flush(
      {
        type: 'email-duplicado',
        title: 'Conflito',
        status: 409,
        detail: 'Este e-mail já está em uso. Tente entrar ou recuperar o acesso.',
        errors: [
          {
            code: 'email-duplicado',
            message: 'Este e-mail já está em uso.',
            field: 'email',
          },
        ],
      },
      { status: 409, statusText: 'Conflict' },
    );
    await assentar();

    expect(
      await screen.findByRole('link', { name: /entrar na conta existente/i }),
    ).toBeTruthy();
  });

  it('Deve_MarcarEspecialidades_Quando_O_ServidorDevolver_EspecialidadeInvalida', async () => {
    await atenderCatalogo(httpMock);
    preencherDadosPessoaisEConselho();
    fireEvent.click(screen.getByLabelText('Cardiologia'));
    await enviarFormulario();

    const requisicao = httpMock.expectOne(SessionPaths.cadastroProfissional);
    requisicao.flush(
      {
        type: 'especialidade-invalida',
        title: 'Regra de negócio',
        status: 422,
        detail:
          'Uma ou mais especialidades selecionadas não estão disponíveis. Atualize a lista e tente novamente.',
        errors: [
          {
            code: 'especialidade-invalida',
            message:
              'Uma ou mais especialidades selecionadas não estão disponíveis.',
            field: 'especialidades',
          },
        ],
      },
      { status: 422, statusText: 'Unprocessable Entity' },
    );
    await assentar();

    expect(
      await screen.findByText(
        'Uma ou mais especialidades selecionadas não estão disponíveis.',
      ),
    ).toBeTruthy();
  });
});
