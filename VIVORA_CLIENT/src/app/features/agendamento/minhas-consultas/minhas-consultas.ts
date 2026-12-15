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
  AgendamentoApiService,
  ConsultaConfirmada,
  ConsultaEncerrada,
  HorarioLivre,
  MinhaConsulta,
} from '../services/agendamento-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { extractProblem } from '../../../core/auth/problem';
import { rotuloFaixa } from '../../../shared/data-hora/data-hora';

/**
 * Próximas consultas do paciente (HU-008 AC5 + HU-009 AC3 + HU-010): a lista do que foi
 * confirmado e do que o profissional já cancelou — nome do profissional, data/faixa e status
 * de cada horário, em ordem crescente de início. Só a conta do paciente vê a própria lista
 * (o endpoint é a autoridade; aqui o papel apenas decide o aviso da área, sem nenhuma chamada
 * para quem não é paciente). A consulta agendada oferece cancelar (confirmação inline na
 * própria linha) e remarcar (painel inline com os horários livres do mesmo profissional;
 * escolher confirma "Remarcar consulta" — o 409 tipado volta como alerta com o detalhe, os
 * livres recarregam e a consulta original segue no horário antigo). "Mostrar mais" anexa a
 * próxima página, no mesmo padrão dos bloqueios da HU-007.
 */
@Component({
  selector: 'app-minhas-consultas',
  templateUrl: './minhas-consultas.html',
  styleUrl: './minhas-consultas.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
})
export class MinhasConsultas {
  private readonly api = inject(AgendamentoApiService);
  protected readonly sessao = inject(SessionService);
  private readonly destruir = inject(DestroyRef);

  protected readonly consultas = signal<MinhaConsulta[]>([]);

  // Refatoração UX/UI §5.3: abas por situação sobre a lista já carregada e
  // detalhe expansível por consulta — apresentação, sem nova chamada.
  protected readonly filtro = signal<'todas' | 'scheduled' | 'cancelled'>('todas');
  protected readonly detalhesId = signal<string | null>(null);

  protected readonly totalAgendadas = computed(
    () => this.consultas().filter((consulta) => consulta.status === 'scheduled').length,
  );
  protected readonly totalCanceladas = computed(
    () => this.consultas().filter((consulta) => consulta.status === 'cancelled').length,
  );
  protected readonly consultasVisiveis = computed(() => {
    const filtro = this.filtro();
    return filtro === 'todas'
      ? this.consultas()
      : this.consultas().filter((consulta) => consulta.status === filtro);
  });
  protected readonly carregando = signal(false);
  protected readonly carregandoMais = signal(false);
  protected readonly erro = signal(false);
  protected readonly proximaPagina = signal<number | null>(null);
  protected readonly cancelamentoPendenteId = signal<string | null>(null);
  protected readonly acaoEmAndamentoId = signal<string | null>(null);
  protected readonly erroAcao = signal<string | null>(null);
  protected readonly avisoSucesso = signal<string | null>(null);
  protected readonly remarcandoId = signal<string | null>(null);
  protected readonly horariosLivres = signal<HorarioLivre[]>([]);
  protected readonly carregandoLivres = signal(false);
  protected readonly carregandoMaisLivres = signal(false);
  protected readonly erroLivres = signal(false);
  protected readonly proximaPaginaLivres = signal<number | null>(null);
  protected readonly slotSelecionado = signal<HorarioLivre | null>(null);

  private paginaFalha = 1;
  private paginaFalhaLivres = 1;
  private profissionalDoPainel: string | null = null;
  private consultasBuscadas = false;

  protected readonly ehPaciente = computed(
    () => this.sessao.user()?.papel === 'paciente',
  );

  constructor() {
    void this.sessao.bootstrap();
    // Uma busca por entrada na área: o papel chega com a renovação do arranque
    // ou com o login/cadastro que adotou a sessão — o efeito reage aos dois.
    effect(() => {
      const usuario = this.sessao.user();
      if (usuario?.papel !== 'paciente' || this.consultasBuscadas) {
        return;
      }
      this.consultasBuscadas = true;
      this.carregar(1, false);
    });
  }

  protected selecionarFiltro(filtro: 'todas' | 'scheduled' | 'cancelled'): void {
    this.filtro.set(filtro);
  }

  protected alternarDetalhes(consulta: MinhaConsulta): void {
    this.detalhesId.update((atual) => (atual === consulta.id ? null : consulta.id));
  }

