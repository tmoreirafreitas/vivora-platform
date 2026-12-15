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
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { RouterLink } from '@angular/router';
import {
  AgendamentoApiService,
  ConsultaDaAgenda,
  ConsultaEncerrada,
} from '../services/agendamento-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { extractProblem } from '../../../core/auth/problem';
import { BlocoRegua, ReguaDoDia } from '../../../shared/regua-do-dia/regua-do-dia';

type TipoEncerramento = 'cancelar' | 'realizar';

export type VistaAgenda = 'lista' | 'dia' | 'semana';

interface ConfirmacaoEncerramento {
  consultaId: string;
  tipo: TipoEncerramento;
}

interface GrupoDoDia {
  chave: string;
  rotulo: string;
  itens: ConsultaDaAgenda[];
}

/**
 * Agenda futura do profissional (HU-009): as consultas a partir de agora agrupadas por data,
 * com paciente, horário e status. Só a conta do profissional vê a própria agenda (o endpoint
 * é a autoridade; aqui o papel apenas decide o aviso da área, sem nenhuma chamada para quem
 * não é profissional). Cancelar e marcar realizada pedem confirmação inline na própria
 * linha; o desfecho do servidor manda no status exibido — erro tipado volta como alerta com
 * o detalhe e a agenda recarrega. "Mostrar mais" anexa a próxima página.
 */
@Component({
  selector: 'app-minha-agenda',
  templateUrl: './minha-agenda.html',
  styleUrl: './minha-agenda.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, NgTemplateOutlet, InputTextModule, ReguaDoDia],
})
export class MinhaAgenda {
  private readonly api = inject(AgendamentoApiService);
  protected readonly sessao = inject(SessionService);
  private readonly destruir = inject(DestroyRef);

  protected readonly consultas = signal<ConsultaDaAgenda[]>([]);
  protected readonly carregando = signal(false);
  protected readonly carregandoMais = signal(false);
  protected readonly erro = signal(false);
  protected readonly proximaPagina = signal<number | null>(null);
  protected readonly confirmacao = signal<ConfirmacaoEncerramento | null>(null);
  protected readonly encerrandoId = signal<string | null>(null);
  protected readonly erroAcao = signal<string | null>(null);
  protected readonly avisoSucesso = signal<string | null>(null);

  private paginaFalha = 1;
  private agendaBuscada = false;

  protected readonly ehProfissional = computed(
    () => this.sessao.user()?.papel === 'profissional',
  );

  // Refatoração UX/UI §6.2: vistas lista/dia/semana sobre a lista futura já
  // carregada (o contrato não filtra por data no servidor — "mostrar mais"
  // anexa páginas e as vistas enxergam o conjunto anexado).
  protected readonly vista = signal<VistaAgenda>('lista');
  protected readonly dataReferencia = signal(dataLocalIso(new Date()));

  protected readonly consultasDoDia = computed(() =>
    this.consultas().filter(
      (consulta) =>
        chaveDoDiaLocal(this.dataReferencia()) === chaveDoDia(consulta.inicio),
    ),
  );

  protected readonly diasDaSemana = computed<GrupoDoDia[]>(() => {
    const inicio = dataLocal(this.dataReferencia());
    return Array.from({ length: 7 }, (_, indice) => {
      const dia = new Date(inicio);
      dia.setDate(dia.getDate() + indice);
      const chave = chaveDoDia(dia.toISOString());
      return {
        chave,
        rotulo: rotuloDoDia(dia.toISOString()),
        itens: this.consultas().filter(
          (consulta) => chaveDoDia(consulta.inicio) === chave,
        ),
      };
    });
  });

  protected readonly diaSelecionado = computed(() => dataLocal(this.dataReferencia()));

  /** Régua do dia escolhido: canceladas liberaram o horário e ficam fora. */
  protected readonly blocosDoDia = computed<BlocoRegua[]>(() =>
    this.consultasDoDia()
      .filter((consulta) => consulta.status !== 'cancelled')
      .map((consulta) => ({
        id: consulta.id,
        inicio: consulta.inicio,
        fim: consulta.fim,
        titulo: consulta.pacienteNome,
        realizada: consulta.status === 'completed',
      })),
  );

  protected readonly rotuloDiaSelecionado = computed(() =>
    rotuloDoDia(dataLocal(this.dataReferencia()).toISOString()),
  );

  protected readonly grupos = computed<GrupoDoDia[]>(() => {
    const porDia = new Map<string, ConsultaDaAgenda[]>();
    for (const consulta of this.consultas()) {
      const chave = chaveDoDia(consulta.inicio);
      const itens = porDia.get(chave) ?? [];
      itens.push(consulta);
      porDia.set(chave, itens);
    }
    return [...porDia].map(([chave, itens]) => ({
      chave,
      rotulo: rotuloDoDia(itens[0].inicio),
      itens,
    }));
  });

  constructor() {
    void this.sessao.bootstrap();
    // Uma busca por entrada na área: o papel chega com a renovação do arranque
    // ou com o login/cadastro que adotou a sessão — o efeito reage aos dois.
    effect(() => {
      const usuario = this.sessao.user();
      if (usuario?.papel !== 'profissional' || this.agendaBuscada) {
        return;
      }
      this.agendaBuscada = true;
      this.carregar(1, false);
    });
  }

  protected selecionarVista(vista: VistaAgenda): void {
    this.vista.set(vista);
  }

