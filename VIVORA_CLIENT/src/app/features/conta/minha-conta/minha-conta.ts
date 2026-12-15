import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpClient } from '@angular/common/http';
import {
  FormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { RouterLink } from '@angular/router';
import { SessionService } from '../../../core/auth/session.service';
import { CredenciamentoAtual, Problema } from '../../../core/auth/models';
import { SessionPaths } from '../../../core/auth/session-paths';
import { extractProblem, isUnavailable } from '../../../core/auth/problem';
import {
  horaRelogio,
  mesmoDia,
  rotuloDiaLongo,
  rotuloFaixa,
} from '../../../shared/data-hora/data-hora';
import { BlocoRegua, ReguaDoDia } from '../../../shared/regua-do-dia/regua-do-dia';
import { Icone } from '../../../shared/icone/icone';
import {
  MensagensErro,
  campoTemErro,
  controlarParaCampo,
  mensagemLocal,
} from '../../auth/form-errors';
import {
  AgendamentoApiService,
  ConsultaDaAgenda,
  MinhaConsulta,
} from '../../agendamento/services/agendamento-api.service';
import {
  Notificacao,
  NotificacoesApiService,
} from '../../notificacoes/services/notificacoes-api.service';

/**
 * Início por papel (refatoração UX/UI §5.1/§6.1): o paciente vê a próxima
 * consulta em destaque, o resumo das próximas (agendadas/canceladas — o
 * contrato atual só lista futuras) e as notificações recentes; o
 * profissional vê a agenda de hoje, os próximos atendimentos e a situação
 * do credenciamento. Nada além do contrato é simulado: realizadas
 * históricas do paciente, não-comparecimento, registros clínicos e pedidos
 * de exames não têm endpoint hoje (HU-013/014/015) e não aparecem aqui.
 *
 * HU-003 AC4 / HU-005 AC3/AC4: o profissional vê o aviso de credenciamento
 * do endpoint dedicado de Profiles — rejeitado, lê o motivo e corrige
 * conselho/registro no formulário para reenviar; aprovado, vê a confirmação.
 */
@Component({
  selector: 'app-minha-conta',
  templateUrl: './minha-conta.html',
  styleUrl: './minha-conta.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, ReactiveFormsModule, ReguaDoDia, Icone],
})
export class MinhaConta {
  protected readonly sessao = inject(SessionService);
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  private readonly agendamentoApi = inject(AgendamentoApiService);
  private readonly notificacoesApi = inject(NotificacoesApiService);
  private readonly destruir = inject(DestroyRef);

  protected readonly credenciamento = signal<CredenciamentoAtual | null>(null);
  private credenciamentoBuscado = false;

  protected readonly formReenvio = this.fb.nonNullable.group({
    nomeConselho: ['', [Validators.required, Validators.pattern(/\S/)]],
    registroConselho: ['', [Validators.required, Validators.pattern(/\S/)]],
  });

  protected readonly enviandoReenvio = signal(false);
  protected readonly tentouReenviar = signal(false);
  protected readonly reenviado = signal(false);
  protected readonly erroReenvio = signal<string | null>(null);
  protected readonly indisponivelReenvio = signal(false);

  private readonly errosRemotos = signal<ReadonlyMap<string, string>>(new Map());

  protected readonly ehAdmin = computed(
    () => this.sessao.user()?.papel === 'admin',
  );
  protected readonly ehPaciente = computed(
    () => this.sessao.user()?.papel === 'paciente',
  );
  protected readonly ehProfissional = computed(
    () => this.sessao.user()?.papel === 'profissional',
  );

  // ── Dashboard do paciente ──────────────────────────────────────────────────

  protected readonly consultas = signal<MinhaConsulta[]>([]);
  protected readonly carregandoConsultas = signal(false);
  protected readonly erroConsultas = signal(false);
  protected readonly notificacoesRecentes = signal<Notificacao[]>([]);
  protected readonly carregandoNotificacoes = signal(false);
  protected readonly erroNotificacoes = signal(false);
  private painelPacienteBuscado = false;

  protected readonly proximaConsulta = computed(
    () => this.consultas().find((consulta) => consulta.status === 'scheduled') ?? null,
  );
  protected readonly totalAgendadasPaciente = computed(
    () => this.consultas().filter((consulta) => consulta.status === 'scheduled').length,
  );
  /** Agendadas depois da próxima — o bilhete já mostra a primeira. */
  protected readonly demaisConsultas = computed(() =>
    this.consultas()
      .filter((consulta) => consulta.status === 'scheduled')
      .slice(1, 5),
  );
  protected readonly totalCanceladasPaciente = computed(
    () => this.consultas().filter((consulta) => consulta.status === 'cancelled').length,
  );

  // ── Dashboard do profissional ──────────────────────────────────────────────

  protected readonly agenda = signal<ConsultaDaAgenda[]>([]);
  protected readonly carregandoAgenda = signal(false);
  protected readonly erroAgenda = signal(false);
  private painelProfissionalBuscado = false;

  protected readonly agendaDeHoje = computed(() => {
    return this.agenda().filter(
      (consulta) =>
        consulta.status === 'scheduled' &&
        mesmoDia(new Date(consulta.inicio), new Date()),
    );
  });
  /** Régua de hoje: agendadas e realizadas do dia (canceladas liberaram o horário). */
  protected readonly blocosDeHoje = computed<BlocoRegua[]>(() =>
    this.agenda()
      .filter(
        (consulta) =>
          consulta.status !== 'cancelled' &&
          mesmoDia(new Date(consulta.inicio), new Date()),
      )
      .map((consulta) => ({
        id: consulta.id,
        inicio: consulta.inicio,
        fim: consulta.fim,
        titulo: consulta.pacienteNome,
        realizada: consulta.status === 'completed',
      })),
  );
  /** Próximos atendimentos depois de hoje — hoje já está na régua. */
  protected readonly proximosAtendimentos = computed(() =>
    this.agenda()
      .filter(
        (consulta) =>
          consulta.status === 'scheduled' &&
          !mesmoDia(new Date(consulta.inicio), new Date()),
      )
      .slice(0, 5),
  );
  protected readonly hoje = rotuloDiaLongo(new Date());
  protected readonly totalAgendadasProfissional = computed(
    () => this.agenda().filter((consulta) => consulta.status === 'scheduled').length,
  );
  protected readonly totalRealizadasProfissional = computed(
    () => this.agenda().filter((consulta) => consulta.status === 'completed').length,
  );

  private readonly mensagens: MensagensErro = {
    required: () => 'Campo obrigatório.',
  };

  constructor() {
    // Uma busca por entrada na área: o papel chega com a renovação do arranque
    // ou com o cadastro/login que adotou a sessão — o efeito reage aos dois.
    effect(() => {
      const usuario = this.sessao.user();
      if (usuario?.papel === 'profissional' && !this.credenciamentoBuscado) {
        this.credenciamentoBuscado = true;
        this.buscarCredenciamento();
      }
      if (usuario?.papel === 'paciente' && !this.painelPacienteBuscado) {
        this.painelPacienteBuscado = true;
        this.carregarConsultas();
        this.carregarNotificacoes();
      }
      if (usuario?.papel === 'profissional' && !this.painelProfissionalBuscado) {
        this.painelProfissionalBuscado = true;
        this.carregarAgenda();
      }
    });
  }

  protected tentarNovamenteConsultas(): void {
    this.carregarConsultas();
  }

  protected tentarNovamenteNotificacoes(): void {
    this.carregarNotificacoes();
  }

  protected tentarNovamenteAgenda(): void {
    this.carregarAgenda();
  }

  protected rotuloConsulta(inicio: string, fim: string): string {
    return rotuloFaixa(inicio, fim);
  }

  protected hora(inicio: string): string {
    return horaRelogio(inicio);
  }

  protected dia(inicio: string): string {
    return rotuloDiaLongo(inicio);
  }

  protected rotuloContagem(
    total: number,
    singular: string,
    plural: string,
  ): string {
    return `${total} ${total === 1 ? singular : plural}`;
  }

  protected enviarReenvio(): void {
    this.tentouReenviar.set(true);
    this.reenviado.set(false);
    if (this.enviandoReenvio() || this.formReenvio.invalid) {
      return;
    }
    this.enviandoReenvio.set(true);
    this.erroReenvio.set(null);
    this.indisponivelReenvio.set(false);
    this.errosRemotos.set(new Map());

    this.http
      .post<CredenciamentoAtual>(
        SessionPaths.reenviarCredenciamento,
        this.formReenvio.getRawValue(),
      )
      .subscribe({
        next: (credenciamento) => {
          this.enviandoReenvio.set(false);
          this.credenciamento.set(credenciamento);
          this.tentouReenviar.set(false);
          this.reenviado.set(true);
        },
        error: (falha) => {
          this.enviandoReenvio.set(false);
          if (isUnavailable(falha)) {
            this.indisponivelReenvio.set(true);
            return;
          }
          this.aplicarProblema(extractProblem(falha));
        },
      });
  }

  protected erroExibido(nome: string): boolean {
    const controle =
      this.formReenvio.controls[nome as keyof typeof this.formReenvio.controls];
    return campoTemErro(
      controle,
      this.tentouReenviar(),
      this.errosRemotos().get(nome),
    );
  }

  protected mensagemDeErro(nome: string): string | null {
    const controle =
      this.formReenvio.controls[nome as keyof typeof this.formReenvio.controls];
    const remoto = this.errosRemotos().get(nome);
    if (remoto) {
      return remoto;
    }
    if (!controle.touched && !this.tentouReenviar()) {
      return null;
    }
    if (controle.hasError('required') || controle.hasError('pattern')) {
      return nome === 'nomeConselho'
        ? 'Informe o nome do conselho.'
        : 'Informe o registro no conselho.';
    }
    return mensagemLocal(controle, this.mensagens);
  }

  private buscarCredenciamento(): void {
    this.http
      .get<CredenciamentoAtual>(SessionPaths.credenciamentoAtual)
      .subscribe({
        next: (credenciamento) => {
          this.credenciamento.set(credenciamento);
          if (credenciamento.statusCredenciamento === 'rejected') {
            this.formReenvio.patchValue({
              nomeConselho: credenciamento.nomeConselho,
              registroConselho: credenciamento.registroConselho,
            });
          }
        },
        error: () => undefined, // sem status legível, a área segue sem o aviso
      });
  }

  private carregarConsultas(): void {
    this.carregandoConsultas.set(true);
    this.erroConsultas.set(false);
    this.agendamentoApi
      .listarMinhasConsultas(1, 100)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (pagina) => {
          this.consultas.set(pagina.itens);
          this.carregandoConsultas.set(false);
        },
        error: () => {
          this.carregandoConsultas.set(false);
          this.erroConsultas.set(true);
        },
      });
  }

  private carregarNotificacoes(): void {
    this.carregandoNotificacoes.set(true);
    this.erroNotificacoes.set(false);
    this.notificacoesApi
      .listar(1, 5)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (pagina) => {
          this.notificacoesRecentes.set(pagina.itens);
          this.carregandoNotificacoes.set(false);
        },
        error: () => {
          this.carregandoNotificacoes.set(false);
          this.erroNotificacoes.set(true);
        },
      });
  }

  private carregarAgenda(): void {
    this.carregandoAgenda.set(true);
    this.erroAgenda.set(false);
    this.agendamentoApi
      .listarMinhaAgenda(1, 100)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (pagina) => {
          this.agenda.set(pagina.itens);
          this.carregandoAgenda.set(false);
        },
        error: () => {
          this.carregandoAgenda.set(false);
          this.erroAgenda.set(true);
        },
      });
  }

  private aplicarProblema(problema: Problema | null): void {
    if (!problema) {
      this.indisponivelReenvio.set(true);
      return;
    }
    this.erroReenvio.set(problema.detail);

    const remotos = new Map<string, string>();
    for (const erro of problema.errors ?? []) {
      const nome = controlarParaCampo(this.formReenvio.controls, erro.field);
      if (nome) {
        remotos.set(nome, erro.message);
      }
    }
    this.errosRemotos.set(remotos);
  }
}
