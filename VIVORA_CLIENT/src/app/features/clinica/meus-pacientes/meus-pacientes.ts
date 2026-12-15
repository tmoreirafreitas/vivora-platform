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
import { RouterLink } from '@angular/router';
import { Subject, Subscription, debounceTime, distinctUntilChanged, map } from 'rxjs';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import {
  PacienteVinculado,
  RegistroApiService,
} from '../services/registro-api.service';
import { SessionService } from '../../../core/auth/session.service';

/** Espera entre a digitação e a busca no servidor — uma chamada por pausa, não por tecla. */
const ESPERA_BUSCA_MS = 300;

/**
 * "Meus pacientes" (HU-013 AC4): só quem tem vínculo de atendimento com o profissional,
 * da consulta mais recente do par à mais antiga, cada linha levando ao prontuário. A
 * busca por nome é do servidor (sem acento nem caixa); a página seguinte é anexada. Como
 * a ordem é temporal, quem tem consulta marcada vem no topo — a linha do "hoje" marca a
 * passagem para quem já foi atendido. Só a conta do profissional chama a API; o endpoint
 * segue sendo a autoridade.
 */
@Component({
  selector: 'app-meus-pacientes',
  templateUrl: './meus-pacientes.html',
  styleUrl: './meus-pacientes.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, InputTextModule],
})
export class MeusPacientes {
  private readonly api = inject(RegistroApiService);
  protected readonly sessao = inject(SessionService);
  private readonly destruir = inject(DestroyRef);
  private readonly digitacao = new Subject<string>();

  protected readonly pacientes = signal<PacienteVinculado[]>([]);
  protected readonly total = signal(0);
  protected readonly termo = signal('');
  protected readonly filtro = signal('');
  protected readonly carregando = signal(true);
  protected readonly carregandoMais = signal(false);
  protected readonly erro = signal(false);
  protected readonly proximaPagina = signal<number | null>(null);

  private iniciado = false;
  private paginaPendente = 1;
  // Carga em curso: uma nova carga cancela a anterior — página antiga de um filtro
  // trocado nunca é anexada à lista nova.
  private requisicao?: Subscription;
  private readonly agora = Date.now();

  protected readonly ehProfissional = computed(
    () => this.sessao.user()?.papel === 'profissional',
  );

  /** Posição do primeiro já atendido, quando há consulta marcada antes dele; senão -1. */
  protected readonly posicaoDoHoje = computed(() => {
    const lista = this.pacientes();
    const primeiroPassado = lista.findIndex((p) => !this.ehFutura(p));
    return primeiroPassado > 0 ? primeiroPassado : -1;
  });

  protected readonly rotuloTotal = computed(() => {
    const total = this.total();
    return total === 1 ? '1 paciente' : `${total} pacientes`;
  });

  constructor() {
    this.digitacao
      .pipe(
        map((texto) => texto.trim()),
        debounceTime(ESPERA_BUSCA_MS),
        distinctUntilChanged(),
        takeUntilDestroyed(this.destruir),
      )
      .subscribe((nome) => {
        this.filtro.set(nome);
        this.carregar(1);
      });

    void this.sessao.bootstrap();
    // Uma carga por entrada na área: o papel chega com a renovação do arranque ou com
    // o login que adotou a sessão — o efeito reage aos dois.
    effect(() => {
      if (this.ehProfissional() && !this.iniciado) {
        this.iniciado = true;
        this.carregar(1);
      }
    });
  }

  protected aoDigitar(evento: Event): void {
    const valor = (evento.target as HTMLInputElement).value;
    this.termo.set(valor);
    this.digitacao.next(valor);
  }

  protected limparBusca(): void {
    this.termo.set('');
    this.digitacao.next('');
  }

  protected mostrarMais(): void {
    const proxima = this.proximaPagina();
    if (proxima !== null) {
      this.carregar(proxima);
    }
  }

  protected tentarNovamente(): void {
    this.carregar(this.paginaPendente);
  }

  protected ehFutura(paciente: PacienteVinculado): boolean {
    return (
      paciente.consultaMaisRecenteInicio !== null &&
      new Date(paciente.consultaMaisRecenteInicio).getTime() > this.agora
    );
  }

  protected rotuloConsulta(paciente: PacienteVinculado): string {
    if (paciente.consultaMaisRecenteInicio === null) {
      return 'Sem consulta registrada';
    }
    const instante = new Date(paciente.consultaMaisRecenteInicio);
    if (this.ehFutura(paciente)) {
      const quando = new Intl.DateTimeFormat('pt-BR', {
        weekday: 'short',
        day: 'numeric',
        month: 'short',
        hour: '2-digit',
        minute: '2-digit',
      }).format(instante);
      return `Próxima consulta em ${quando}`;
    }
    const quando = new Intl.DateTimeFormat('pt-BR', {
      day: 'numeric',
      month: 'short',
      year: 'numeric',
    }).format(instante);
    return `Última consulta em ${quando}`;
  }

  protected rotuloRegistros(total: number): string {
    if (total === 0) {
      return 'Nenhum registro no prontuário';
    }
    return total === 1 ? '1 registro no prontuário' : `${total} registros no prontuário`;
  }

  private carregar(pagina: number): void {
    const primeira = pagina === 1;
    this.paginaPendente = pagina;
    this.erro.set(false);
    (primeira ? this.carregando : this.carregandoMais).set(true);

    this.requisicao?.unsubscribe();
    this.requisicao = this.api
      .listarMeusPacientes(this.filtro(), pagina)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resposta) => {
          this.pacientes.update((atuais) =>
            primeira ? resposta.itens : [...atuais, ...resposta.itens],
          );
          this.total.set(resposta.totalRegistros);
          this.proximaPagina.set(resposta.temProximaPagina ? resposta.pagina + 1 : null);
          this.carregando.set(false);
          this.carregandoMais.set(false);
        },
        error: () => {
          this.erro.set(true);
          this.carregando.set(false);
          this.carregandoMais.set(false);
        },
      });
  }
}
