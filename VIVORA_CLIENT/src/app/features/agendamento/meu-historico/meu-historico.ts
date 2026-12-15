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
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import {
  AgendamentoApiService,
  MinhaConsulta,
  SituacaoConsulta,
} from '../services/agendamento-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { rotuloDiaLongo, rotuloFaixa } from '../../../shared/data-hora/data-hora';
import { AtendimentoRegistrado } from '../../clinica/atendimento-registrado/atendimento-registrado';

interface FiltroSituacao {
  valor: SituacaoConsulta | null;
  rotulo: string;
}

const FILTROS: readonly FiltroSituacao[] = [
  { valor: null, rotulo: 'Todas' },
  { valor: 'scheduled', rotulo: 'Agendadas' },
  { valor: 'completed', rotulo: 'Realizadas' },
  { valor: 'cancelled', rotulo: 'Canceladas' },
];

const VAZIO_DO_FILTRO: Record<SituacaoConsulta, string> = {
  scheduled: 'Nenhuma consulta agendada por aqui.',
  completed: 'Nenhuma consulta realizada por aqui.',
  cancelled: 'Nenhuma consulta cancelada por aqui.',
};

/**
 * Histórico de consultas do paciente (HU-015 AC1/AC4): agendadas, realizadas e canceladas, da
 * mais recente à mais antiga, com data, horário e profissional. O filtro por situação vai ao
 * servidor (a lista é paginada lá); o presente aparece como um marco entre as próximas e as
 * anteriores. A consulta realizada abre, no próprio bilhete, o que foi registrado naquele
 * atendimento. Só a conta do paciente vê o próprio histórico — o endpoint é a autoridade; aqui
 * o papel apenas decide o aviso da área, sem chamada para quem não é paciente.
 */
@Component({
  selector: 'app-meu-historico',
  templateUrl: './meu-historico.html',
  styleUrl: './meu-historico.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NgTemplateOutlet, RouterLink, AtendimentoRegistrado],
})
export class MeuHistorico {
  private readonly api = inject(AgendamentoApiService);
  protected readonly sessao = inject(SessionService);
  private readonly destruir = inject(DestroyRef);

  protected readonly filtros = FILTROS;
  protected readonly filtro = signal<SituacaoConsulta | null>(null);
  protected readonly consultas = signal<MinhaConsulta[]>([]);
  protected readonly carregando = signal(false);
  protected readonly carregandoMais = signal(false);
  protected readonly erro = signal(false);
  protected readonly proximaPagina = signal<number | null>(null);
  protected readonly abertaId = signal<string | null>(null);

  private readonly agora = new Date();
  protected readonly hoje = rotuloDiaLongo(this.agora);

  protected readonly ehPaciente = computed(() => this.sessao.user()?.papel === 'paciente');
  protected readonly futuras = computed(() =>
    this.consultas().filter((consulta) => this.ehFutura(consulta)),
  );
  protected readonly passadas = computed(() =>
    this.consultas().filter((consulta) => !this.ehFutura(consulta)),
  );
  protected readonly vazioDoFiltro = computed(() => {
    const filtro = this.filtro();
    return filtro ? VAZIO_DO_FILTRO[filtro] : '';
  });

  private paginaFalha = 1;
  /** Só a resposta da última busca vale — trocar o filtro descarta a anterior em voo. */
  private ultimaBusca = 0;
  private historicoBuscado = false;

  constructor() {
    void this.sessao.bootstrap();
    effect(() => {
      if (this.sessao.user()?.papel !== 'paciente' || this.historicoBuscado) {
        return;
      }
      this.historicoBuscado = true;
      this.carregar(1);
    });
  }

  protected selecionarFiltro(filtro: SituacaoConsulta | null): void {
    if (filtro === this.filtro()) {
      return;
    }
    this.filtro.set(filtro);
    this.abertaId.set(null);
    // A lista do filtro anterior sai já: nunca aparece sob o filtro novo, nem se a busca falhar.
    this.consultas.set([]);
    this.proximaPagina.set(null);
    this.carregar(1);
  }

  protected alternarRegistro(consulta: MinhaConsulta): void {
    this.abertaId.update((atual) => (atual === consulta.id ? null : consulta.id));
  }

  protected registroAberto(consulta: MinhaConsulta): boolean {
    return this.abertaId() === consulta.id;
  }

  protected mostrarMais(): void {
    const pagina = this.proximaPagina();
    if (pagina !== null && !this.carregandoMais()) {
      this.carregar(pagina);
    }
  }

  protected tentarNovamente(): void {
    this.carregar(this.paginaFalha);
  }

  // ── Rótulos ────────────────────────────────────────────────────────────────────

  protected rotuloConsulta(consulta: MinhaConsulta): string {
    return rotuloFaixa(consulta.inicio, consulta.fim);
  }

  protected diaDoMes(consulta: MinhaConsulta): string {
    return new Intl.DateTimeFormat('pt-BR', { day: '2-digit' }).format(new Date(consulta.inicio));
  }

  protected mesCurto(consulta: MinhaConsulta): string {
    return new Intl.DateTimeFormat('pt-BR', { month: 'short' })
      .format(new Date(consulta.inicio))
      .replace('.', '');
  }

  /** O ano só aparece no canhoto quando não é o corrente — o histórico atravessa anos. */
  protected anoSeOutro(consulta: MinhaConsulta): string | null {
    const ano = new Date(consulta.inicio).getFullYear();
    return ano === this.agora.getFullYear() ? null : String(ano);
  }

  protected rotuloStatus(consulta: MinhaConsulta): string {
    if (consulta.status === 'scheduled') return 'Agendada';
    if (consulta.status === 'cancelled') return 'Cancelada';
    if (consulta.status === 'completed') return 'Realizada';
    return consulta.status;
  }

  private ehFutura(consulta: MinhaConsulta): boolean {
    return new Date(consulta.inicio).getTime() >= this.agora.getTime();
  }

  private carregar(pagina: number): void {
    const anexar = pagina > 1;
    const busca = ++this.ultimaBusca;
    (anexar ? this.carregandoMais : this.carregando).set(true);
    this.erro.set(false);

    this.api
      .listarMeuHistorico(this.filtro(), pagina)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => {
          if (busca !== this.ultimaBusca) return;
          this.consultas.update((atuais) => (anexar ? [...atuais, ...resultado.itens] : resultado.itens));
          this.proximaPagina.set(resultado.temProximaPagina ? pagina + 1 : null);
          this.carregando.set(false);
          this.carregandoMais.set(false);
        },
        error: () => {
          if (busca !== this.ultimaBusca) return;
          this.paginaFalha = pagina;
          this.erro.set(true);
          this.carregando.set(false);
          this.carregandoMais.set(false);
        },
      });
  }
}
