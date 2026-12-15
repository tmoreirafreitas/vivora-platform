import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { MinhasConsultas } from './minhas-consultas';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-008 AC5 — a lista de próximas consultas do paciente: data, hora e profissional, paginada
// com "mostrar mais"; vazia aponta a busca; falha oferece nova tentativa. Conta que não é de
// paciente vê o aviso da área sem nenhuma chamada das próprias consultas.

const PACIENTE_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa9';
const PROFISSIONAL_1 = '3fa85f64-5717-4562-b3fc-2c963f66afa6';
const PROFISSIONAL_2 = '3fa85f64-5717-4562-b3fc-2c963f66afb2';

const SESSAO_PACIENTE: SessaoEmitida = {
  accessToken: 'jwt-de-acesso',
  tokenType: 'Bearer',
  expiresIn: 900,
  usuario: {
    id: PACIENTE_ID,
    nome: 'Paciente Teste',
    email: 'paciente@exemplo.com',
    papel: 'paciente',
  },
};

const SESSAO_PROFISSIONAL: SessaoEmitida = {
  ...SESSAO_PACIENTE,
  usuario: { ...SESSAO_PACIENTE.usuario, papel: 'profissional' },
};

const CONSULTA_1 = {
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc1',
  profissionalId: PROFISSIONAL_1,
  profissionalNome: 'Dra. Ana Souza',
  inicio: '2026-12-14T11:00:00Z',
  fim: '2026-12-14T11:30:00Z',
  status: 'scheduled',
};

const CONSULTA_2 = {
  ...CONSULTA_1,
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc2',
  profissionalId: PROFISSIONAL_2,
  profissionalNome: 'Dra. Beatriz Lima',
  inicio: '2026-12-15T14:00:00Z',
  fim: '2026-12-15T14:30:00Z',
};

function pagina(
  itens: typeof CONSULTA_1[],
  overrides: Partial<{ totalRegistros: number; totalPaginas: number; temProximaPagina: boolean }> = {},
) {
  return {
    itens,
    pagina: 1,
    tamanhoPagina: 10,
    totalRegistros: overrides.totalRegistros ?? itens.length,
    totalPaginas: overrides.totalPaginas ?? 1,
    temProximaPagina: overrides.temProximaPagina ?? false,
    temPaginaAnterior: false,
  };
}

