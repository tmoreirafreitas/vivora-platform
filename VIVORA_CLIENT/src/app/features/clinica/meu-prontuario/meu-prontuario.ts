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
import { EntradaProntuario } from '../entrada-prontuario/entrada-prontuario';
import { ItemDoProntuario, RegistroApiService } from '../services/registro-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { rotuloMesAno } from '../../../shared/data-hora/data-hora';

interface MesDoProntuario {
  rotulo: string;
  itens: ItemDoProntuario[];
}

/**
 * O prontuário do próprio paciente (HU-015 AC2): registros de atendimento e pedidos de exames
 * de todos os profissionais que o atendem, do mais recente ao mais antigo, com autor e data —
 * agrupados por mês para que o paciente se oriente no tempo. Leitura apenas: o paciente não
 * edita nada aqui. O titular vem do token; o papel só decide o aviso da área, sem chamada.
 */
@Component({
  selector: 'app-meu-prontuario',
  templateUrl: './meu-prontuario.html',
  styleUrl: './meu-prontuario.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EntradaProntuario],
})
export class MeuProntuario {
  private readonly api = inject(RegistroApiService);
  protected readonly sessao = inject(SessionService);
  private readonly destruir = inject(DestroyRef);

  protected readonly itens = signal<ItemDoProntuario[]>([]);
  protected readonly carregando = signal(false);
  protected readonly erro = signal(false);
  protected readonly proximaPagina = signal<number | null>(null);

  protected readonly ehPaciente = computed(() => this.sessao.user()?.papel === 'paciente');

  /** A API já entrega em ordem decrescente; agrupar só junta vizinhos do mesmo mês. */
  protected readonly meses = computed(() =>
    this.itens().reduce<MesDoProntuario[]>((meses, item) => {
      const rotulo = rotuloMesAno(item.criadoEm);
      const ultimo = meses.at(-1);
      if (ultimo?.rotulo === rotulo) {
        ultimo.itens.push(item);
      } else {
        meses.push({ rotulo, itens: [item] });
      }
      return meses;
    }, []),
  );

  private paginaFalha = 1;
  private prontuarioBuscado = false;

  constructor() {
    void this.sessao.bootstrap();
    effect(() => {
      if (this.sessao.user()?.papel !== 'paciente' || this.prontuarioBuscado) {
        return;
      }
      this.prontuarioBuscado = true;
      this.carregar(1);
    });
  }

  protected mostrarMais(): void {
    const pagina = this.proximaPagina();
    if (pagina !== null && !this.carregando()) {
      this.carregar(pagina);
    }
  }

  protected tentarNovamente(): void {
    this.carregar(this.paginaFalha);
  }

  private carregar(pagina: number): void {
    this.carregando.set(true);
    this.erro.set(false);
    this.api
      .listarMeuProntuario(null, pagina)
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
