import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { CartaoPerfilPublico } from '../cartao-perfil-publico/cartao-perfil-publico';
import { HorariosLivres } from '../../agendamento/horarios-livres/horarios-livres';
import {
  PerfilApiService,
  PerfilPublico as PerfilPublicoDados,
} from '../services/perfil-api.service';
import { extractProblem } from '../../../core/auth/problem';

/**
 * Visão pública do profissional (HU-004 AC2/AC3): rota anônima — paciente ou visitante
 * abre sem sessão e vê somente nome, especialidades e local. Perfil não publicado (ou
 * profissional inexistente) sai como não encontrado, sem distinguir os casos; falha de
 * conexão oferece nova tentativa em vez de uma tela muda. Publicado, a página é também
 * a vitrine de agendamento (HU-008): os horários livres vivem logo abaixo do cartão.
 */
@Component({
  selector: 'app-perfil-publico',
  templateUrl: './perfil-publico.html',
  styleUrl: './perfil-publico.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CartaoPerfilPublico, HorariosLivres, RouterLink],
})
export class PerfilPublico {
  private readonly api = inject(PerfilApiService);
  private readonly rota = inject(ActivatedRoute);
  private readonly destruir = inject(DestroyRef);

  protected readonly perfil = signal<PerfilPublicoDados | null>(null);
  protected readonly naoEncontrado = signal(false);
  protected readonly indisponivel = signal(false);
  protected readonly nomesEspecialidades = computed(
    () => this.perfil()?.especialidades.map((e) => e.nome) ?? [],
  );

  protected readonly profissionalId = signal<string | null>(null);

  constructor() {
    this.rota.paramMap
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe((params) => {
        this.profissionalId.set(params.get('id'));
        if (this.profissionalId()) {
          this.carregar(this.profissionalId()!);
        }
      });
  }

  protected tentarNovamente(): void {
    if (this.profissionalId()) {
      this.carregar(this.profissionalId()!);
    }
  }

  private carregar(id: string): void {
    this.perfil.set(null);
    this.naoEncontrado.set(false);
    this.indisponivel.set(false);
    this.api.obterPerfilPublico(id).subscribe({
      next: (perfil) => this.perfil.set(perfil),
      error: (falha) => {
        const problema = extractProblem(falha);
        if (problema && (problema.type === 'perfil-nao-encontrado' || problema.status === 404)) {
          this.naoEncontrado.set(true);
        } else {
          this.indisponivel.set(true);
        }
      },
    });
  }
}
