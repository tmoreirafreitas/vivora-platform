import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EntradaProntuario } from '../entrada-prontuario/entrada-prontuario';
import { ItemDoProntuario, RegistroApiService } from '../services/registro-api.service';

/**
 * O que foi registrado numa consulta realizada, lido pelo próprio paciente (HU-015 AC4): o
 * registro daquele atendimento e os pedidos de exames ligados a ele, com autor e data. O
 * servidor recorta pela consulta e responde 404 se ela não for do titular.
 */
@Component({
  selector: 'app-atendimento-registrado',
  templateUrl: './atendimento-registrado.html',
  styleUrl: './atendimento-registrado.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EntradaProntuario],
})
export class AtendimentoRegistrado {
  private readonly api = inject(RegistroApiService);
  private readonly destruir = inject(DestroyRef);

  readonly consultaId = input.required<string>();

  protected readonly itens = signal<ItemDoProntuario[]>([]);
  protected readonly carregando = signal(false);
  protected readonly erro = signal(false);
  protected readonly proximaPagina = signal<number | null>(null);

  private paginaFalha = 1;

  constructor() {
    effect(() => {
      const consultaId = this.consultaId();
      untracked(() => {
        this.itens.set([]);
        this.carregar(consultaId, 1);
      });
    });
  }

  protected mostrarMais(): void {
    const pagina = this.proximaPagina();
    if (pagina !== null && !this.carregando()) {
      this.carregar(this.consultaId(), pagina);
    }
  }

  protected tentarNovamente(): void {
    this.carregar(this.consultaId(), this.paginaFalha);
  }

  private carregar(consultaId: string, pagina: number): void {
    this.carregando.set(true);
    this.erro.set(false);
    this.api
      .listarMeuProntuario(consultaId, pagina)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => {
          this.itens.update((atuais) => (pagina > 1 ? [...atuais, ...resultado.itens] : resultado.itens));
          this.proximaPagina.set(resultado.temProximaPagina ? pagina + 1 : null);
          this.carregando.set(false);
        },
        error: () => {
          this.paginaFalha = pagina;
          this.erro.set(true);
          this.carregando.set(false);
        },
      });
  }
}
