import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { inputBinding } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { HorariosLivres } from './horarios-livres';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-008 AC1/AC2/AC3/AC4 — os horários livres na página pública do profissional: o paciente
// escolhe um horário e confirma (a consulta nasce confirmada); o visitante é levado ao login
// com retorno à página; profissional/admin veem o aviso da área. O conflito volta como o erro
// tipado do servidor (detail) e os livres recarregam — a tela nunca decide disponibilidade.

const PROFISSIONAL_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa6';
const PACIENTE_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa9';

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
  usuario: { ...SESSAO_PACIENTE.usuario, id: PROFISSIONAL_ID, papel: 'profissional' },
};

const HORARIO_1 = { inicio: '2026-12-14T11:00:00Z', fim: '2026-12-14T11:30:00Z' };
const HORARIO_2 = { inicio: '2026-12-14T11:30:00Z', fim: '2026-12-14T12:00:00Z' };
const HORARIO_3 = { inicio: '2026-12-15T14:00:00Z', fim: '2026-12-15T14:30:00Z' };

function paginaHorarios(
  itens: typeof HORARIO_1[],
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

/** Mesmo rótulo acessível do botão de horário esperado na tela (Intl pt-BR, fuso local). */
function rotuloHorario(inicio: string, fim: string): string {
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

describe('HorariosLivres', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;
  let navegar: ReturnType<typeof vi.spyOn>;

  const urlPagina1 = `${SessionPaths.horariosLivres(PROFISSIONAL_ID)}?pagina=1&tamanhoPagina=10`;
  const urlPagina2 = `${SessionPaths.horariosLivres(PROFISSIONAL_ID)}?pagina=2&tamanhoPagina=10`;

  beforeEach(async () => {
    await render(HorariosLivres, {
      bindings: [
        inputBinding('profissionalId', () => PROFISSIONAL_ID),
        inputBinding('profissionalNome', () => 'Dra. Ana Souza'),
      ],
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
    // Arranque sem cookie: visitante anônimo até alguém adotar uma sessão.
    httpMock
      .expectOne(SessionPaths.renew)
      .flush(
        { type: 'sessao-invalida', status: 401 },
        { status: 401, statusText: 'Unauthorized' },
      );
    await assentar();
  });

  afterEach(() => httpMock.verify());

  function carregarHorarios(pagina = paginaHorarios([HORARIO_1, HORARIO_2])): void {
    httpMock.expectOne(urlPagina1).flush(pagina);
  }

  it('Deve_MostrarHorariosLivres_QuandoProfissionalPublicadoCarregar', async () => {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();
    carregarHorarios();
    await assentar();

    expect(await screen.findByRole('button', {
      name: rotuloHorario(HORARIO_1.inicio, HORARIO_1.fim),
    })).toBeTruthy();
    expect(screen.getByRole('button', {
      name: rotuloHorario(HORARIO_2.inicio, HORARIO_2.fim),
    })).toBeTruthy();
  });

  it('Deve_ConfirmarAgendamento_QuandoPacienteConfirmarHorarioEscolhido', async () => {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();
    carregarHorarios();
    await assentar();

    fireEvent.click(screen.getByRole('button', {
      name: rotuloHorario(HORARIO_1.inicio, HORARIO_1.fim),
    }));
    await assentar();
    expect(await screen.findByText(/agendar consulta com dra\. ana souza/i)).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /agendar consulta/i }));
    await assentar();

    const requisicao = httpMock.expectOne(SessionPaths.agendarConsulta(PROFISSIONAL_ID));
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.body).toEqual({ inicio: HORARIO_1.inicio });
    requisicao.flush({
      id: '3fa85f64-5717-4562-b3fc-2c963f66afc1',
      profissionalId: PROFISSIONAL_ID,
      inicio: HORARIO_1.inicio,
      fim: HORARIO_1.fim,
      status: 'scheduled',
    });
    await assentar();

    expect(navegar).toHaveBeenCalledWith(['/minha-conta/consultas']);
  });

  it('Deve_LevarParaLoginComRetorno_QuandoVisitanteClicarEmHorario', async () => {
    carregarHorarios();
    await assentar();

    fireEvent.click(screen.getByRole('button', {
      name: rotuloHorario(HORARIO_1.inicio, HORARIO_1.fim),
    }));
    await assentar();

    expect(navegar).toHaveBeenCalledWith(['/acesso'], {
      queryParams: { returnUrl: `/profissionais/${PROFISSIONAL_ID}` },
    });
    httpMock.expectNone(SessionPaths.agendarConsulta(PROFISSIONAL_ID));
  });

  it('Deve_MostrarAvisoDaArea_QuandoProfissionalTentarEscolherHorario', async () => {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();
    carregarHorarios();
    await assentar();

    fireEvent.click(screen.getByRole('button', {
      name: rotuloHorario(HORARIO_1.inicio, HORARIO_1.fim),
    }));
    await assentar();

    expect(await screen.findByText(/agendar é para pacientes/i)).toBeTruthy();
    expect(navegar).not.toHaveBeenCalled();
    httpMock.expectNone(SessionPaths.agendarConsulta(PROFISSIONAL_ID));
  });

  it('Deve_MostrarHorarioIndisponivelERecarregarLivres_QuandoOutroPacienteOcuparOHorario', async () => {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();
    carregarHorarios();
    await assentar();

    fireEvent.click(screen.getByRole('button', {
      name: rotuloHorario(HORARIO_1.inicio, HORARIO_1.fim),
    }));
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /agendar consulta/i }));
    await assentar();
    httpMock
      .expectOne(SessionPaths.agendarConsulta(PROFISSIONAL_ID))
      .flush(
        {
          type: 'horario-indisponivel',
          title: 'Conflito',
          status: 409,
          detail: 'Este horário não está mais disponível. Escolha outro horário livre.',
          errors: [],
        },
        { status: 409, statusText: 'Conflict' },
      );
    await assentar();

    expect(await screen.findByText(/não está mais disponível/i)).toBeTruthy();
    // A lista recarrega sem o horário perdido — a tela nunca decide o que está livre.
    carregarHorarios(paginaHorarios([HORARIO_2]));
    await assentar();
    expect(screen.queryByRole('button', {
      name: rotuloHorario(HORARIO_1.inicio, HORARIO_1.fim),
    })).toBeNull();
  });

  it('Deve_MostrarConflitoDaAgenda_QuandoPacienteJaTemConsultaSobreposta', async () => {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();
    carregarHorarios();
    await assentar();

    fireEvent.click(screen.getByRole('button', {
      name: rotuloHorario(HORARIO_2.inicio, HORARIO_2.fim),
    }));
    await assentar();
    fireEvent.click(screen.getByRole('button', { name: /agendar consulta/i }));
    await assentar();
    httpMock
      .expectOne(SessionPaths.agendarConsulta(PROFISSIONAL_ID))
      .flush(
        {
          type: 'conflito-na-sua-agenda',
          title: 'Conflito',
          status: 409,
          detail: 'Você já tem uma consulta nesse horário. Escolha outro horário livre.',
          errors: [],
        },
        { status: 409, statusText: 'Conflict' },
      );
    await assentar();

    expect(await screen.findByText(/você já tem uma consulta nesse horário/i)).toBeTruthy();
    // A confirmação recusada recarrega os livres (o horário do paciente não some da grade).
    carregarHorarios();
    await assentar();
  });

  it('Deve_MostrarVazio_QuandoNenhumHorarioLivreExistir', async () => {
    carregarHorarios(paginaHorarios([], { totalRegistros: 0 }));
    await assentar();

    expect(await screen.findByText(/nenhum horário livre/i)).toBeTruthy();
  });

  it('Deve_PermitirNovaTentativa_QuandoCargaDeHorariosFalhar', async () => {
    httpMock.expectOne(urlPagina1).error(new ProgressEvent('error'));
    await assentar();

    expect(await screen.findByRole('alert')).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await assentar();
    carregarHorarios();
    await assentar();

    expect(await screen.findByRole('button', {
      name: rotuloHorario(HORARIO_1.inicio, HORARIO_1.fim),
    })).toBeTruthy();
  });

  it('Deve_AnexarProximaPagina_QuandoMostrarMaisHorariosForClicado', async () => {
    carregarHorarios(paginaHorarios([HORARIO_1, HORARIO_2], {
      totalRegistros: 3,
      totalPaginas: 2,
      temProximaPagina: true,
    }));
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /mostrar mais horários/i }));
    await assentar();
    httpMock.expectOne(urlPagina2).flush({
      ...paginaHorarios([HORARIO_3]),
      pagina: 2,
      temPaginaAnterior: true,
    });
    await assentar();

    expect(await screen.findByRole('button', {
      name: rotuloHorario(HORARIO_3.inicio, HORARIO_3.fim),
    })).toBeTruthy();
    expect(screen.getAllByRole('button', { name: /horário|seg|ter|qua|qui|sex|sáb|dom/i }).length)
      .toBeGreaterThanOrEqual(3);
  });
});