  protected aoAlterarData(evento: Event): void {
    const valor = (evento.target as HTMLInputElement).value;
    if (valor) {
      this.dataReferencia.set(valor);
    }
  }

  protected pedirCancelamento(consulta: ConsultaDaAgenda): void {
    this.pedirEncerramento(consulta, 'cancelar');
  }

  protected pedirRealizacao(consulta: ConsultaDaAgenda): void {
    this.pedirEncerramento(consulta, 'realizar');
  }

  protected desistir(): void {
    this.confirmacao.set(null);
  }

  protected confirmarEncerramento(): void {
    const confirmacao = this.confirmacao();
    if (!confirmacao || this.encerrandoId() !== null) {
      return;
    }
    this.encerrandoId.set(confirmacao.consultaId);
    this.erroAcao.set(null);
    this.avisoSucesso.set(null);

    const encerramento =
      confirmacao.tipo === 'cancelar'
        ? this.api.cancelarConsulta(confirmacao.consultaId)
        : this.api.marcarRealizada(confirmacao.consultaId);
    encerramento.pipe(takeUntilDestroyed(this.destruir)).subscribe({
      next: (resultado) => this.concluirEncerramento(confirmacao.tipo, resultado),
      error: (falha) => this.falharEncerramento(falha),
    });
  }

  protected confirmacaoDe(consulta: ConsultaDaAgenda, tipo: TipoEncerramento): boolean {
    const confirmacao = this.confirmacao();
    return confirmacao?.consultaId === consulta.id && confirmacao.tipo === tipo;
  }

  protected encerrando(consulta: ConsultaDaAgenda): boolean {
    return this.encerrandoId() === consulta.id;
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

  /** Faixa de relógio da consulta, no fuso de quem lê (instante absoluto). */
  protected rotuloFaixa(consulta: ConsultaDaAgenda): string {
    const horaInicio = new Intl.DateTimeFormat('pt-BR', {
      hour: '2-digit',
      minute: '2-digit',
    }).format(new Date(consulta.inicio));
    const horaFim = new Intl.DateTimeFormat('pt-BR', {
      hour: '2-digit',
      minute: '2-digit',
    }).format(new Date(consulta.fim));
    return `${horaInicio}–${horaFim}`;
  }

  protected rotuloStatus(consulta: ConsultaDaAgenda): string {
    if (consulta.status === 'scheduled') return 'Agendada';
    if (consulta.status === 'cancelled') return 'Cancelada';
    if (consulta.status === 'completed') return 'Realizada';
    return consulta.status;
  }

  private pedirEncerramento(consulta: ConsultaDaAgenda, tipo: TipoEncerramento): void {
    if (this.encerrandoId() !== null) {
      return;
    }
    this.erroAcao.set(null);
    this.avisoSucesso.set(null);
    this.confirmacao.set({ consultaId: consulta.id, tipo });
  }

  private concluirEncerramento(tipo: TipoEncerramento, resultado: ConsultaEncerrada): void {
    this.consultas.update((atuais) =>
      atuais.map((consulta) =>
        consulta.id === resultado.id ? { ...consulta, status: resultado.status } : consulta,
      ),
    );
    this.encerrandoId.set(null);
    this.confirmacao.set(null);
    this.avisoSucesso.set(
      tipo === 'cancelar'
        ? 'Consulta cancelada. O horário voltou a ficar livre.'
        : 'Consulta marcada como realizada.',
    );
  }

  private falharEncerramento(falha: unknown): void {
    this.encerrandoId.set(null);
    const problema = extractProblem(falha);
    if (!problema) {
      // Sem resposta tipada (rede): a confirmação fica aberta para tentar de novo.
      this.erroAcao.set('Não foi possível concluir agora. Tente novamente em instantes.');
      return;
    }
    // Erro tipado do servidor: o estado real manda — fecha, avisa e recarrega a agenda.
    this.confirmacao.set(null);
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
      .listarMinhaAgenda(pagina)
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

/** Data de calendário local (`yyyy-mm-dd`) de um instante, para o input de data. */
function dataLocalIso(instante: Date): string {
  const mes = String(instante.getMonth() + 1).padStart(2, '0');
  const dia = String(instante.getDate()).padStart(2, '0');
  return `${instante.getFullYear()}-${mes}-${dia}`;
}

/** Meia-noite local da data `yyyy-mm-dd` do input (sem deslocar por fuso). */
function dataLocal(iso: string): Date {
  const [ano, mes, dia] = iso.split('-').map(Number);
  return new Date(ano, (mes ?? 1) - 1, dia ?? 1);
}

/** Chave do dia no formato do input de data (a mesma de `chaveDoDia`). */
function chaveDoDiaLocal(iso: string): string {
  const [ano, mes, dia] = iso.split('-').map(Number);
  return `${ano}-${(mes ?? 1) - 1}-${dia ?? 1}`;
}

function chaveDoDia(inicioIso: string): string {
  const dia = new Date(inicioIso);
  return `${dia.getFullYear()}-${dia.getMonth()}-${dia.getDate()}`;
}

/** Cabeçalho do dia no agrupamento: dia da semana e data por extenso, no fuso de quem lê. */
function rotuloDoDia(inicioIso: string): string {
  const rotulo = new Intl.DateTimeFormat('pt-BR', {
    weekday: 'long',
    day: 'numeric',
    month: 'long',
  }).format(new Date(inicioIso));
  return rotulo.charAt(0).toUpperCase() + rotulo.slice(1);
}
