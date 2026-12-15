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
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  ConsultaRealizadaSemRegistro,
  RegistroApiService,
  ItemDoProntuario,
} from '../services/registro-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { extractProblem } from '../../../core/auth/problem';
import { InputTextModule } from '@openng/optimus-ui/inputtext';

/**
 * Prontuário único do paciente para o profissional com vínculo (HU-012 AC5, HU-014): os
 * registros e os pedidos de exames de todos os autores intercalados em ordem cronológica,
 * cada um identificado pelo autor e pela consulta de origem ou pela data do pedido — o
 * próprio com a ação de editar —, e a ação de fazer um novo pedido de exames. HU-015: o
 * registro próprio e a realizada sem registro oferecem pedir exames daquele atendimento (o
 * pedido nasce vinculado), e o pedido vinculado indica o atendimento de origem. Abaixo, as consultas realizadas
 * suas ainda sem registro, com a ação de registrar (a agenda só lista futuras, então é
 * aqui que a realizada passada se alcança). Sem vínculo, o 404 tipado vira o aviso da
 * área. Só a conta do profissional vê (o endpoint é a autoridade; aqui o papel apenas
 * decide o aviso, sem nenhuma chamada para quem não é profissional).
 */
@Component({
  selector: 'app-prontuario',
  templateUrl: './prontuario.html',
  styleUrl: './prontuario.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, InputTextModule],
})
export class Prontuario {
  private readonly api = inject(RegistroApiService);
  private readonly rota = inject(ActivatedRoute);
  protected readonly sessao = inject(SessionService);
  private readonly destruir = inject(DestroyRef);

  protected readonly pacienteId = signal('');

  protected readonly pacienteNome = signal('');
  protected readonly registros = signal<ItemDoProntuario[]>([]);
  protected readonly realizadas = signal<ConsultaRealizadaSemRegistro[]>([]);
  protected readonly carregando = signal(true);
  protected readonly semVinculo = signal(false);
  protected readonly erroRegistros = signal(false);
  protected readonly erroRealizadas = signal(false);
  protected readonly carregandoMaisRegistros = signal(false);
  protected readonly carregandoMaisRealizadas = signal(false);
  protected readonly proximaPaginaRegistros = signal<number | null>(null);
  protected readonly proximaPaginaRealizadas = signal<number | null>(null);

  private buscaFeita = false;
  private paginaFalhaRegistros = 1;
  private paginaFalhaRealizadas = 1;

  protected readonly caminhoNovoPedido = computed(() => [
    '/minha-conta/prontuario',
    this.pacienteId(),
    'pedidos-exames',
    'novo',
  ]);

  protected readonly ehProfissional = computed(
    () => this.sessao.user()?.papel === 'profissional',
  );

  // Refatoração UX/UI §6.5: filtro textual sobre os registros já carregados
  // (autor ou conteúdo, sem acento) — apresentação, sem nova chamada.
  protected readonly busca = signal('');

  protected readonly registrosVisiveis = computed(() => {
    const termo = normalizar(this.busca().trim());
    if (!termo) {
      return this.registros();
    }
    return this.registros().filter(
      (registro) =>
        [registro.autorNome, registro.conteudo, registro.exames, registro.instrucoes].some(
          (texto) => normalizar(texto ?? '').includes(termo),
        ),
    );
  });

  protected aoBuscar(evento: Event): void {
    this.busca.set((evento.target as HTMLInputElement).value);
  }

  constructor() {
    this.rota.paramMap
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe((params) => this.pacienteId.set(params.get('pacienteId') ?? ''));
    void this.sessao.bootstrap();
    // Uma busca por entrada na área: o papel chega com a renovação do arranque
    // ou com o login/cadastro que adotou a sessão — o efeito reage aos dois.
    effect(() => {
      const usuario = this.sessao.user();
      if (usuario?.papel !== 'profissional' || this.buscaFeita) {
        return;
      }
      this.buscaFeita = true;
      this.carregarRegistros(1, false);
    });
  }

