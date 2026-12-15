import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
  WritableSignal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { RegistroApiService, SalvarPedidoExames } from '../services/registro-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { extractProblem } from '../../../core/auth/problem';
import { Problema } from '../../../core/auth/models';
import { rotuloFaixa } from '../../../shared/data-hora/data-hora';

const MAXIMO_EXAMES = 2_000;
const MAXIMO_INSTRUCOES = 4_000;

type CampoPedido = 'exames' | 'instrucoes';

/** Atendimento de origem informado pela timeline (HU-015): o servidor confere par e situação. */
interface AtendimentoDeOrigem {
  consultaId: string;
  faixa: string;
}

/**
 * Pedido de exames para um paciente com vínculo (HU-014): sem pedido no caminho, a tela
 * cria — exames obrigatórios e instruções opcionais —; com pedido, abre preenchido para o
 * autor editar no lugar (pedido de outro autor volta como aviso do servidor, sem
 * formulário). Salvar volta ao prontuário, onde o pedido entra na ordem cronológica. Só a
 * conta do profissional pede exames (o endpoint é a autoridade; aqui o papel apenas decide
 * o aviso da área, sem nenhuma chamada para quem não é profissional). HU-015: aberto a partir
 * de um atendimento realizado (query `consultaId`/`inicio`/`fim`), o pedido nasce vinculado a
 * ele — o profissional pode desvincular antes de salvar; na edição o vínculo só é mostrado.
 */
@Component({
  selector: 'app-pedido-exames',
  templateUrl: './pedido-exames.html',
  styleUrl: './pedido-exames.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink],
})
export class PedidoDeExames {
  private readonly api = inject(RegistroApiService);
  private readonly fb = inject(FormBuilder);
  private readonly rota = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly sessao = inject(SessionService);
  private readonly destruir = inject(DestroyRef);

  protected readonly pacienteId = signal('');
  private readonly pedidoId = signal<string | null>(null);
  protected readonly atendimento = signal<AtendimentoDeOrigem | null>(null);
  protected readonly pedidoVinculado = signal(false);

  protected readonly formulario = this.fb.nonNullable.group({
    exames: ['', [Validators.required, Validators.maxLength(MAXIMO_EXAMES)]],
    instrucoes: ['', [Validators.maxLength(MAXIMO_INSTRUCOES)]],
  });

  protected readonly maximoExames = MAXIMO_EXAMES;
  protected readonly maximoInstrucoes = MAXIMO_INSTRUCOES;
  protected readonly carregando = signal(false);
  protected readonly erroTipado = signal<string | null>(null);
  protected readonly erroRede = signal(false);
  protected readonly salvando = signal(false);
  protected readonly erroAcao = signal<string | null>(null);
  protected readonly errosCampo = signal<Partial<Record<CampoPedido, string>>>({});
  protected readonly caracteresExames = signal(0);
  protected readonly caracteresInstrucoes = signal(0);

  private buscaFeita = false;

  protected readonly ehProfissional = computed(
    () => this.sessao.user()?.papel === 'profissional',
  );

  protected readonly modoEdicao = computed(() => this.pedidoId() !== null);

  protected readonly caminhoProntuario = computed(
    () => `/minha-conta/prontuario/${this.pacienteId()}`,
  );

  constructor() {
    this.rota.paramMap.pipe(takeUntilDestroyed(this.destruir)).subscribe((params) => {
      this.pacienteId.set(params.get('pacienteId') ?? '');
      this.pedidoId.set(params.get('pedidoId'));
    });
    this.rota.queryParamMap.pipe(takeUntilDestroyed(this.destruir)).subscribe((query) => {
      const consultaId = query.get('consultaId');
      const inicio = query.get('inicio');
      const fim = query.get('fim');
      this.atendimento.set(
        consultaId && inicio && fim ? { consultaId, faixa: rotuloFaixa(inicio, fim) } : null,
      );
    });
    void this.sessao.bootstrap();
    this.contarCaracteres('exames', this.caracteresExames);
    this.contarCaracteres('instrucoes', this.caracteresInstrucoes);
    // Uma busca por entrada na área: o papel chega com a renovação do arranque
    // ou com o login/cadastro que adotou a sessão — o efeito reage aos dois.
    effect(() => {
      const usuario = this.sessao.user();
      if (usuario?.papel !== 'profissional' || this.buscaFeita) {
        return;
      }
      this.buscaFeita = true;
      if (this.modoEdicao()) {
        this.carregar();
      }
    });
  }

  protected salvar(): void {
    const { exames, instrucoes } = this.formulario.getRawValue();
    this.erroAcao.set(null);
    if (!exames.trim()) {
      this.errosCampo.set({ exames: 'Informe os exames pedidos.' });
      return;
    }
    this.errosCampo.set({});
    this.salvando.set(true);

    const pedido: SalvarPedidoExames = { exames, instrucoes: instrucoes.trim() ? instrucoes : null };
    const pedidoId = this.pedidoId();
    const atendimento = this.atendimento();
    if (!pedidoId && atendimento) {
      pedido.consultaId = atendimento.consultaId;
    }
    const salvamento = pedidoId
      ? this.api.editarPedidoExames(this.pacienteId(), pedidoId, pedido)
      : this.api.criarPedidoExames(this.pacienteId(), pedido);
    salvamento.pipe(takeUntilDestroyed(this.destruir)).subscribe({
      next: () => {
        this.salvando.set(false);
        void this.router.navigateByUrl(this.caminhoProntuario());
      },
      error: (falha) => {
        this.salvando.set(false);
        this.mostrarFalhaAoSalvar(extractProblem(falha));
      },
    });
  }

  protected desvincular(): void {
    this.atendimento.set(null);
  }

  protected tentarNovamente(): void {
    this.carregar();
  }

  private mostrarFalhaAoSalvar(problema: Problema | null): void {
    if (!problema) {
      this.erroAcao.set('Não foi possível salvar agora. Tente novamente em instantes.');
      return;
    }
    const porCampo: Partial<Record<CampoPedido, string>> = {};
    for (const erro of problema.errors ?? []) {
      const campo = erro.field?.toLowerCase();
      if (campo === 'exames' || campo === 'instrucoes') {
        porCampo[campo] = erro.message;
      }
    }
    this.errosCampo.set(porCampo);
    if (Object.keys(porCampo).length === 0) {
      this.erroAcao.set(problema.detail);
    }
  }

  private carregar(): void {
    const pedidoId = this.pedidoId();
    if (!pedidoId) {
      return;
    }
    this.carregando.set(true);
    this.erroRede.set(false);
    this.erroTipado.set(null);
    this.api.obterPedidoExames(this.pacienteId(), pedidoId)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (pedido) => {
          this.formulario.setValue({ exames: pedido.exames, instrucoes: pedido.instrucoes ?? '' });
          this.pedidoVinculado.set(pedido.consultaId !== null);
          this.carregando.set(false);
        },
        error: (falha) => {
          this.carregando.set(false);
          const problema = extractProblem(falha);
          if (problema) {
            this.erroTipado.set(problema.detail);
          } else {
            this.erroRede.set(true);
          }
        },
      });
  }

  private contarCaracteres(campo: CampoPedido, contador: WritableSignal<number>): void {
    this.formulario.controls[campo].valueChanges
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe((valor) => contador.set(valor.length));
  }
}
