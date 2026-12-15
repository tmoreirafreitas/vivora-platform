import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ItemDoProntuario } from '../services/registro-api.service';
import { rotuloDiaLongo, rotuloFaixa } from '../../../shared/data-hora/data-hora';

/**
 * Uma entrada do prontuário lida pelo próprio paciente (HU-015 AC2/AC4): registro de
 * atendimento ou pedido de exames, com autor e data, e o texto exatamente como o profissional
 * escreveu — a apresentação ajuda a ler, nunca reescreve o conteúdo. O pedido vinculado diz de
 * qual atendimento nasceu, exceto quando a entrada já aparece dentro daquele atendimento.
 */
@Component({
  selector: 'app-entrada-prontuario',
  templateUrl: './entrada-prontuario.html',
  styleUrl: './entrada-prontuario.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EntradaProntuario {
  readonly item = input.required<ItemDoProntuario>();
  /** Falso quando a entrada está dentro do próprio atendimento de origem. */
  readonly mostrarAtendimento = input(true);

  protected readonly ehPedido = computed(() => this.item().tipo === 'pedido-exames');

  protected readonly atendimento = computed(() => {
    const { consultaInicio, consultaFim } = this.item();
    return consultaInicio && consultaFim ? rotuloFaixa(consultaInicio, consultaFim) : null;
  });

  protected readonly criadoEm = computed(() => rotuloDiaLongo(this.item().criadoEm));

  /** Só aparece quando o autor editou depois de criar — transparência do que mudou. */
  protected readonly atualizadoEm = computed(() => {
    const { criadoEm, atualizadoEm } = this.item();
    return new Date(atualizadoEm).getTime() > new Date(criadoEm).getTime()
      ? rotuloDiaLongo(atualizadoEm)
      : null;
  });
}
