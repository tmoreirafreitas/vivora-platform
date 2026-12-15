import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { MinhaDisponibilidade } from './minha-disponibilidade';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-007 — a tela de disponibilidade do profissional: grade semanal editável por dia com a
// duração do atendimento, bloqueios pontuais com remoção e o fuso da âncora em leitura. O
// servidor é a autoridade das regras (sobreposição, duração × faixa, conflito com
// consultas): a tela mostra o erro tipado no campo ou no aviso, nunca recalcula.

const PROFISSIONAL_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa8';
const EXCECAO_ID = '3fa85f64-5717-4562-b3fc-2c963f66afb1';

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

const DISPONIBILIDADE = {
  duracaoMinutos: 30,
  fuso: 'America/Sao_Paulo',
  faixas: [
    {
      id: '3fa85f64-5717-4562-b3fc-2c963f66afc1',
      diaSemana: 1,
      inicio: '08:00',
      fim: '12:00',
    },
  ],
};

const EXCECAO_FIXTURE = {
  id: EXCECAO_ID,
  tipo: 'day_off',
  inicio: '2026-12-21T11:00:00Z',
  fim: '2026-12-22T11:00:00Z',
  motivo: 'Folga de família',
};

const BLOQUEIOS_PAGINA_1 = {
  itens: [EXCECAO_FIXTURE],
  pagina: 1,
  tamanhoPagina: 10,
  totalRegistros: 1,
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

describe('MinhaDisponibilidade', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  beforeEach(async () => {
    await render(MinhaDisponibilidade, {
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

  async function entrarComoProfissional(
    paginaBloqueios: typeof BLOQUEIOS_PAGINA_1 = BLOQUEIOS_PAGINA_1,
  ): Promise<void> {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();
    httpMock.expectOne(SessionPaths.minhaDisponibilidade).flush(DISPONIBILIDADE);
    httpMock
      .expectOne(`${SessionPaths.minhasExcecoes}?pagina=1&tamanhoPagina=10`)
      .flush(paginaBloqueios);
    await assentar();
  }

  it('Deve_PreencherGradeDuracaoEFuso_QuandoDisponibilidadeCarrega', async () => {
    await entrarComoProfissional();

    const duracao = (await screen.findByLabelText(
      /duração de cada atendimento/i,
    )) as HTMLInputElement;
    expect(duracao.value).toBe('30');
    expect(screen.getByText(/america\/sao_paulo/i)).toBeTruthy();

    const inicio = screen.getByLabelText(
      /início da faixa de segunda-feira/i,
    ) as HTMLInputElement;
    const fim = screen.getByLabelText(
      /fim da faixa de segunda-feira/i,
    ) as HTMLInputElement;
    expect(inicio.value).toBe('08:00');
    expect(fim.value).toBe('12:00');
    // 6 dias sem faixa na grade + os mesmos 6 na prévia (espelha a grade).
    expect(screen.getAllByText(/sem atendimento neste dia/i)).toHaveLength(12);
  });

  it('Deve_MostrarBloqueioFuturo_QuandoDisponibilidadeCarrega', async () => {
    await entrarComoProfissional();

    expect(
      await screen.findByText(/folga de família/i),
    ).toBeTruthy();
    expect(screen.getByText(/21\/12/)).toBeTruthy();
  });

  it('Deve_SalvarGradeComDuracaoEFaixas_QuandoClicarSalvarGrade', async () => {
    await entrarComoProfissional();
    fireEvent.input(screen.getByLabelText(/duração de cada atendimento/i), {
      target: { value: '45' },
    });
    fireEvent.click(screen.getByRole('button', { name: /adicionar faixa de segunda-feira/i }));
    await assentar();
    fireEvent.input(
      screen.getAllByLabelText(/início da faixa de segunda-feira/i)[1],
      { target: { value: '14:00' } },
    );
    fireEvent.input(
      screen.getAllByLabelText(/fim da faixa de segunda-feira/i)[1],
      { target: { value: '18:00' } },
    );

    fireEvent.click(screen.getByRole('button', { name: /salvar grade/i }));
    await assentar();

    const requisicao = httpMock.expectOne(SessionPaths.minhaDisponibilidade);
    expect(requisicao.request.method).toBe('PUT');
    expect(requisicao.request.body).toEqual({
      duracaoMinutos: 45,
      faixas: [
        { diaSemana: 1, inicio: '08:00', fim: '12:00' },
        { diaSemana: 1, inicio: '14:00', fim: '18:00' },
      ],
    });
    requisicao.flush({
      ...DISPONIBILIDADE,
      duracaoMinutos: 45,
      faixas: [
        { id: '3fa85f64-5717-4562-b3fc-2c963f66afc2', diaSemana: 1, inicio: '08:00', fim: '12:00' },
        { id: '3fa85f64-5717-4562-b3fc-2c963f66afc3', diaSemana: 1, inicio: '14:00', fim: '18:00' },
      ],
    });
    await assentar();

    expect(await screen.findByText(/grade salva/i)).toBeTruthy();
  });

  it('Deve_RemoverFaixaDoDia_QuandoClicarRemoverFaixa', async () => {
    await entrarComoProfissional();

    fireEvent.click(
      screen.getByRole('button', { name: /remover faixa de segunda-feira/i }),
    );
    await assentar();

    expect(screen.queryByLabelText(/início da faixa de segunda-feira/i)).toBeFalsy();
    expect(screen.getAllByText(/sem atendimento neste dia/i).length).toBeGreaterThan(0);
  });

  it('Deve_CriarBloqueioEListar_QuandoEnviarFormularioDeBloqueio', async () => {
    await entrarComoProfissional();
    // Limpa a lista para isolar o bloqueio criado pelo formulário.
    fireEvent.click(screen.getByRole('button', { name: /remover bloqueio/i }));
    await assentar();
    httpMock
      .expectOne(SessionPaths.minhaExcecao(EXCECAO_ID))
      .flush(null, { status: 204, statusText: 'No Content' });
    await assentar();

    fireEvent.input(screen.getByLabelText(/início do bloqueio/i), {
      target: { value: '2026-12-24T00:00' },
    });
    fireEvent.input(screen.getByLabelText(/fim do bloqueio/i), {
      target: { value: '2026-12-25T00:00' },
    });
    fireEvent.input(screen.getByLabelText(/motivo \(opcional\)/i), {
      target: { value: 'Feriado de Natal' },
    });
    fireEvent.click(screen.getByRole('button', { name: /bloquear período/i }));
    await assentar();

    const requisicao = httpMock.expectOne(SessionPaths.minhasExcecoes);
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.body).toEqual({
      tipo: 'day_off',
      inicioLocal: '2026-12-24T00:00',
      fimLocal: '2026-12-25T00:00',
      motivo: 'Feriado de Natal',
    });
    requisicao.flush({
      id: '3fa85f64-5717-4562-b3fc-2c963f66afb2',
      tipo: 'day_off',
      inicio: '2026-12-24T11:00:00Z',
      fim: '2026-12-25T11:00:00Z',
      motivo: 'Feriado de Natal',
    });
    await assentar();

    expect(await screen.findByText(/feriado de natal/i)).toBeTruthy();
    expect(screen.getByText(/bloqueio criado/i)).toBeTruthy();
  });

  it('Deve_MostrarAvisoDeConflito_QuandoBloqueioColidirComConsultas', async () => {
    await entrarComoProfissional();
    fireEvent.input(screen.getByLabelText(/início do bloqueio/i), {
      target: { value: '2026-12-24T00:00' },
    });
    fireEvent.input(screen.getByLabelText(/fim do bloqueio/i), {
      target: { value: '2026-12-25T00:00' },
    });
    fireEvent.click(screen.getByRole('button', { name: /bloquear período/i }));
    await assentar();

    httpMock.expectOne(SessionPaths.minhasExcecoes).flush(
      {
        type: 'periodo-com-consultas',
        title: 'Conflito de estado',
        status: 409,
        detail:
          'Este período já tem consultas marcadas. Cancele as consultas afetadas antes de concluir o bloqueio.',
        errors: [
          {
            code: 'periodo-com-consultas',
            message:
              'Este período já tem consultas marcadas. Cancele as consultas afetadas antes de concluir o bloqueio.',
          },
        ],
      },
      { status: 409, statusText: 'Conflict' },
    );
    await assentar();

    expect(
      await screen.findByText(/já tem consultas marcadas\. cancele as consultas/i),
    ).toBeTruthy();
  });

  it('Deve_RemoverBloqueioDaLista_QuandoClicarRemoverBloqueio', async () => {
    await entrarComoProfissional();

    fireEvent.click(screen.getByRole('button', { name: /remover bloqueio/i }));
    await assentar();

    const requisicao = httpMock.expectOne(SessionPaths.minhaExcecao(EXCECAO_ID));
    expect(requisicao.request.method).toBe('DELETE');
    requisicao.flush(null, { status: 204, statusText: 'No Content' });
    await assentar();

    expect(screen.queryByText(/folga de família/i)).toBeFalsy();
    expect(screen.getByText(/nenhum bloqueio futuro/i)).toBeTruthy();
  });

  it('Deve_MostrarErroDeDuracaoNoCampo_QuandoServidorRecusarSalvar', async () => {
    await entrarComoProfissional();

    fireEvent.click(screen.getByRole('button', { name: /salvar grade/i }));
    await assentar();

    httpMock.expectOne(SessionPaths.minhaDisponibilidade).flush(
      {
        type: 'duracao-maior-que-a-menor-faixa',
        title: 'Regra de negócio não atendida',
        status: 422,
        detail: 'A duração do atendimento precisa caber na menor faixa da grade.',
        errors: [
          {
            code: 'duracao-maior-que-a-menor-faixa',
            message: 'A duração do atendimento precisa caber na menor faixa da grade.',
            field: 'duracaoMinutos',
          },
        ],
      },
      { status: 422, statusText: 'Unprocessable Entity' },
    );
    await assentar();

    // O erro mora no campo (vinculado por aria-describedby), além do aviso do formulário.
    const erroDuracao = document.getElementById('disp-duracao-erro');
    expect(erroDuracao?.textContent).toMatch(/precisa caber na menor faixa/i);
    expect(
      (screen.getByLabelText(/duração de cada atendimento/i) as HTMLInputElement)
        .getAttribute('aria-invalid'),
    ).toBe('true');
  });

  it('Deve_PermitirNovaTentativa_QuandoCarregamentoFalhar', async () => {
    sessao.adoptSession(SESSAO_PROFISSIONAL);
    await assentar();

    httpMock
      .expectOne(SessionPaths.minhaDisponibilidade)
      .error(new ProgressEvent('error'));
    await assentar();
    expect(
      await screen.findByText(/não foi possível carregar sua disponibilidade/i),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await assentar();
    httpMock.expectOne(SessionPaths.minhaDisponibilidade).flush(DISPONIBILIDADE);
    httpMock
      .expectOne(`${SessionPaths.minhasExcecoes}?pagina=1&tamanhoPagina=10`)
      .flush(BLOQUEIOS_PAGINA_1);
    await assentar();

    const duracao = (await screen.findByLabelText(
      /duração de cada atendimento/i,
    )) as HTMLInputElement;
    expect(duracao.value).toBe('30');
  });

  it('Deve_MostrarMaisBloqueios_QuandoHouverProximaPagina', async () => {
    await entrarComoProfissional({
      ...BLOQUEIOS_PAGINA_1,
      totalRegistros: 2,
      totalPaginas: 2,
      temProximaPagina: true,
    });
    expect(screen.getByText(/folga de família/i)).toBeTruthy();
    expect(screen.queryByText(/congresso/i)).toBeFalsy();

    fireEvent.click(
      screen.getByRole('button', { name: /mostrar mais bloqueios/i }),
    );
    await assentar();

    const requisicao = httpMock.expectOne(
      `${SessionPaths.minhasExcecoes}?pagina=2&tamanhoPagina=10`,
    );
    expect(requisicao.request.method).toBe('GET');
    requisicao.flush({
      itens: [
        {
          id: '3fa85f64-5717-4562-b3fc-2c963f66afb9',
          tipo: 'holiday',
          inicio: '2026-12-25T11:00:00Z',
          fim: '2026-12-26T11:00:00Z',
          motivo: 'Congresso',
        },
      ],
      pagina: 2,
      tamanhoPagina: 10,
      totalRegistros: 2,
      totalPaginas: 2,
      temProximaPagina: false,
      temPaginaAnterior: true,
    });
    await assentar();

    expect(await screen.findByText(/congresso/i)).toBeTruthy();
    expect(screen.queryByRole('button', { name: /mostrar mais bloqueios/i })).toBeFalsy();
  });

  it('Deve_MostrarAvisoDeAreaDoProfissional_QuandoPacienteAcessar', async () => {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();

    expect(
      await screen.findByText(/área do profissional/i),
    ).toBeTruthy();
    // O verify do afterEach cobra: nenhum GET de disponibilidade saiu para o paciente.
  });

  // Refatoração UX/UI §6.3: copiar faixas entre dias e replicar a semana são
  // manipulação do formulário — o salvamento segue sendo a autoridade.
  it('Deve_CopiarFaixasParaOutroDia_QuandoProfissionalEscolheODestinoECopia', async () => {
    await entrarComoProfissional();

    const destino = (await screen.findByLabelText(
      /dia de destino para copiar as faixas de segunda-feira/i,
    )) as HTMLSelectElement;
    fireEvent.change(destino, { target: { value: '2' } });
    await assentar();

    fireEvent.click(
      screen.getByRole('button', { name: /copiar faixas de segunda-feira/i }),
    );
    await assentar();

    const inicioTerca = screen.getByLabelText(
      /início da faixa de terça-feira/i,
    ) as HTMLInputElement;
    expect(inicioTerca.value).toBe('08:00');
  });

  it('Deve_ReplicarFaixasParaTodosOsDias_QuandoProfissionalPedeAReplicacaoDaSemana', async () => {
    await entrarComoProfissional();

    fireEvent.click(
      await screen.findByRole('button', {
        name: /replicar faixas de segunda-feira para todos os dias/i,
      }),
    );
    await assentar();

    const inicioSabado = screen.getByLabelText(
      /início da faixa de sábado/i,
    ) as HTMLInputElement;
    expect(inicioSabado.value).toBe('08:00');
    const fimDomingo = screen.getByLabelText(
      /fim da faixa de domingo/i,
    ) as HTMLInputElement;
    expect(fimDomingo.value).toBe('12:00');
  });

  it('Deve_MostrarPreviaDosHorariosGerados_QuandoGradeEstaPreenchida', async () => {
    await entrarComoProfissional();

    expect(
      await screen.findByRole('heading', { name: /prévia dos horários/i }),
    ).toBeTruthy();
    expect(screen.getAllByText(/08:00/).length).toBeGreaterThan(0);
    expect(screen.getAllByText(/08:30/).length).toBeGreaterThan(0);
    expect(screen.getByText(/prévia a partir da grade atual/i)).toBeTruthy();

    // Faixa longa: a prévia mostra os 8 primeiros e resume o restante.
    const inicioSeg = screen.getByLabelText(
      /início da faixa de segunda-feira/i,
    ) as HTMLInputElement;
    fireEvent.input(inicioSeg, { target: { value: '06:00' } });
    await assentar();
    expect(screen.getByText(/\+\d+ horários/i)).toBeTruthy();

    // Duração inválida zera a prévia (o servidor segue sendo a autoridade).
    const duracao = screen.getByLabelText(
      /duração de cada atendimento/i,
    ) as HTMLInputElement;
    fireEvent.input(duracao, { target: { value: '0' } });
    await assentar();
    expect(document.querySelectorAll('.previa__horario')).toHaveLength(0);
  });

  it('Deve_PreencherDiaInteiro_QuandoProfissionalEscolheADataDoAtalho', async () => {
    await entrarComoProfissional();

    const data = (await screen.findByLabelText(
      /data do bloqueio de dia inteiro/i,
    )) as HTMLInputElement;
    fireEvent.input(data, { target: { value: '2026-12-24' } });
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /usar dia inteiro/i }));
    await assentar();

    expect(
      (screen.getByLabelText(/início do bloqueio/i) as HTMLInputElement).value,
    ).toBe('2026-12-24T00:00');
    expect(
      (screen.getByLabelText(/fim do bloqueio/i) as HTMLInputElement).value,
    ).toBe('2026-12-25T00:00');
  });

  it('Deve_AvisarOImpactoSobreConsultas_QuandoProfissionalVaiBloquear', async () => {
    await entrarComoProfissional();

    expect(
      await screen.findByText(/consultas já agendadas no período impedem o bloqueio/i),
    ).toBeTruthy();
  });
});