  protected ehMeuRegistro(registro: ItemDoProntuario): boolean {
    return registro.autorId === this.sessao.user()?.id;
  }

  /** Dia do pedido de exames, no fuso de quem lê (instante absoluto). */
  protected rotuloDia(instante: string): string {
    return new Intl.DateTimeFormat('pt-BR', {
      day: 'numeric',
      month: 'long',
      year: 'numeric',
    }).format(new Date(instante));
  }

  /** Data e faixa da consulta de origem, no fuso de quem lê (instante absoluto). */
  protected rotuloConsulta(inicio: string | null, fim: string | null): string {
    if (!inicio || !fim) {
      return '';
    }
    const dia = this.rotuloDia(inicio);
    const horaInicio = new Intl.DateTimeFormat('pt-BR', {
      hour: '2-digit',
      minute: '2-digit',
    }).format(new Date(inicio));
    const horaFim = new Intl.DateTimeFormat('pt-BR', {
      hour: '2-digit',
      minute: '2-digit',
    }).format(new Date(fim));
    return `${dia} · ${horaInicio}–${horaFim}`;
  }

  protected mostrarMaisRegistros(): void {
    const pagina = this.proximaPaginaRegistros();
    if (pagina !== null && !this.carregandoMaisRegistros()) {
      this.carregarRegistros(pagina, true);
    }
  }

  protected mostrarMaisRealizadas(): void {
    const pagina = this.proximaPaginaRealizadas();
    if (pagina !== null && !this.carregandoMaisRealizadas()) {
      this.carregarRealizadas(pagina, true);
    }
  }

  protected tentarNovamenteRegistros(): void {
    this.carregarRegistros(this.paginaFalhaRegistros, this.paginaFalhaRegistros > 1);
  }

  protected tentarNovamenteRealizadas(): void {
    this.carregarRealizadas(this.paginaFalhaRealizadas, this.paginaFalhaRealizadas > 1);
  }

  private carregarRegistros(pagina: number, anexar: boolean): void {
    if (anexar) {
      this.carregandoMaisRegistros.set(true);
    } else {
      this.carregando.set(true);
    }
    this.erroRegistros.set(false);

    this.api.listarProntuario(this.pacienteId(), pagina)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => {
          this.pacienteNome.set(resultado.pacienteNome);
          this.registros.update((atuais) =>
            anexar ? [...atuais, ...resultado.itens] : resultado.itens,
          );
          this.proximaPaginaRegistros.set(
            resultado.temProximaPagina ? pagina + 1 : null,
          );
          this.carregando.set(false);
          this.carregandoMaisRegistros.set(false);
          if (!anexar) {
            this.carregarRealizadas(1, false);
          }
        },
        error: (falha) => {
          this.carregando.set(false);
          this.carregandoMaisRegistros.set(false);
          const problema = extractProblem(falha);
          if (problema?.type === 'prontuario-nao-encontrado') {
            this.semVinculo.set(true);
            return;
          }
          this.paginaFalhaRegistros = pagina;
          this.erroRegistros.set(true);
        },
      });
  }

  private carregarRealizadas(pagina: number, anexar: boolean): void {
    if (anexar) {
      this.carregandoMaisRealizadas.set(true);
    }
    this.erroRealizadas.set(false);

    this.api.listarConsultasRealizadasSemRegistro(this.pacienteId(), pagina)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultado) => {
          this.realizadas.update((atuais) =>
            anexar ? [...atuais, ...resultado.itens] : resultado.itens,
          );
          this.proximaPaginaRealizadas.set(
            resultado.temProximaPagina ? pagina + 1 : null,
          );
          this.carregandoMaisRealizadas.set(false);
        },
        error: () => {
          this.carregandoMaisRealizadas.set(false);
          this.paginaFalhaRealizadas = pagina;
          this.erroRealizadas.set(true);
        },
      });
  }
}

/** Minúsculas sem acentos para o filtro textual da timeline comparar texto livre. */
function normalizar(texto: string): string {
  return texto
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .toLowerCase();
}
