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
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { RegistroApiService } from '../services/registro-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { extractProblem } from '../../../core/auth/problem';

const MAXIMO_CONTEUDO = 10_000;

/**
 * Registro do atendimento de uma consulta realizada (HU-012): abrir sem registro leva ao
 * modo de criação (o 404 tipado próprio), com registro abre preenchido para o autor
 * editar no lugar. Consulta não realizada volta como alerta do servidor sem formulário.
 * Salvar navega ao prontuário do paciente, onde a versão mais recente já é a leitura
 * comum. Só a conta do profissional registra (o endpoint é a autoridade; aqui o papel
 * apenas decide o aviso da área, sem nenhuma chamada para quem não é profissional).
 */
@Component({
  selector: 'app-registro-atendimento',
  templateUrl: './registro-atendimento.html',
  styleUrl: './registro-atendimento.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink],
})
export class RegistroAtendimento {
  private readonly api = inject(RegistroApiService);
  private readonly fb = inject(FormBuilder);
  private readonly rota = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly sessao = inject(SessionService);
  private readonly destruir = inject(DestroyRef);

  private readonly consultaId = signal('');

  protected readonly formulario = this.fb.group({
    conteudo: this.fb.nonNullable.control('', {
      validators: [Validators.required, Validators.maxLength(MAXIMO_CONTEUDO)],
    }),
  });

  protected readonly maximoConteudo = MAXIMO_CONTEUDO;
  protected readonly carregando = signal(true);
  protected readonly erroTipado = signal<string | null>(null);
  protected readonly erroRede = signal(false);
  protected readonly salvando = signal(false);
  protected readonly erroCampo = signal<string | null>(null);
  protected readonly erroAcao = signal<string | null>(null);
  protected readonly modoEdicao = signal(false);
  protected readonly caracteres = signal(0);

  private buscaFeita = false;

  protected readonly ehProfissional = computed(
    () => this.sessao.user()?.papel === 'profissional',
  );

  constructor() {
    this.rota.paramMap
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe((params) => this.consultaId.set(params.get('consultaId') ?? ''));
    void this.sessao.bootstrap();
    this.formulario.controls.conteudo.valueChanges
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe((valor) => this.caracteres.set(valor.length));
    // Uma busca por entrada na área: o papel chega com a renovação do arranque
    // ou com o login/cadastro que adotou a sessão — o efeito reage aos dois.
    effect(() => {
      const usuario = this.sessao.user();
      if (usuario?.papel !== 'profissional' || this.buscaFeita) {
        return;
      }
      this.buscaFeita = true;
      this.carregar();
    });
  }

  protected salvar(): void {
    const conteudo = this.formulario.controls.conteudo.value;
    this.erroAcao.set(null);
    if (!conteudo.trim()) {
      this.erroCampo.set(
        'Escreva o que foi avaliado, combinado e conduzido no atendimento.',
      );
      return;
    }
    this.erroCampo.set(null);
    this.salvando.set(true);

    const salvamento = this.modoEdicao()
      ? this.api.editarRegistro(this.consultaId(), conteudo)
      : this.api.criarRegistro(this.consultaId(), conteudo);
    salvamento.pipe(takeUntilDestroyed(this.destruir)).subscribe({
      next: (resultado) => {
        this.salvando.set(false);
        void this.router.navigateByUrl(`/minha-conta/prontuario/${resultado.pacienteId}`);
      },
      error: (falha) => {
        this.salvando.set(false);
        const problema = extractProblem(falha);
        if (!problema) {
          this.erroAcao.set('Não foi possível salvar agora. Tente novamente em instantes.');
          return;
        }
        this.erroAcao.set(problema.detail);
        if (problema.type === 'registro-ja-existe') {
          // Corrida: o registro nasceu entre abrir e salvar — o próximo salvar edita.
          this.modoEdicao.set(true);
        }
      },
    });
  }

  protected tentarNovamente(): void {
    this.carregar();
  }

  private carregar(): void {
    this.carregando.set(true);
    this.erroRede.set(false);
    this.erroTipado.set(null);
    this.api.obterRegistro(this.consultaId())
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (registro) => {
          this.modoEdicao.set(true);
          this.formulario.controls.conteudo.setValue(registro.conteudo);
          this.carregando.set(false);
        },
        error: (falha) => {
          this.carregando.set(false);
          const problema = extractProblem(falha);
          if (!problema) {
            this.erroRede.set(true);
            return;
          }
          if (problema.type === 'registro-nao-encontrado') {
            // Realizada sem registro: o formulário nasce vazio, no modo de criação.
            this.modoEdicao.set(false);
            return;
          }
          this.erroTipado.set(problema.detail);
        },
      });
  }
}
