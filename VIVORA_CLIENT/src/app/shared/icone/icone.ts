import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * Ícones de linha do VIVORA (traço 1.75, grade 24) desenhados para a
 * identidade "Hora marcada" — sem biblioteca externa (Premissa XI [I]). Sempre
 * decorativos: quem nomeia a ação é o texto ao lado (aria-hidden fixo).
 */
export type NomeIcone =
  | 'inicio'
  | 'hoje'
  | 'busca'
  | 'consultas'
  | 'agenda'
  | 'disponibilidade'
  | 'perfil'
  | 'cadastro'
  | 'notificacoes'
  | 'validacao'
  | 'sair'
  | 'local'
  | 'relogio'
  | 'seta'
  | 'pacientes'
  | 'historico'
  | 'prontuario';

const TRACOS: Record<NomeIcone, string[]> = {
  inicio: ['M4 10.5 12 4l8 6.5', 'M6 9v10h12V9', 'M10 19v-5h4v5'],
  hoje: ['M12 3v2', 'M12 19v2', 'M3 12h2', 'M19 12h2', 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8Z'],
  busca: ['M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14Z', 'm20 20-4-4'],
  consultas: ['M5 6h14v14H5z', 'M5 10h14', 'M9 3v4', 'M15 3v4', 'm9.5 15 2 2 3.5-4'],
  agenda: ['M5 6h14v14H5z', 'M5 10h14', 'M9 3v4', 'M15 3v4', 'M8.5 14h3', 'M8.5 17h6'],
  disponibilidade: ['M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16Z', 'M12 8v4l3 2'],
  perfil: ['M4 6h16v12H4z', 'M9 10.5a1.5 1.5 0 1 0 0-3 1.5 1.5 0 0 0 0 3Z', 'M6.5 15c.6-1.6 1.5-2.5 2.5-2.5s1.9.9 2.5 2.5', 'M14 10h3', 'M14 13h3'],
  cadastro: ['M12 4a4 4 0 1 0 0 8 4 4 0 0 0 0-8Z', 'M5 20c1.2-3.5 3.8-5 7-5s5.8 1.5 7 5'],
  notificacoes: ['M6 16V11a6 6 0 1 1 12 0v5l1.5 2h-15Z', 'M10 20.5a2 2 0 0 0 4 0'],
  validacao: ['M12 3 5 6v5c0 4.5 3 8 7 10 4-2 7-5.5 7-10V6Z', 'm9 12 2 2 4-4'],
  sair: ['M14 4h5v16h-5', 'M10 8l-4 4 4 4', 'M6 12h10'],
  local: ['M12 21s7-6.2 7-11.5A7 7 0 0 0 5 9.5C5 14.8 12 21 12 21Z', 'M12 7.5a2 2 0 1 0 0 4 2 2 0 0 0 0-4Z'],
  relogio: ['M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16Z', 'M12 8v4h3'],
  seta: ['M5 12h14', 'm13 6 6 6-6 6'],
  pacientes: [
    'M9 5a3.5 3.5 0 1 0 0 7 3.5 3.5 0 0 0 0-7Z',
    'M3 20c.9-3.2 3.1-5 6-5s5.1 1.8 6 5',
    'M16 6.2a3 3 0 0 1 0 5.6',
    'M18 15.4c1.4.7 2.4 2.3 3 4.6',
  ],
  historico: ['M4.5 12a7.5 7.5 0 1 0 2.2-5.3', 'M4.5 4v3.5H8', 'M12 8v4l2.5 1.5'],
  prontuario: ['M6 3h8l4 4v14H6z', 'M14 3v4h4', 'M9 12h6', 'M9 16h4'],
};

@Component({
  selector: 'app-icone',
  template: `
    <svg
      viewBox="0 0 24 24"
      width="20"
      height="20"
      fill="none"
      stroke="currentColor"
      stroke-width="1.75"
      stroke-linecap="round"
      stroke-linejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      @for (d of tracos(); track d) {
        <path [attr.d]="d" />
      }
    </svg>
  `,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
      line-height: 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Icone {
  readonly nome = input.required<NomeIcone>();
  protected readonly tracos = computed(() => TRACOS[this.nome()]);
}