  protected detalhesAbertos(consulta: MinhaConsulta): boolean {
    return this.detalhesId() === consulta.id;
  }

  /** Duração entre início e fim absolutos, em minutos arredondados. */
  protected rotuloDuracao(consulta: MinhaConsulta): string {
    const minutos = Math.round(
      (new Date(consulta.fim).getTime() - new Date(consulta.inicio).getTime()) / 60000,
    );
    return `${minutos} minutos`;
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

  // ── Cancelar (HU-010) ──────────────────────────────────────────────────────────

  protected pedirCancelamento(consulta: MinhaConsulta): void {
    if (this.acaoEmAndamentoId() !== null) {
      return;
    }
    this.prepararAcao();
    this.fecharPainel();
    this.cancelamentoPendenteId.set(consulta.id);
  }

  protected desistirCancelamento(): void {
    this.cancelamentoPendenteId.set(null);
    this.erroAcao.set(null);
  }

  protected confirmarCancelamento(): void {
    const consultaId = this.cancelamentoPendenteId();
    if (!consultaId || this.acaoEmAndamentoId() !== null) {
      return;
    }
    this.acaoEmAndamentoId.set(consultaId);
    this.erroAcao.set(null);
    this.avisoSucesso.set(null);

    this.api
      .cancelarMinhaConsulta(consultaId)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => this.concluirCancelamento(resultado),
        error: (falha) => this.falharCancelamento(falha),
      });
  }

  private concluirCancelamento(resultado: ConsultaEncerrada): void {
    this.consultas.update((atuais) =>
      atuais.map((consulta) =>
        consulta.id === resultado.id ? { ...consulta, status: resultado.status } : consulta,
      ),
    );
    this.acaoEmAndamentoId.set(null);
    this.cancelamentoPendenteId.set(null);
    this.avisoSucesso.set('Consulta cancelada. O horário voltou a ficar livre.');
  }

  private falharCancelamento(falha: unknown): void {
    this.acaoEmAndamentoId.set(null);
    const problema = extractProblem(falha);
    if (!problema) {
      // Sem resposta tipada (rede): a confirmação fica aberta para tentar de novo.
      this.erroAcao.set('Não foi possível concluir agora. Tente novamente em instantes.');
      return;
    }
    // Erro tipado do servidor: o estado real manda — fecha, avisa e recarrega a lista.
    this.cancelamentoPendenteId.set(null);
    this.erroAcao.set(problema.detail);
    this.carregar(1, false);
  }

  // ── Remarcar (HU-010) ──────────────────────────────────────────────────────────

  protected abrirRemarcacao(consulta: MinhaConsulta): void {
    if (this.acaoEmAndamentoId() !== null) {
      return;
    }
    this.prepararAcao();
    this.cancelamentoPendenteId.set(null);
    this.profissionalDoPainel = consulta.profissionalId;
    this.remarcandoId.set(consulta.id);
    this.slotSelecionado.set(null);
    this.horariosLivres.set([]);
    this.proximaPaginaLivres.set(null);
    this.carregarLivres(1, false);
  }

  protected fecharRemarcacao(): void {
    this.fecharPainel();
    this.erroAcao.set(null);
  }

  protected escolherHorario(horario: HorarioLivre): void {
    if (this.acaoEmAndamentoId() !== null) {
      return;
    }
    this.erroAcao.set(null);
    this.slotSelecionado.set(horario);
  }

  protected desistirEscolha(): void {
    this.slotSelecionado.set(null);
    this.erroAcao.set(null);
  }

  protected confirmarRemarcacao(): void {
    const consultaId = this.remarcandoId();
    const escolhido = this.slotSelecionado();
    if (!consultaId || !escolhido || this.acaoEmAndamentoId() !== null) {
      return;
    }
    this.acaoEmAndamentoId.set(consultaId);
    this.erroAcao.set(null);
    this.avisoSucesso.set(null);

    this.api
      .remarcarMinhaConsulta(consultaId, escolhido.inicio)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => this.concluirRemarcacao(resultado),
        error: (falha) => this.falharRemarcacao(falha),
      });
  }

  private concluirRemarcacao(resultado: ConsultaConfirmada): void {
    this.consultas.update((atuais) =>
      atuais.map((consulta) =>
        consulta.id === resultado.id
          ? { ...consulta, inicio: resultado.inicio, fim: resultado.fim, status: resultado.status }
          : consulta,
      ),
    );
    this.acaoEmAndamentoId.set(null);
    this.fecharPainel();
    this.avisoSucesso.set(
      `Consulta remarcada para ${rotuloFaixa(resultado.inicio, resultado.fim)}.`,
    );
  }

  private falharRemarcacao(falha: unknown): void {
    this.acaoEmAndamentoId.set(null);
    const problema = extractProblem(falha);
    if (!problema) {
      // Sem resposta tipada (rede): a escolha fica aberta para tentar de novo.
      this.erroAcao.set('Não foi possível concluir agora. Tente novamente em instantes.');
      return;
    }
    // Erro tipado (ex.: horário ocupado durante o fluxo): a escolha se desfaz, os livres
    // recarregam e a consulta original segue no horário antigo, intacta na lista.
    this.slotSelecionado.set(null);
    this.erroAcao.set(problema.detail);
    this.carregarLivres(1, false);
  }

  protected mostrarMaisLivres(): void {
    const pagina = this.proximaPaginaLivres();
    if (pagina !== null && !this.carregandoMaisLivres()) {
      this.carregarLivres(pagina, true);
    }
  }

  protected tentarNovamenteLivres(): void {
    this.carregarLivres(this.paginaFalhaLivres, this.paginaFalhaLivres > 1);
  }

  protected remarcando(consulta: MinhaConsulta): boolean {
    return this.remarcandoId() === consulta.id;
  }

  protected slotEstaSelecionado(horario: HorarioLivre): boolean {
    return this.slotSelecionado()?.inicio === horario.inicio;
  }

  protected emAcao(consulta: MinhaConsulta): boolean {
    return this.acaoEmAndamentoId() === consulta.id;
  }

  private prepararAcao(): void {
    this.erroAcao.set(null);
    this.avisoSucesso.set(null);
  }

  private fecharPainel(): void {
    this.remarcandoId.set(null);
    this.slotSelecionado.set(null);
    this.horariosLivres.set([]);
    this.proximaPaginaLivres.set(null);
    this.profissionalDoPainel = null;
  }

  private carregarLivres(pagina: number, anexar: boolean): void {
    if (!this.profissionalDoPainel) {
      return;
    }
    if (anexar) {
      this.carregandoMaisLivres.set(true);
    } else {
      this.carregandoLivres.set(true);
    }
    this.erroLivres.set(false);

    this.api
      .listarHorariosLivres(this.profissionalDoPainel, pagina)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => {
          this.horariosLivres.update((atuais) =>
            anexar ? [...atuais, ...resultado.itens] : resultado.itens,
          );
          this.proximaPaginaLivres.set(resultado.temProximaPagina ? pagina + 1 : null);
          this.carregandoLivres.set(false);
          this.carregandoMaisLivres.set(false);
        },
        error: () => {
          this.paginaFalhaLivres = pagina;
          this.erroLivres.set(true);
          this.carregandoLivres.set(false);
          this.carregandoMaisLivres.set(false);
        },
      });
  }

  // ── Rótulos ────────────────────────────────────────────────────────────────────

  /** Data e faixa de relógio da consulta, no fuso de quem lê (instante absoluto). */
  protected rotuloConsulta(consulta: MinhaConsulta): string {
    return rotuloFaixa(consulta.inicio, consulta.fim);
  }

  /** Rótulo do botão de horário livre: dia abreviado + faixa, no fuso de quem lê. */
  protected rotuloHorarioLivre(horario: HorarioLivre): string {
    return rotuloFaixa(horario.inicio, horario.fim);
  }

  /** Canhoto do bilhete: dia do mês e mês abreviado no fuso de quem lê. */
  protected diaDoMes(consulta: MinhaConsulta): string {
    return new Intl.DateTimeFormat('pt-BR', { day: '2-digit' }).format(new Date(consulta.inicio));
  }

  protected mesCurto(consulta: MinhaConsulta): string {
    return new Intl.DateTimeFormat('pt-BR', { month: 'short' })
      .format(new Date(consulta.inicio))
      .replace('.', '');
  }

  protected rotuloStatus(consulta: MinhaConsulta): string {
    if (consulta.status === 'scheduled') return 'Agendada';
    if (consulta.status === 'cancelled') return 'Cancelada';
    if (consulta.status === 'completed') return 'Realizada';
    return consulta.status;
  }

  private carregar(pagina: number, anexar: boolean): void {
    if (anexar) {
      this.carregandoMais.set(true);
    } else {
      this.carregando.set(true);
    }
    this.erro.set(false);

    this.api
      .listarMinhasConsultas(pagina)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => {
          this.consultas.update((atuais) =>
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

