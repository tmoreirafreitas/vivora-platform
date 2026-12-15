import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { EditarMeuPerfil } from './editar-meu-perfil';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-004 AC1/AC4/AC5 — a tela de edição do perfil do profissional: carrega o perfil do
// dono (especialidades, local, situação de publicação), salva pela mesma régua do
// servidor, mostra a prévia do que o paciente vê e deixa o erro da borda no seu campo.

const CARDIOLOGIA_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa6';
const PEDIATRIA_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa7';
const PROFISSIONAL_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa8';

const SESSAO_PROFISSIONAL: SessaoEmitida = {
  accessToken: 'jwt-de-acesso',
  tokenType: 'Bearer',
  expiresIn: 900,
  usuario: {
    id: PROFISSIONAL_ID,
    nome: 'Dra. Ana Souza',
    email: 'ana@exemplo.com',
    papel: 'profissional',
  },
};

const SESSAO_PACIENTE: SessaoEmitida = {
  ...SESSAO_PROFISSIONAL,
  usuario: { ...SESSAO_PROFISSIONAL.usuario, papel: 'paciente' },
};

const MEU_PERFIL = {
  nome: 'Dra. Ana Souza',
  statusCredenciamento: 'pending',
  perfilCompleto: true,
  publicado: false,
  especialidades: [
    { id: CARDIOLOGIA_ID, codigo: 'cardiology', nome: 'Cardiologia' },
  ],
  local: {
    endereco: 'Rua das Flores, 100',
    cidade: 'Campo Grande',
    regiao: 'Centro',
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

describe('EditarMeuPerfil', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  beforeEach(async () => {
    await render(EditarMeuPerfil, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    sessao = TestBed.inject(SessionService);
    // A casca (AppShell) ancora o arranque no app real; sozinha, a tela não
    // dispara renovação — os testes assumem a sessão via adoptSession.
  });

  afterEach(() => httpMock.verify());

  async function entrarComoProfissional(): Promise<void> {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();
    httpMock.expectOne(SessionPaths.meuPerfil).flush(MEU_PERFIL);
    httpMock
      .expectOne(`${SessionPaths.especialidades}?pagina=1&tamanhoPagina=100`)
      .flush(CATALOGO);
    await assentar();
  }

  it('Deve_PreencherFormularioEPrevia_QuandoMeuPerfilCarrega', async () => {
    await entrarComoProfissional();

    const cidade = (await screen.findByLabelText('Cidade')) as HTMLInputElement;
    expect(cidade.value).toBe('Campo Grande');
    const cardiologia = screen.getByLabelText('Cardiologia') as HTMLInputElement;
    expect(cardiologia.checked).toBe(true);
    expect(
      screen.getByText(/perfil completo.*aparecerá na busca assim que o cadastro for aprovado/i),
    ).toBeTruthy();
    expect(screen.getByText(/campo grande · centro/i)).toBeTruthy();
  });

  it('Deve_SalvarPerfil_QuandoFormularioValido', async () => {
    await entrarComoProfissional();
    fireEvent.input(screen.getByLabelText('Cidade'), {
      target: { value: 'Dourados' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Salvar perfil' }));
    await assentar();

    const requisicao = httpMock.expectOne(SessionPaths.meuPerfil);
    expect(requisicao.request.method).toBe('PUT');
    expect(requisicao.request.body).toEqual({
      especialidades: [CARDIOLOGIA_ID],
      cidade: 'Dourados',
      regiao: 'Centro',
      endereco: 'Rua das Flores, 100',
    });
    requisicao.flush({ ...MEU_PERFIL, local: { ...MEU_PERFIL.local, cidade: 'Dourados' } });
    await assentar();

    expect(await screen.findByText(/perfil salvo/i)).toBeTruthy();
    expect(screen.getByText(/dourados · centro/i)).toBeTruthy();
  });

  it('Deve_MostrarErroDeCidade_QuandoSalvarSemCidade', async () => {
    await entrarComoProfissional();
    fireEvent.input(screen.getByLabelText('Cidade'), { target: { value: '   ' } });
    fireEvent.click(screen.getByRole('button', { name: 'Salvar perfil' }));
    await assentar();

    expect(await screen.findByText(/informe a cidade/i)).toBeTruthy();
    // Nenhum PUT saiu — o verify do afterEach cobra as requisições pendentes.
  });

  it('Deve_MapearEspecialidadeInvalida_QuandoServidorRecusarSelecao', async () => {
    await entrarComoProfissional();
    fireEvent.click(screen.getByRole('button', { name: 'Salvar perfil' }));
    await assentar();

    httpMock.expectOne(SessionPaths.meuPerfil).flush(
      {
        type: 'especialidade-invalida',
        title: 'Regra de negócio',
        status: 422,
        detail: 'Uma ou mais especialidades selecionadas não estão disponíveis.',
        errors: [
          {
            code: 'especialidade-invalida',
            message:
              'Uma ou mais especialidades selecionadas não estão disponíveis. Atualize a lista e tente novamente.',
            field: 'especialidades',
          },
        ],
      },
      { status: 422, statusText: 'Unprocessable Entity' },
    );
    await assentar();

    expect(
      await screen.findByText(/não estão disponíveis\. atualize a lista/i),
    ).toBeTruthy();
  });

  it('Deve_AtualizarPrevia_QuandoFormularioMuda', async () => {
    await entrarComoProfissional();

    fireEvent.click(screen.getByLabelText('Pediatria'));
    fireEvent.input(screen.getByLabelText('Cidade'), {
      target: { value: 'Dourados' },
    });
    await assentar();

    // Prévia reflete o formulário antes de salvar: nome aparece no cartão além do checkbox.
    expect(screen.getAllByText('Pediatria').length).toBeGreaterThanOrEqual(2);
    expect(await screen.findByText(/dourados · centro/i)).toBeTruthy();
  });

  it('Deve_PermitirNovaTentativa_QuandoCarregamentoDoPerfilFalhar', async () => {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();

    httpMock.expectOne(SessionPaths.meuPerfil).error(new ProgressEvent('error'));
    await assentar();
    expect(
      await screen.findByText(/não foi possível carregar seu perfil/i),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await assentar();
    httpMock.expectOne(SessionPaths.meuPerfil).flush(MEU_PERFIL);
    httpMock
      .expectOne(`${SessionPaths.especialidades}?pagina=1&tamanhoPagina=100`)
      .flush(CATALOGO);
    await assentar();

    const cidade = (await screen.findByLabelText('Cidade')) as HTMLInputElement;
    expect(cidade.value).toBe('Campo Grande');
  });

  it('Deve_PermitirNovaTentativa_QuandoCatalogoFalhar', async () => {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();
    httpMock.expectOne(SessionPaths.meuPerfil).flush(MEU_PERFIL);
    await assentar();

    httpMock
      .expectOne(`${SessionPaths.especialidades}?pagina=1&tamanhoPagina=100`)
      .error(new ProgressEvent('error'));
    await assentar();
    expect(
      await screen.findByText(/não foi possível carregar as especialidades/i),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await assentar();
    httpMock
      .expectOne(`${SessionPaths.especialidades}?pagina=1&tamanhoPagina=100`)
      .flush(CATALOGO);
    await assentar();

    expect(await screen.findByLabelText('Cardiologia')).toBeTruthy();
  });

  it('Deve_MostrarIndisponivelAoSalvar_QuandoConexaoFalhar', async () => {
    await entrarComoProfissional();
    fireEvent.click(screen.getByRole('button', { name: 'Salvar perfil' }));
    await assentar();

    httpMock.expectOne(SessionPaths.meuPerfil).error(new ProgressEvent('error'));
    await assentar();

    expect(
      await screen.findByText(/não foi possível salvar seu perfil/i),
    ).toBeTruthy();
  });

  it('Deve_MostrarPreviaVazia_QuandoFormularioSemEspecialidadeECidade', async () => {
    await entrarComoProfissional();

    fireEvent.click(screen.getByLabelText('Cardiologia'));
    fireEvent.input(screen.getByLabelText('Cidade'), { target: { value: '' } });
    await assentar();

    expect(screen.getByText('Nenhuma especialidade informada.')).toBeTruthy();
    expect(screen.getByText('Local ainda não informado.')).toBeTruthy();
  });

  it('Deve_MostrarAvisoDeArea_QuandoPapelForPaciente', async () => {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();

    expect(await screen.findByText(/área do profissional/i)).toBeTruthy();
    expect(screen.getByRole('link', { name: /voltar para minha conta/i })).toBeTruthy();
    // Nenhuma leitura de perfil sai para paciente (o verify do afterEach cobra).
  });
});
