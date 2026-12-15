import {
  ChangeDetectionStrategy,
  Component,
  computed,
  input,
  signal,
} from '@angular/core';
import { MapaLocalizacao } from '../../../shared/mapa-localizacao/mapa-localizacao';

/**
 * Cartão do perfil público do profissional (HU-004 AC2/AC5): somente nome,
 * especialidades e local único — o que o paciente vê. Apresentacional puro: a mesma
 * peça renderiza a página pública e a prévia da tela de edição, para o dono conferir
 * exatamente a apresentação pública (com os dados ainda incompletos do formulário, os
 * vazios dizem isso em texto, nunca em cor apenas).
 *
 * Refatoração UX/UI §7: na página pública (`expandirLocal`), o local começa
 * recolhido em cidade/região e expande para o endereço completo com o mapa
 * (Leaflet); na busca e na prévia, endereço resumido em texto, como antes.
 * `verificado` e `proximoHorario` são fatos do pai (publicado na busca; o
 * primeiro horário livre consultado) — o cartão não busca nada.
 */
@Component({
  selector: 'app-cartao-perfil-publico',
  templateUrl: './cartao-perfil-publico.html',
  styleUrl: './cartao-perfil-publico.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MapaLocalizacao],
})
export class CartaoPerfilPublico {
  // Públicos por contrato: são a API de ligação do pai (página pública e prévia).
  readonly nome = input('');
  readonly especialidades = input<string[]>([]);
  readonly cidade = input<string | null>(null);
  readonly regiao = input<string | null>(null);
  readonly endereco = input<string | null>(null);
  readonly verificado = input(false);
  readonly expandirLocal = input(false);
  readonly proximoHorario = input<string | null>(null);

  protected readonly localExpandido = signal(false);

  protected alternarLocal(): void {
    this.localExpandido.update((atual) => !atual);
  }

  /** "Cidade · Região" num texto só (a região é complemento, nunca linha própria). */
  protected readonly textoLocal = computed(() => {
    const cidade = this.cidade() ?? '';
    const regiao = this.regiao();
    return regiao ? `${cidade} · ${regiao}` : cidade;
  });

  /** Endereço completo consultado no geocodificador (só quando expandido). */
  protected readonly enderecoParaMapa = computed(() =>
    [this.endereco(), this.cidade(), this.regiao()]
      .filter((parte) => !!parte)
      .join(', '),
  );
}
