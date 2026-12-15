import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { horaRelogio, mesmoDia, rotuloDiaLongo } from '../data-hora/data-hora';

/** Um atendimento na régua — o chamador decide quais entram (ex.: sem canceladas). */
export interface BlocoRegua {
  id: string;
  inicio: string;
  fim: string;
  titulo: string;
  realizada?: boolean;
}

interface BlocoPosicionado extends BlocoRegua {
  esquerda: number;
  largura: number;
  hora: string;
}

const HORA_PADRAO_INICIO = 8;
const HORA_PADRAO_FIM = 18;
const MINUTO = 60_000;

/**
 * Régua do dia — a assinatura da identidade "Hora marcada": as horas do dia
 * numa escala horizontal, os atendimentos como blocos na posição real e a
 * agulha âmbar do "agora" quando o dia exibido é hoje. A faixa padrão é
 * 08h–18h e se estende para caber qualquer atendimento. Só apresenta o que
 * recebe: nenhum dado é inferido (Premissa XI).
 */
@Component({
  selector: 'app-regua-do-dia',
  templateUrl: './regua-do-dia.html',
  styleUrl: './regua-do-dia.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReguaDoDia {
  readonly blocos = input.required<readonly BlocoRegua[]>();
  /** Dia exibido (calendário de quem lê). */
  readonly dia = input<Date>(new Date());
  /** Relógio injetável para teste; ausente, a régua acompanha o relógio real. */
  readonly agora = input<Date | null>(null);

  private readonly relogio = signal(new Date());

  protected readonly doDia = computed(() =>
    this.blocos().filter((bloco) => mesmoDia(new Date(bloco.inicio), this.dia())),
  );

  protected readonly faixa = computed(() => {
    let inicio = HORA_PADRAO_INICIO;
    let fim = HORA_PADRAO_FIM;
    for (const bloco of this.doDia()) {
      const comeco = new Date(bloco.inicio);
      const termino = new Date(bloco.fim);
      inicio = Math.min(inicio, comeco.getHours());
      const horaFim = mesmoDia(termino, comeco)
        ? termino.getHours() + (termino.getMinutes() > 0 ? 1 : 0)
        : 24;
      fim = Math.max(fim, horaFim);
    }
    return { inicio, fim };
  });

  protected readonly horas = computed(() => {
    const { inicio, fim } = this.faixa();
    return Array.from({ length: fim - inicio + 1 }, (_, i) => ({
      hora: inicio + i,
      esquerda: (i / (fim - inicio)) * 100,
    }));
  });

  protected readonly posicionados = computed<BlocoPosicionado[]>(() =>
    this.doDia().map((bloco) => {
      const inicio = this.percentual(new Date(bloco.inicio));
      const fim = this.percentual(new Date(bloco.fim));
      return {
        ...bloco,
        esquerda: inicio,
        largura: Math.max(fim - inicio, 1.5),
        hora: horaRelogio(bloco.inicio),
      };
    }),
  );

  /** Posição da agulha (0–100) ou nulo quando o agora não cai na faixa exibida. */
  protected readonly agulha = computed(() => {
    const agora = this.agora() ?? this.relogio();
    if (!mesmoDia(agora, this.dia())) {
      return null;
    }
    const posicao = this.percentual(agora);
    return posicao >= 0 && posicao <= 100 ? posicao : null;
  });

  protected readonly resumo = computed(() => {
    const total = this.doDia().length;
    const { inicio, fim } = this.faixa();
    const contagem =
      total === 0
        ? 'nenhum atendimento'
        : `${total} ${total === 1 ? 'atendimento' : 'atendimentos'}`;
    return `Régua de ${rotuloDiaLongo(this.dia())}: ${contagem} entre ${inicio}h e ${fim}h`;
  });

  constructor() {
    const id = setInterval(() => this.relogio.set(new Date()), MINUTO);
    inject(DestroyRef).onDestroy(() => clearInterval(id));
  }

  private percentual(instante: Date): number {
    const { inicio, fim } = this.faixa();
    const base = new Date(this.dia());
    base.setHours(inicio, 0, 0, 0);
    const total = (fim - inicio) * 60 * MINUTO;
    return ((instante.getTime() - base.getTime()) / total) * 100;
  }
}
