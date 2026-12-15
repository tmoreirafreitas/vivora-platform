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
import {
  NotificacoesApiService,
  Notificacao,
} from '../services/notificacoes-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { extractProblem } from '../../../core/auth/problem';

/**
 * Central de notificações (HU-011 AC4): as mensagens do dono em ordem cronológica (mais
 * recentes primeiro), com lida/não lida sempre em texto — nunca só cor — e marcação individual
 * ou em lote. Paciente e profissional têm central; o administrador vê o aviso da área sem
 * nenhuma chamada (o endpoint é a autoridade e responde 403 para ele). "Mostrar mais" anexa a
 * próxima página, no mesmo padrão das consultas da HU-008.
 */
@Component({
  selector: 'app-central-notificacoes',
  templateUrl: './central-notificacoes.html',
  styleUrl: './central-notificacoes.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
})
export class CentralNotificacoes {
  private readonly api = inject(NotificacoesApiService);
  protected readonly sessao = inject(SessionService);
  private readonly destruir = inject(DestroyRef);

  protected readonly notificacoes = signal<Notificacao[]>([]);
  protected readonly carregando = signal(false);
  protected readonly carregandoMais = signal(false);
  protected readonly erro = signal(false);
  protected readonly proximaPagina = signal<number | null>(null);
  protected readonly marcandoId = signal<string | null>(null);
  protected readonly marcandoTodas = signal(false);
  protected readonly erroAcao = signal<string | null>(null);
  protected readonly avisoSucesso = signal<string | null>(null);

  private paginaFalha = 1;
  private centralBuscada = false;

  protected readonly temCentral = computed(() => {
    const papel = this.sessao.user()?.papel;
    return papel === 'paciente' || papel === 'profissional';
  });

  protected readonly naoLidas = computed(
    () => this.notificacoes().filter((n) => !n.lida).length,
  );

  constructor() {
    void this.sessao.bootstrap();
    // Uma busca por entrada na área: o papel chega com a renovação do arranque
    // ou com o login/cadastro que adotou a sessão — o efeito reage aos dois.
    effect(() => {
      if (!this.temCentral() || this.centralBuscada) {
        return;
      }
      this.centralBuscada = true;
      this.carregar(1, false);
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

  protected marcarComoLida(notificacao: Notificacao): void {
    if (this.marcandoId() !== null || this.marcandoTodas()) {
      return;
    }
    this.marcandoId.set(notificacao.id);
    this.erroAcao.set(null);
    this.avisoSucesso.set(null);

    this.api
      .marcarLida(notificacao.id)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => {
          this.notificacoes.update((atuais) =>
            atuais.map((n) => (n.id === resultado.id ? resultado : n)),
          );
          this.marcandoId.set(null);
        },
        error: (falha) => this.falharAcao(falha),
      });
  }

  protected marcarTodasComoLidas(): void {
    if (this.marcandoTodas() || this.marcandoId() !== null) {
      return;
    }
    this.marcandoTodas.set(true);
    this.erroAcao.set(null);
    this.avisoSucesso.set(null);

    this.api
      .marcarTodasLidas()
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => {
          this.notificacoes.update((atuais) =>
            atuais.map((n) => ({ ...n, lida: true })),
          );
          this.marcandoTodas.set(false);
          this.avisoSucesso.set(
            resultado.marcadas === 1
              ? '1 mensagem marcada como lida.'
              : `${resultado.marcadas} mensagens marcadas como lidas.`,
          );
        },
        error: (falha) => this.falharAcao(falha),
      });
  }

  protected rotuloQuando(notificacao: Notificacao): string {
    return rotuloQuando(notificacao.quando);
  }

  protected emMarcacao(notificacao: Notificacao): boolean {
    return this.marcandoId() === notificacao.id;
  }

  private falharAcao(falha: unknown): void {
    this.marcandoId.set(null);
    this.marcandoTodas.set(false);
    const problema = extractProblem(falha);
    if (!problema) {
      // Sem resposta tipada (rede): o estado local fica como está para tentar de novo.
      this.erroAcao.set('Não foi possível concluir agora. Tente novamente em instantes.');
      return;
    }
    // Erro tipado: o estado real manda — avisa e recarrega a central do início.
    this.erroAcao.set(problema.detail);
    this.carregar(1, false);
  }

  private carregar(pagina: number, anexar: boolean): void {
    if (anexar) {
      this.carregandoMais.set(true);
    } else {
      this.carregando.set(true);
    }
    this.erro.set(false);

    this.api
      .listar(pagina)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => {
          this.notificacoes.update((atuais) =>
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

/** Dia abreviado + hora do vencimento efetivo, no fuso de quem lê (instante absoluto). */
function rotuloQuando(iso: string): string {
  const instante = new Date(iso);
  const dia = new Intl.DateTimeFormat('pt-BR', {
    weekday: 'short',
    day: '2-digit',
    month: 'short',
  }).format(instante);
  const hora = new Intl.DateTimeFormat('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(instante);
  return `${dia} · ${hora}`;
}
