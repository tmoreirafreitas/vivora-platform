import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  signal,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { SessionService } from '../../../core/auth/session.service';
import { extractProblem } from '../../../core/auth/problem';
import {
  CredenciamentoPendente,
  PaginaCredenciamentosPendentes,
  ValidacaoApiService,
} from '../services/validacao-api.service';

/**
 * Fila de validação do administrador (HU-005 AC1/AC2/AC3/AC6): cadastros pendentes com
 * os dados declarados, do envio mais antigo ao mais recente, paginados. Aprovar tira o
 * item da fila e publica o perfil quando completo; rejeitar pede o motivo que o
 * profissional lê para corrigir e reenviar. A tela é do papel admin — o guard barra a
 * rota e o backend segue autoridade (403 vira acesso negado honesto, nunca tela vazia
 * fingindo sucesso).
 */
@Component({
  selector: 'app-validacao-profissionais',
  templateUrl: './validacao-profissionais.html',
  styleUrl: './validacao-profissionais.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, ReactiveFormsModule],
})
export class ValidacaoProfissionais {
  private readonly validacaoApi = inject(ValidacaoApiService);
  protected readonly sessao = inject(SessionService);

  protected readonly paginaResposta =
    signal<PaginaCredenciamentosPendentes | null>(null);
  protected readonly carregando = signal(false);
  protected readonly erroCarga = signal(false);
  protected readonly acessoNegado = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly erroAcao = signal<string | null>(null);
  protected readonly decidindoId = signal<string | null>(null);
  protected readonly rejeitandoId = signal<string | null>(null);
  protected readonly tentouRejeitar = signal(false);

  private readonly fb = inject(FormBuilder);

  /**
   * Motivo da rejeição (HU-005 AC3): obrigatório e com o teto do domínio (500).
   * Grupo reativo (não controle solto) para o ngSubmit existir na submissão.
   */
  protected readonly formRejeicao = this.fb.nonNullable.group({
    motivo: ['', [Validators.required, Validators.pattern(/\S/), Validators.maxLength(500)]],
  });

  private filaBuscada = false;

  constructor() {
    effect(() => {
      const usuario = this.sessao.user();
      if (usuario?.papel !== 'admin' || this.filaBuscada) {
        return;
      }
      this.filaBuscada = true;
      this.carregar(1);
    });
  }

  protected tentarNovamente(): void {
    this.carregar(this.paginaResposta()?.pagina ?? 1);
  }

  protected paginaAnterior(): void {
    const atual = this.paginaResposta();
    if (atual && atual.pagina > 1 && !this.carregando()) {
      this.carregar(atual.pagina - 1);
    }
  }

  protected proximaPagina(): void {
    const atual = this.paginaResposta();
    if (atual && atual.temProximaPagina && !this.carregando()) {
      this.carregar(atual.pagina + 1);
    }
  }

  protected aprovar(item: CredenciamentoPendente): void {
    if (this.decidindoId() !== null) {
      return;
    }
    this.decidindoId.set(item.profissionalId);
    this.limparAvisos();
    this.validacaoApi.aprovar(item.profissionalId).subscribe({
      next: () => {
        this.decidindoId.set(null);
        this.rejeitandoId.set(null);
        this.feedback.set(`Cadastro de ${item.nome} aprovado.`);
        this.recarregarPaginaAtual();
      },
      error: (falha) => this.falhaNaAnalise(falha, item),
    });
  }

  protected abrirRejeicao(item: CredenciamentoPendente): void {
    this.rejeitandoId.set(item.profissionalId);
    this.tentouRejeitar.set(false);
    this.erroAcao.set(null);
    this.formRejeicao.reset();
  }

  protected cancelarRejeicao(): void {
    this.rejeitandoId.set(null);
    this.tentouRejeitar.set(false);
  }

  protected confirmarRejeicao(item: CredenciamentoPendente): void {
    this.tentouRejeitar.set(true);
    const motivo = this.formRejeicao.controls.motivo;
    const texto = motivo.value.trim();
    if (this.decidindoId() !== null || texto.length === 0 || motivo.invalid) {
      return;
    }
    this.decidindoId.set(item.profissionalId);
    this.limparAvisos();
    this.validacaoApi.rejeitar(item.profissionalId, texto).subscribe({
      next: () => {
        this.decidindoId.set(null);
        this.rejeitandoId.set(null);
        this.feedback.set(`Cadastro de ${item.nome} rejeitado.`);
        this.recarregarPaginaAtual();
      },
      error: (falha) => this.falhaNaAnalise(falha, item),
    });
  }

  protected erroMotivo(): string | null {
    if (!this.tentouRejeitar()) {
      return null;
    }
    const motivo = this.formRejeicao.controls.motivo;
    if (motivo.hasError('maxlength')) {
      return 'O motivo deve ter no máximo 500 caracteres.';
    }
    if (motivo.hasError('required') || motivo.hasError('pattern')) {
      return 'Informe o motivo da rejeição para o profissional corrigir os dados.';
    }
    return null;
  }

  protected formatarEnvio(enviadoEm: string): string {
    return new Intl.DateTimeFormat('pt-BR', {
      day: '2-digit',
      month: '2-digit',
      year: 'numeric',
    }).format(new Date(enviadoEm));
  }

  protected textoReenvios(total: number): string {
    return total === 1 ? '1 reenvio' : `${total} reenvios`;
  }

  private carregar(pagina: number): void {
    this.carregando.set(true);
    this.erroCarga.set(false);
    this.acessoNegado.set(false);
    this.validacaoApi.listarPendentes(pagina).subscribe({
      next: (resposta) => {
        // A página pedida esvaziou (ex.: o último item foi analisado): voltar à
        // última página válida em vez de mostrar um beco sem paginação.
        if (
          resposta.itens.length === 0 &&
          resposta.pagina > resposta.totalPaginas &&
          resposta.totalPaginas >= 1
        ) {
          this.carregar(resposta.totalPaginas);
          return;
        }
        this.paginaResposta.set(resposta);
        this.carregando.set(false);
      },
      error: (falha) => {
        this.carregando.set(false);
        if (extractProblem(falha)?.status === 403) {
          this.acessoNegado.set(true);
        } else {
          this.erroCarga.set(true);
        }
      },
    });
  }

  private recarregarPaginaAtual(): void {
    this.carregar(this.paginaResposta()?.pagina ?? 1);
  }

  private falhaNaAnalise(falha: unknown, item: CredenciamentoPendente): void {
    this.decidindoId.set(null);
    const problema = extractProblem(falha);
    this.erroAcao.set(
      problema?.detail ??
        `Não foi possível concluir a análise de ${item.nome}. Tente novamente.`,
    );
    // Já analisado por outro admin: a fila aconteceu sem este cliente — recarregar
    // mostra o estado verdadeiro em vez de deixar o item fantasma na tela.
    if (problema?.type === 'credenciamento-nao-pendente') {
      this.rejeitandoId.set(null);
      this.recarregarPaginaAtual();
    }
  }

  private limparAvisos(): void {
    this.feedback.set(null);
    this.erroAcao.set(null);
  }
}
