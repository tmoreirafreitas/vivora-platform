import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  FormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthPortal } from '../../../layout/auth-portal/auth-portal';
import { AuthApiService } from '../services/auth-api.service';
import {
  SessionService,
} from '../../../core/auth/session.service';
import {
  destinoPosLogin,
  retornoParaPropagar,
} from '../../../core/auth/destino-pos-login';
import { extractProblem, isUnavailable } from '../../../core/auth/problem';
import { Problema } from '../../../core/auth/models';
import {
  MensagensErro,
  campoTemErro,
  controlarParaCampo,
  mensagemLocal,
} from '../form-errors';

/**
 * HU-002 AC1/AC2 — cadastro de paciente: nome, e-mail e senha criam a conta e
 * a sessão chega no corpo da resposta (entrada imediata, sem confirmação por
 * e-mail). E-mail em uso (409) orienta a entrar na conta existente; erros
 * ProblemDetails viram estados de tela — nada de try/catch de negócio.
 */
@Component({
  selector: 'app-cadastro-paciente',
  templateUrl: './cadastro-paciente.html',
  styleUrl: './cadastro-paciente.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthPortal, ReactiveFormsModule, RouterLink],
})
export class CadastroPaciente {
  private readonly api = inject(AuthApiService);
  private readonly sessao = inject(SessionService);
  private readonly router = inject(Router);
  private readonly rota = inject(ActivatedRoute);

  // HU-008 AC4: vindo de um horário, o retorno validado viaja para o acesso se a
  // pessoa já tem conta — o destino é decidido no sucesso do cadastro.
  protected readonly retornoAcesso = signal(
    retornoParaPropagar(this.rota.snapshot.queryParamMap.get('returnUrl')),
  );

  protected readonly form = inject(FormBuilder).nonNullable.group({
    nome: ['', [Validators.required, Validators.minLength(3)]],
    email: ['', [Validators.required, Validators.email]],
    senha: ['', [Validators.required, Validators.minLength(10)]],
  });

  protected readonly enviando = signal(false);
  protected readonly tentouEnviar = signal(false);
  protected readonly erroDeFormulario = signal<string | null>(null);
  protected readonly indisponivel = signal(false);
  protected readonly emailEmUso = signal(false);
  private readonly errosRemotos = signal<ReadonlyMap<string, string>>(
    new Map(),
  );

  private readonly mensagens: MensagensErro = {
    required: () => 'Campo obrigatório.',
    email: () => 'Informe um e-mail válido.',
    minlength: (erro) =>
      `Mínimo de ${(erro as { requiredLength?: number }).requiredLength} caracteres.`,
  };

  protected enviar(): void {
    this.tentouEnviar.set(true);
    if (this.enviando() || this.form.invalid) {
      return;
    }
    this.enviando.set(true);
    this.limparErros();

    const { nome, email, senha } = this.form.getRawValue();
    this.api.cadastrarPaciente({ nome, email, senha }).subscribe({
      next: (sessao) => {
        // AC1: quem cadastra já entra — a sessão vem no corpo da resposta.
        this.sessao.adoptSession(sessao);
        void this.router.navigate([
          destinoPosLogin(this.rota.snapshot.queryParamMap.get('returnUrl')),
        ]);
      },
      error: (falha) => {
        this.enviando.set(false);
        if (isUnavailable(falha)) {
          this.indisponivel.set(true);
          return;
        }
        this.aplicarProblema(extractProblem(falha));
      },
    });
  }

  protected erroExibido(nome: string): boolean {
    const controle = this.form.controls[nome as keyof typeof this.form.controls];
    return campoTemErro(
      controle,
      this.tentouEnviar(),
      this.errosRemotos().get(nome),
    );
  }

  protected mensagemDeErro(nome: string): string | null {
    if (!this.erroExibido(nome)) {
      return null;
    }
    const remoto = this.errosRemotos().get(nome);
    if (remoto) {
      return remoto;
    }
    const controle = this.form.controls[nome as keyof typeof this.form.controls];
    return mensagemLocal(controle, this.mensagens);
  }

  private aplicarProblema(problema: Problema | null): void {
    if (!problema) {
      this.indisponivel.set(true);
      return;
    }
    this.emailEmUso.set(problema.type === 'email-duplicado');
    this.erroDeFormulario.set(problema.detail);

    const remotos = new Map<string, string>();
    for (const erro of problema.errors ?? []) {
      const controle = controlarParaCampo(this.form.controls, erro.field);
      if (controle) {
        remotos.set(controle, erro.message);
      }
    }
    this.errosRemotos.set(remotos);
  }

  private limparErros(): void {
    this.erroDeFormulario.set(null);
    this.indisponivel.set(false);
    this.emailEmUso.set(false);
    this.errosRemotos.set(new Map());
  }
}
