import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { MeuProntuario } from './meu-prontuario';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-015 AC2 — o prontuário do próprio paciente: registros e pedidos de exames de todos os
// profissionais, do mais recente ao mais antigo, com autor e data, agrupados por mês; o pedido
// vinculado indica o atendimento de origem. Conta que não é de paciente vê o aviso da área.

const PACIENTE_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa9';

const SESSAO_PACIENTE: SessaoEmitida = {
  accessToken: 'jwt-de-acesso',
  tokenType: 'Bearer',
  expiresIn: 900,
  usuario: { id: PACIENTE_ID, nome: 'Paciente Teste', email: 'p@exemplo.com', papel: 'paciente' },
};

const SESSAO_PROFISSIONAL: SessaoEmitida = {
  ...SESSAO_PACIENTE,
  usuario: { ...SESSAO_PACIENTE.usuario, papel: 'profissional' },
};

const PEDIDO_VINCULADO = {
  tipo: 'pedido-exames',
  id: '3fa85f64-5717-4562-b3fc-2c963f66ad02',
  autorId: '3fa85f64-5717-4562-b3fc-2c963f66afa7',
  autorNome: 'Dr. Breno Lima',
  consultaId: '3fa85f64-5717-4562-b3fc-2c963f66afc2',
  consultaInicio: '2026-12-07T15:00:00Z',
  consultaFim: '2026-12-07T15:30:00Z',
  conteudo: null,
  exames: 'Hemograma completo.',
  instrucoes: 'Jejum de 8 horas.',
  criadoEm: '2026-12-07T16:00:00Z',
  atualizadoEm: '2026-12-08T10:00:00Z',
};

const REGISTRO_NOVEMBRO = {
  tipo: 'registro',
  id: '3fa85f64-5717-4562-b3fc-2c963f66ad01',
  autorId: '3fa85f64-5717-4562-b3fc-2c963f66afa6',
  autorNome: 'Dra. Ana Souza',
  consultaId: '3fa85f64-5717-4562-b3fc-2c963f66afc1',
  consultaInicio: '2026-11-16T15:00:00Z',
  consultaFim: '2026-11-16T15:30:00Z',
  conteudo: 'Pressão controlada.',
  exames: null,
  instrucoes: null,
  criadoEm: '2026-11-16T16:00:00Z',
  atualizadoEm: '2026-11-16T16:00:00Z',
};

const PEDIDO_AVULSO = {
  ...PEDIDO_VINCULADO,
  id: '3fa85f64-5717-4562-b3fc-2c963f66ad03',
  consultaId: null,
  consultaInicio: null,
  consultaFim: null,
  exames: 'Raio X de tórax.',
  instrucoes: null,
  criadoEm: '2026-11-10T16:00:00Z',
  atualizadoEm: '2026-11-10T16:00:00Z',
};

function pagina(itens: unknown[], temProximaPagina = false, numero = 1) {
  return {
    pacienteId: PACIENTE_ID,
    pacienteNome: 'Paciente Teste',
    itens,
    pagina: numero,
    tamanhoPagina: 10,
    totalRegistros: temProximaPagina ? 11 : itens.length,
    totalPaginas: temProximaPagina ? 2 : 1,
    temProximaPagina,
    temPaginaAnterior: numero > 1,
  };
}

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('MeuProntuario', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  const url = (numero: number) => `${SessionPaths.meuProntuario}?pagina=${numero}&tamanhoPagina=10`;

  beforeEach(async () => {
    await render(MeuProntuario, {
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
      .flush({ type: 'sessao-invalida', status: 401 }, { status: 401, statusText: 'Unauthorized' });
    await assentar();
  });

  afterEach(() => httpMock.verify());

  async function entrarComoPaciente(): Promise<void> {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();
  }

  it('Deve_MostrarRegistrosEPedidosComAutor_QuandoPacienteAbreOProntuario', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([PEDIDO_VINCULADO, REGISTRO_NOVEMBRO, PEDIDO_AVULSO]));
    await assentar();

    expect(await screen.findByText('Hemograma completo.')).toBeTruthy();
    expect(screen.getByText('Pressão controlada.')).toBeTruthy();
    expect(screen.getByText('Raio X de tórax.')).toBeTruthy();
    expect(screen.getAllByRole('heading', { name: 'Pedido de exames' })).toHaveLength(2);
    expect(screen.getByRole('heading', { name: 'Registro do atendimento' })).toBeTruthy();
    expect(screen.getAllByText(/Dr\. Breno Lima/)).toHaveLength(2);
    expect(screen.getByText(/Dra\. Ana Souza/)).toBeTruthy();
  });

  it('Deve_AgruparPorMes_QuandoItensSaoDeMesesDiferentes', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([PEDIDO_VINCULADO, REGISTRO_NOVEMBRO, PEDIDO_AVULSO]));
    await assentar();

    const meses = await screen.findAllByRole('heading', { level: 2 });
    expect(meses.map((mes) => mes.textContent?.trim())).toEqual([
      'Dezembro de 2026',
      'Novembro de 2026',
    ]);
  });

  it('Deve_MostrarPreparoEAtendimentoDeOrigem_QuandoPedidoVinculadoTemInstrucoes', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([PEDIDO_VINCULADO]));
    await assentar();

    expect(await screen.findByText('Como se preparar')).toBeTruthy();
    expect(screen.getByText('Jejum de 8 horas.')).toBeTruthy();
    expect(screen.getByText(/pedido no atendimento de/i)).toBeTruthy();
    expect(screen.getByText(/atualizado em/i)).toBeTruthy();
  });

  it('Deve_CarregarRegistrosAnteriores_QuandoPacientePedeMais', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([PEDIDO_VINCULADO], true));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /mostrar registros anteriores/i }));
    httpMock.expectOne(url(2)).flush(pagina([REGISTRO_NOVEMBRO], false, 2));
    await assentar();

    expect(screen.getByText('Pressão controlada.')).toBeTruthy();
    expect(screen.queryByRole('button', { name: /mostrar registros anteriores/i })).toBeNull();
  });

  it('Deve_ExplicarProntuarioVazio_QuandoNadaFoiRegistrado', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).flush(pagina([]));
    await assentar();

    expect(await screen.findByText(/seu prontuário ainda está vazio/i)).toBeTruthy();
  });

  it('Deve_PermitirNovaTentativa_QuandoCargaFalhar', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(url(1)).error(new ProgressEvent('error'));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /tentar novamente/i }));
    httpMock.expectOne(url(1)).flush(pagina([REGISTRO_NOVEMBRO]));
    await assentar();

    expect(await screen.findByText('Pressão controlada.')).toBeTruthy();
  });

  it('Deve_MostrarAvisoDaArea_QuandoContaNaoEDePaciente', async () => {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();

    expect(await screen.findByText(/área do paciente/i)).toBeTruthy();
    httpMock.expectNone((req) => req.url.startsWith(SessionPaths.meuProntuario));
  });
});
