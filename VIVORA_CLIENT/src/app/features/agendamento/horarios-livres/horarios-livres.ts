import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import {
  AgendamentoApiService,
  HorarioLivre,
} from '../services/agendamento-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { extractProblem, isUnavailable } from '../../../core/auth/problem';
import { horaRelogio, rotuloDiaLongo } from '../../../shared/data-hora/data-hora';

/**
 * Horários livres do profissional na página pública (HU-008): a escolha do paciente
 * mora aqui, logo abaixo do perfil. Quem clica decide o próximo passo pela própria
 * sessão — paciente escolhe e confirma inline (a consulta nasce confirmada e a tela
 * vai para a lista do paciente), visitante é levado ao login/cadastro com retorno a
 * esta página, e profissional/admin recebem o aviso da área sem tentar agendar.
 * A disponibilidade é autoridade do servidor: o 409 da confirmação volta como o
 * detalhe tipado e os livres recarregam, nunca decididos na tela.
 */
@Component({
  selector: 'app-horarios-livres',
  templateUrl: './horarios-livres.html',
  styleUrl: './horarios-livres.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HorariosLivres implements OnInit {
  private readonly api = inject(AgendamentoApiService);
  protected readonly sessao = inject(SessionService);
  private readonly router = inject(Router);
  private readonly destruir = inject(DestroyRef);

  // Públicos por contrato: são a API de ligação do pai (página pública do profissional).
  readonly profissionalId = input.required<string>();
  readonly profissionalNome = input('');

  protected readonly horarios = signal<HorarioLivre[]>([]);
  protected readonly carregando = signal(false);
  protected readonly carregandoMais = signal(false);
  protected readonly erro = signal(false);
  protected readonly proximaPagina = signal<number | null>(null);
  protected readonly selecionado = signal<HorarioLivre | null>(null);
  protected readonly avisoPapel = signal(false);
  protected readonly confirmando = signal(false);
  protected readonly erroConfirmacao = signal<string | null>(null);
  protected readonly indisponivelConfirmacao = signal(false);

  private paginaFalha = 1;

  constructor() {
    void this.sessao.bootstrap();
  }

  ngOnInit(): void {
    this.carregar(1, false);
  }

  protected escolher(horario: HorarioLivre): void {
    if (this.confirmando()) {
      return;
    }
    this.avisoPapel.set(false);
    void this.sessao.bootstrap().then(() => {
      const papel = this.sessao.user()?.papel;
      if (papel === 'profissional' || papel === 'admin') {
        this.selecionado.set(null);
        this.avisoPapel.set(true);
        return;
      }
      if (papel !== 'paciente') {
        void this.router.navigate(['/acesso'], {
          queryParams: { returnUrl: `/profissionais/${this.profissionalId()}` },
        });
        return;
      }
      this.erroConfirmacao.set(null);
      this.indisponivelConfirmacao.set(false);
      this.selecionado.set(horario);
    });
  }

  protected cancelarEscolha(): void {
    this.selecionado.set(null);
    this.erroConfirmacao.set(null);
    this.indisponivelConfirmacao.set(false);
  }

  protected confirmarAgendamento(): void {
    const escolhido = this.selecionado();
    if (!escolhido || this.confirmando()) {
      return;
    }
    this.confirmando.set(true);
    this.erroConfirmacao.set(null);
    this.indisponivelConfirmacao.set(false);

    this.api
      .agendarConsulta(this.profissionalId(), escolhido.inicio)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: () => {
          this.confirmando.set(false);
          void this.router.navigate(['/minha-conta/consultas']);
        },
        error: (falha) => {
          this.confirmando.set(false);
          if (isUnavailable(falha)) {
            this.indisponivelConfirmacao.set(true);
            return;
          }
          const problema = extractProblem(falha);
          if (!problema) {
            this.indisponivelConfirmacao.set(true);
            return;
          }
          this.erroConfirmacao.set(problema.detail);
          if (
            problema.type === 'horario-indisponivel' ||
            problema.type === 'conflito-na-sua-agenda'
          ) {
            // O horário em questão mudou de estado no servidor: a escolha se desfaz
            // e a lista de livres recarrega para mostrar o que segue agendável.
            this.selecionado.set(null);
            this.carregar(1, false);
          }
        },
      });
  }

  protected mostrarMais(): void {
    const pagina = this.proximaPagina();
    if (pagina !== null && !this.carregandoMais()) {
      this.carregar(pagina, true);
    }
  }

  protected tentarNovamente(): void {
    this.carregar(this.paginaFalha, this.paginaFalha > 1);
  }

  /** Horários agrupados pelo dia de quem lê — o botão mostra só o relógio. */
  protected readonly dias = computed(() => {
    const grupos = new Map<string, { chave: string; rotulo: string; itens: HorarioLivre[] }>();
    for (const horario of this.horarios()) {
      const inicio = new Date(horario.inicio);
      const chave = `${inicio.getFullYear()}-${inicio.getMonth()}-${inicio.getDate()}`;
      const grupo = grupos.get(chave) ?? { chave, rotulo: rotuloDiaLongo(inicio), itens: [] };
      grupo.itens.push(horario);
      grupos.set(chave, grupo);
    }
    return [...grupos.values()];
  });

  protected hora(instante: string): string {
    return horaRelogio(instante);
  }

  /** Rótulo do botão: dia abreviado + faixa de relógio no fuso de quem lê (instante absoluto). */
  protected rotuloHorario(horario: HorarioLivre): string {
    const inicio = new Date(horario.inicio);
    const dia = new Intl.DateTimeFormat('pt-BR', {
      weekday: 'short',
      day: '2-digit',
      month: 'short',
    }).format(inicio);
    const horaInicio = new Intl.DateTimeFormat('pt-BR', {
      hour: '2-digit',
      minute: '2-digit',
    }).format(inicio);
    const horaFim = new Intl.DateTimeFormat('pt-BR', {
      hour: '2-digit',
      minute: '2-digit',
    }).format(new Date(horario.fim));
    return `${dia} · ${horaInicio}–${horaFim}`;
  }

  private carregar(pagina: number, anexar: boolean): void {
    if (anexar) {
      this.carregandoMais.set(true);
    } else {
      this.carregando.set(true);
    }
    this.erro.set(false);

    this.api
      .listarHorariosLivres(this.profissionalId(), pagina)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => {
          this.horarios.update((atuais) =>
            anexar ? [...atuais, ...resultado.itens] : resultado.itens,
          );
          this.proximaPagina.set(resultado.temProximaPagina ? pagina + 1 : null);
          this.carregando.set(false);
          this.carregandoMais.set(false);
        },
        error: () => {
          this.paginaFalha = pagina;
          this.erro.set(true);
          this.carregando.set(false);
          this.carregandoMais.set(false);
        },
      });
  }
}
