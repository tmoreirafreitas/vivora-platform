import {
  ChangeDetectionStrategy,
  Component,
  inject,
  signal,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { CartaoPerfilPublico } from '../../perfil/cartao-perfil-publico/cartao-perfil-publico';
import {
  AuthApiService,
  EspecialidadeResumo,
} from '../../auth/services/auth-api.service';
import {
  BuscaApiService,
  PaginaProfissionaisEncontrados,
  ProfissionalEncontrado,
} from '../services/busca-api.service';
import { AgendamentoApiService } from '../../agendamento/services/agendamento-api.service';
import { rotuloFaixa } from '../../../shared/data-hora/data-hora';
import { ButtonModule } from '@openng/optimus-ui/button';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { DestroyRef } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

/**
 * Busca pública de profissionais (HU-006): o paciente ou visitante escolhe a
 * especialidade (obrigatória), pode refinar pela cidade ou região e vê os
 * profissionais publicados em cartões — os mesmos da página pública, com link para
 * abri-la. Nenhuma sessão é exigida (AC5): o login só será pedido ao agendar (HU-008).
 * Sem resultado, o estado vazio orienta ajustar os filtros (AC6); falha de conexão
 * oferece nova tentativa em vez de uma tela muda.
 */
@Component({
  selector: 'app-buscar-profissionais',
  templateUrl: './buscar-profissionais.html',
  styleUrl: './buscar-profissionais.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CartaoPerfilPublico, RouterLink, ReactiveFormsModule, ButtonModule, InputTextModule],
})
export class BuscarProfissionais {
  private readonly buscaApi = inject(BuscaApiService);
  private readonly authApi = inject(AuthApiService);
  private readonly agendamentoApi = inject(AgendamentoApiService);
  private readonly destruir = inject(DestroyRef);
  private readonly fb = inject(FormBuilder);

  /** Primeiro horário livre de cada profissional da página (§7.1), quando houver. */
  protected readonly proximosHorarios = signal<ReadonlyMap<string, string>>(new Map());

  protected readonly especialidades = signal<EspecialidadeResumo[]>([]);
  protected readonly catalogoCarregando = signal(false);
  protected readonly catalogoErro = signal(false);
  protected readonly paginaResposta =
    signal<PaginaProfissionaisEncontrados | null>(null);
  protected readonly carregando = signal(false);
  protected readonly erroBusca = signal(false);
  protected readonly buscou = signal(false);
  protected readonly tentouBuscar = signal(false);

  /**
   * Filtros da última busca executada (grupo reativo para o ngSubmit existir):
   * a paginação e a nova tentativa repetem o que foi buscado, não o que o
   * formulário mostra depois de editado.
   */
  protected readonly formulario = this.fb.nonNullable.group({
    especialidadeId: ['', Validators.required],
    localidade: [''],
  });

  private ultimaEspecialidadeId = '';
  private ultimaLocalidade: string | null = null;

  constructor() {
    this.carregarCatalogo();
  }

  protected aoBuscar(): void {
    this.tentouBuscar.set(true);
    if (this.formulario.controls.especialidadeId.invalid) {
      return;
    }
    this.ultimaEspecialidadeId = this.formulario.controls.especialidadeId.value;
    this.ultimaLocalidade = this.formulario.controls.localidade.value.trim() || null;
    this.executarBusca(1);
  }

  protected carregarCatalogo(): void {
    this.catalogoCarregando.set(true);
    this.catalogoErro.set(false);
    this.authApi.listarEspecialidades().subscribe({
      next: (pagina) => {
        this.especialidades.set(pagina.itens);
        this.catalogoCarregando.set(false);
      },
      error: () => {
        this.catalogoCarregando.set(false);
        this.catalogoErro.set(true);
      },
    });
  }

  protected tentarNovamenteBusca(): void {
    this.executarBusca(this.paginaResposta()?.pagina ?? 1);
  }

  protected paginaAnterior(): void {
    const atual = this.paginaResposta();
    if (atual && atual.pagina > 1 && !this.carregando()) {
      this.executarBusca(atual.pagina - 1);
    }
  }

  protected proximaPagina(): void {
    const atual = this.paginaResposta();
    if (atual && atual.temProximaPagina && !this.carregando()) {
      this.executarBusca(atual.pagina + 1);
    }
  }

  protected erroEspecialidade(): string | null {
    if (!this.tentouBuscar() || this.formulario.controls.especialidadeId.valid) {
      return null;
    }
    return 'Escolha uma especialidade para buscar.';
  }

  protected nomesEspecialidades(profissional: ProfissionalEncontrado): string[] {
    return profissional.especialidades.map((especialidade) => especialidade.nome);
  }

  protected proximoHorarioDe(profissionalId: string): string | null {
    return this.proximosHorarios().get(profissionalId) ?? null;
  }

  /** Um horário por profissional da página; falha omite a linha (nunca inventa). */
  private carregarProximosHorarios(itens: ProfissionalEncontrado[]): void {
    this.proximosHorarios.set(new Map());
    for (const item of itens) {
      this.agendamentoApi
        .listarHorariosLivres(item.profissionalId, 1, 1)
        .pipe(takeUntilDestroyed(this.destruir))
        .subscribe({
          next: (pagina) => {
            const primeiro = pagina.itens[0];
            if (primeiro) {
              this.proximosHorarios.update((atuais) =>
                new Map(atuais).set(
                  item.profissionalId,
                  rotuloFaixa(primeiro.inicio, primeiro.fim),
                ),
              );
            }
          },
          error: () => undefined,
        });
    }
  }

  protected textoContagem(pagina: PaginaProfissionaisEncontrados): string {
    const total = pagina.totalRegistros;
    return total === 1
      ? '1 profissional encontrado'
      : `${total} profissionais encontrados`;
  }

  private executarBusca(pagina: number): void {
    this.buscou.set(true);
    this.carregando.set(true);
    this.erroBusca.set(false);
    this.buscaApi
      .buscar(this.ultimaEspecialidadeId, this.ultimaLocalidade, pagina)
      .subscribe({
        next: (resposta) => {
          this.paginaResposta.set(resposta);
          this.carregando.set(false);
          this.carregarProximosHorarios(resposta.itens);
        },
        error: () => {
          this.carregando.set(false);
          this.erroBusca.set(true);
        },
      });
  }
}