/** Faixa de data/hora esperada na tela (Intl pt-BR, fuso local) — o instante absoluto exibido. */
function faixaEsperada(inicio: string, fim: string): string {
  const dia = new Intl.DateTimeFormat('pt-BR', {
    weekday: 'short',
    day: '2-digit',
    month: 'short',
  }).format(new Date(inicio));
  const horaInicio = new Intl.DateTimeFormat('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(new Date(inicio));
  const horaFim = new Intl.DateTimeFormat('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(new Date(fim));
  return `${dia} · ${horaInicio}–${horaFim}`;
}

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('MinhasConsultas', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  const urlPagina1 = `${SessionPaths.minhasConsultas}?pagina=1&tamanhoPagina=10`;
  const urlPagina2 = `${SessionPaths.minhasConsultas}?pagina=2&tamanhoPagina=10`;

  beforeEach(async () => {
    await render(MinhasConsultas, {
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
    await assentar();
  });

  afterEach(() => httpMock.verify());

  async function entrarComoPaciente(): Promise<void> {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();
  }

  it('Deve_ListarProximasConsultas_QuandoPacienteCarregar', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1, CONSULTA_2]));
    await assentar();

    expect(await screen.findByText('Dra. Ana Souza')).toBeTruthy();
    expect(screen.getByText('Dra. Beatriz Lima')).toBeTruthy();
    expect(screen.getByText(faixaEsperada(CONSULTA_1.inicio, CONSULTA_1.fim))).toBeTruthy();
    expect(screen.getAllByText('Agendada')).toHaveLength(2);
  });

  // HU-009 AC3: a consulta cancelada pelo profissional aparece na lista do paciente como cancelada.
  it('Deve_MostrarCancelada_QuandoConsultaDoPacienteEstiverCancelada', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(urlPagina1).flush(pagina([{ ...CONSULTA_1, status: 'cancelled' }]));
    await assentar();

    expect(await screen.findByText('Dra. Ana Souza')).toBeTruthy();
    expect(screen.getByText('Cancelada')).toBeTruthy();
    expect(screen.queryByText('Agendada')).toBeNull();
  });

  it('Deve_MostrarVazioComBusca_QuandoNenhumaConsultaEstiverAgendada', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(urlPagina1).flush(pagina([], { totalRegistros: 0 }));
    await assentar();

    expect(await screen.findByText(/ainda não tem consultas agendadas/i)).toBeTruthy();
    // O cabeçalho também tem "Buscar profissionais": o vazio aponta a busca ao menos uma vez.
    expect(screen.getAllByRole('link', { name: /buscar profissionais/i }).length)
      .toBeGreaterThanOrEqual(1);
  });

  it('Deve_PermitirNovaTentativa_QuandoCargaFalhar', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(urlPagina1).error(new ProgressEvent('error'));
    await assentar();

    expect(await screen.findByRole('alert')).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await assentar();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1]));
    await assentar();

    expect(await screen.findByText('Dra. Ana Souza')).toBeTruthy();
  });

  it('Deve_AnexarProximaPagina_QuandoMostrarMaisForClicado', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1], {
      totalRegistros: 2,
      totalPaginas: 2,
      temProximaPagina: true,
    }));
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /mostrar mais consultas/i }));
    await assentar();
    httpMock.expectOne(urlPagina2).flush({
      ...pagina([CONSULTA_2]),
      pagina: 2,
      temPaginaAnterior: true,
    });
    await assentar();

    expect(await screen.findByText('Dra. Beatriz Lima')).toBeTruthy();
    expect(screen.getAllByText('Agendada')).toHaveLength(2);
  });

  it('Deve_MostrarAvisoDaArea_QuandoContaNaoForDePaciente', async () => {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();

    expect(await screen.findByText(/consultas do paciente ficam na conta do paciente/i))
      .toBeTruthy();
    httpMock.expectNone(urlPagina1);
  });

  // ── HU-010: cancelar e remarcar na própria linha ───────────────────────────────

  const HORARIO_1 = { inicio: '2026-12-16T11:00:00Z', fim: '2026-12-16T11:30:00Z' };
  const HORARIO_2 = { inicio: '2026-12-16T12:00:00Z', fim: '2026-12-16T12:30:00Z' };

  function paginaLivres(itens: typeof HORARIO_1[]) {
    return {
      itens,
      pagina: 1,
      tamanhoPagina: 10,
      totalRegistros: itens.length,
      totalPaginas: 1,
      temProximaPagina: false,
      temPaginaAnterior: false,
    };
  }

  const urlLivres1 = `${SessionPaths.horariosLivres(PROFISSIONAL_1)}?pagina=1&tamanhoPagina=10`;

  async function listarUmaAgendada(): Promise<void> {
    await entrarComoPaciente();
    httpMock.expectOne(urlPagina1).flush(pagina([CONSULTA_1]));
    await assentar();
  }

  it('Deve_MostrarAcoesDeCancelarERemarcar_QuandoConsultaEstiverAgendada', async () => {
    await entrarComoPaciente();
    httpMock
      .expectOne(urlPagina1)
      .flush(pagina([CONSULTA_1, { ...CONSULTA_2, status: 'cancelled' }]));
    await assentar();

    expect(await screen.findByRole('button', { name: /cancelar consulta com Dra. Ana Souza/i }))
      .toBeTruthy();
    expect(screen.getByRole('button', { name: /remarcar consulta com Dra. Ana Souza/i }))
      .toBeTruthy();
    expect(screen.queryByRole('button', { name: /cancelar consulta com Dra. Beatriz Lima/i }))
      .toBeNull();
    expect(screen.queryByRole('button', { name: /remarcar consulta com Dra. Beatriz Lima/i }))
      .toBeNull();
  });

  it('Deve_CancelarConsulta_QuandoPacienteConfirmarCancelamento', async () => {
    await listarUmaAgendada();

    fireEvent.click(screen.getByRole('button', { name: /cancelar consulta com/i }));
    await assentar();
    expect(await screen.findByText(/cancelar esta consulta\?/i)).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /sim, cancelar consulta/i }));
    await assentar();
    httpMock.expectOne(SessionPaths.cancelarMinhaConsulta(CONSULTA_1.id)).flush({
      id: CONSULTA_1.id,
      pacienteId: PACIENTE_ID,
      inicio: CONSULTA_1.inicio,
      fim: CONSULTA_1.fim,
      status: 'cancelled',
    });
    await assentar();

    expect(await screen.findByText(/consulta cancelada\. o horário voltou a ficar livre/i))
      .toBeTruthy();
    expect(screen.getByText('Cancelada')).toBeTruthy();
    expect(screen.queryByRole('button', { name: /cancelar consulta com/i })).toBeNull();
  });

  it('Deve_DesistirDoCancelamento_QuandoPacienteVoltar', async () => {
    await listarUmaAgendada();

    fireEvent.click(screen.getByRole('button', { name: /cancelar consulta com/i }));
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /voltar/i }));
    await assentar();

    expect(screen.getByRole('button', { name: /cancelar consulta com/i })).toBeTruthy();
    expect(screen.getByText('Agendada')).toBeTruthy();
    httpMock.expectNone(SessionPaths.cancelarMinhaConsulta(CONSULTA_1.id));
  });

  it('Deve_ManterConfirmacaoAbertaComAviso_QuandoCancelamentoFalharPorRede', async () => {
    await listarUmaAgendada();

    fireEvent.click(screen.getByRole('button', { name: /cancelar consulta com/i }));
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /sim, cancelar consulta/i }));
    await assentar();
    httpMock
      .expectOne(SessionPaths.cancelarMinhaConsulta(CONSULTA_1.id))
      .error(new ProgressEvent('error'));
    await assentar();

    expect(await screen.findByText(/não foi possível concluir agora/i)).toBeTruthy();
    expect(screen.getByRole('button', { name: /sim, cancelar consulta/i })).toBeTruthy();
    expect(screen.getByText('Agendada')).toBeTruthy();
  });

  it('Deve_RemarcarConsulta_QuandoPacienteEscolheHorarioLivreEConfirma', async () => {
    await listarUmaAgendada();

    fireEvent.click(screen.getByRole('button', { name: /remarcar consulta com/i }));
    await assentar();
    httpMock.expectOne(urlLivres1).flush(paginaLivres([HORARIO_1, HORARIO_2]));
    await assentar();

    fireEvent.click(screen.getByRole('button', {
      name: new RegExp(faixaEsperada(HORARIO_1.inicio, HORARIO_1.fim).replace(/[.*+?^${}()|[\]\\]/g, '\\$&')),
    }));
    await assentar();
    expect(await screen.findByText(/remarcar para/i)).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /^remarcar consulta$/i }));
    await assentar();
    const pedido = httpMock.expectOne(SessionPaths.remarcarMinhaConsulta(CONSULTA_1.id));
    expect(pedido.request.body).toEqual({ inicio: HORARIO_1.inicio });
    pedido.flush({
      id: CONSULTA_1.id,
      profissionalId: PROFISSIONAL_1,
      inicio: HORARIO_1.inicio,
      fim: HORARIO_1.fim,
      status: 'scheduled',
    });
    await assentar();

    expect(screen.getByText(faixaEsperada(HORARIO_1.inicio, HORARIO_1.fim))).toBeTruthy();
    expect(screen.queryByText(faixaEsperada(CONSULTA_1.inicio, CONSULTA_1.fim))).toBeNull();
    expect(await screen.findByText(/consulta remarcada/i)).toBeTruthy();
    expect(screen.queryByRole('button', { name: /^remarcar consulta$/i })).toBeNull();
  });

  it('Deve_ManterConsultaOriginalComAlerta_QuandoRemarcacaoReceberHorarioIndisponivel', async () => {
    await listarUmaAgendada();

    fireEvent.click(screen.getByRole('button', { name: /remarcar consulta com/i }));
    await assentar();
    httpMock.expectOne(urlLivres1).flush(paginaLivres([HORARIO_1, HORARIO_2]));
    await assentar();
    fireEvent.click(screen.getAllByRole('button').find(
      (b) => b.textContent.includes('·'))!);
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /^remarcar consulta$/i }));
    await assentar();
    httpMock.expectOne(SessionPaths.remarcarMinhaConsulta(CONSULTA_1.id)).flush(
      {
        type: 'horario-indisponivel',
        title: 'Conflict',
        status: 409,
        detail: 'Este horário não está mais disponível. Escolha outro horário livre.',
        errors: [],
      },
      { status: 409, statusText: 'Conflict' },
    );
    await assentar();

    // O detalhe tipado volta como alerta, a consulta segue no horário antigo e os livres
    // recarregam para mostrar o que segue agendável.
    expect(await screen.findByText(/não está mais disponível/i)).toBeTruthy();
    expect(screen.getByText(faixaEsperada(CONSULTA_1.inicio, CONSULTA_1.fim))).toBeTruthy();
    httpMock.expectOne(urlLivres1).flush(paginaLivres([HORARIO_2]));
    await assentar();
    expect(screen.getByText(faixaEsperada(HORARIO_2.inicio, HORARIO_2.fim))).toBeTruthy();
  });

  it('Deve_ManterConfirmacaoAbertaComAviso_QuandoRemarcacaoFalharPorRede', async () => {
    await listarUmaAgendada();

    fireEvent.click(screen.getByRole('button', { name: /remarcar consulta com/i }));
    await assentar();
    httpMock.expectOne(urlLivres1).flush(paginaLivres([HORARIO_1]));
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /·/ }));
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /^remarcar consulta$/i }));
    await assentar();
    httpMock
      .expectOne(SessionPaths.remarcarMinhaConsulta(CONSULTA_1.id))
      .error(new ProgressEvent('error'));
    await assentar();

    expect(await screen.findByText(/não foi possível concluir agora/i)).toBeTruthy();
    expect(screen.getByRole('button', { name: /^remarcar consulta$/i })).toBeTruthy();
    expect(screen.getByText(faixaEsperada(CONSULTA_1.inicio, CONSULTA_1.fim))).toBeTruthy();
  });

  it('Deve_MostrarSemHorariosLivres_QuandoProfissionalNaoTemHorarioParaRemarcar', async () => {
    await listarUmaAgendada();

    fireEvent.click(screen.getByRole('button', { name: /remarcar consulta com/i }));
    await assentar();
    httpMock.expectOne(urlLivres1).flush(paginaLivres([]));
    await assentar();

    expect(await screen.findByText(/nenhum horário livre/i)).toBeTruthy();
    expect(screen.getByText(faixaEsperada(CONSULTA_1.inicio, CONSULTA_1.fim))).toBeTruthy();
  });

  it('Deve_VoltarAosLivresSemRemarcar_QuandoPacienteDesistirDaEscolhaDeHorario', async () => {
    await listarUmaAgendada();

    fireEvent.click(screen.getByRole('button', { name: /remarcar consulta com/i }));
    await assentar();
    httpMock.expectOne(urlLivres1).flush(paginaLivres([HORARIO_1]));
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /·/ }));
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /voltar/i }));
    await assentar();

    expect(screen.getByRole('button', { name: /·/ })).toBeTruthy();
    httpMock.expectNone(SessionPaths.remarcarMinhaConsulta(CONSULTA_1.id));
  });

  it('Deve_PermitirNovaTentativaDosLivres_QuandoCargaDoPainelFalhar', async () => {
    await listarUmaAgendada();

    fireEvent.click(screen.getByRole('button', { name: /remarcar consulta com/i }));
    await assentar();
    httpMock.expectOne(urlLivres1).error(new ProgressEvent('error'));
    await assentar();

    expect(await screen.findByText(/não foi possível carregar os horários livres/i)).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await assentar();
    httpMock.expectOne(urlLivres1).flush(paginaLivres([HORARIO_1]));
    await assentar();

    expect(screen.getByText(faixaEsperada(HORARIO_1.inicio, HORARIO_1.fim))).toBeTruthy();
  });

  // Refatoração UX/UI §5.3: organização por situação com abas sobre a lista já
  // carregada (o contrato traz futuras agendadas + canceladas).
  it('Deve_FiltrarCanceladas_QuandoPacienteEscolheASituacaoCanceladas', async () => {
    await entrarComoPaciente();
    httpMock
      .expectOne(urlPagina1)
      .flush(pagina([CONSULTA_1, { ...CONSULTA_2, status: 'cancelled' }]));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /canceladas \(1\)/i }),
    );
    await assentar();

    expect(screen.queryByText('Dra. Ana Souza')).toBeNull();
    expect(screen.getByText('Dra. Beatriz Lima')).toBeTruthy();
    expect(screen.getAllByText(/cancelada/i).length).toBeGreaterThan(0);

    fireEvent.click(screen.getByRole('button', { name: /agendadas \(1\)/i }));
    await assentar();

    expect(screen.getByText('Dra. Ana Souza')).toBeTruthy();
    expect(screen.queryByText('Dra. Beatriz Lima')).toBeNull();
  });

  it('Deve_ExpandirDetalhesComDuracao_QuandoPacientePedeVerDetalhes', async () => {
    await listarUmaAgendada();

    fireEvent.click(
      await screen.findByRole('button', { name: /ver detalhes da consulta com dra\. ana souza/i }),
    );
    await assentar();

    expect(await screen.findByText(/duração: 30 minutos/i)).toBeTruthy();
    expect(screen.getAllByText(/agendada/i).length).toBeGreaterThan(0);

    fireEvent.click(
      screen.getByRole('button', { name: /ver detalhes da consulta com dra\. ana souza/i }),
    );
    await assentar();
    expect(screen.queryByText(/duração: 30 minutos/i)).toBeNull();
  });
});
