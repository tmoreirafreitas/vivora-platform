import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  FormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthPortal } from '../../../layout/auth-portal/auth-portal';
import { AuthApiService } from '../services/auth-api.service';
import { extractProblem, isUnavailable } from '../../../core/auth/problem';
import { Problema } from '../../../core/auth/models';
import {
  MensagensErro,
  campoTemErro,
  controlarParaCampo,
  mensagemLocal,
} from '../form-errors';

/**
 * HU-002 AC5 — redefinição de senha com o token do link de e-mail. O token vem
 * da ROTA (`/redefinir-acesso/:token`) — proibido em query-string (SEG-L06/T03).
 * Token inválido/expirado orienta a pedir um novo link; senha igual à atual é
 * erro de campo (ProblemDetails).
 */
@Component({
  selector: 'app-redefinir-acesso',
  templateUrl: './redefinir-acesso.html',
  styleUrl: './redefinir-acesso.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthPortal, ReactiveFormsModule, RouterLink],
})
export class RedefinirAcesso {
  private readonly api = inject(AuthApiService);

  protected readonly token = inject(ActivatedRoute).snapshot.paramMap.get(
    'token',
  );

  protected readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    senha: ['', [Validators.required, Validators.minLength(10)]],
  });

  protected readonly salvando = signal(false);
  protected readonly tentouEnviar = signal(false);
  protected readonly definida = signal(false);
  protected readonly tokenInvalido = signal(false);
  protected readonly erroDeFormulario = signal<string | null>(null);
  protected readonly indisponivel = signal(false);
  private readonly errosRemotos = signal<ReadonlyMap<string, string>>(
    new Map(),
  );

  private readonly mensagens: MensagensErro = {
    required: () => 'Informe o valor.',
    email: () => 'Informe um e-mail válido.',
    minlength: (erro) =>
      `Mínimo de ${(erro as { requiredLength?: number }).requiredLength} caracteres.`,
  };

  protected enviar(): void {
    this.tentouEnviar.set(true);
    if (this.salvando() || this.form.invalid) {
      return;
    }
    this.salvando.set(true);
    this.limparErros();

    const { email, senha } = this.form.getRawValue();
    this.api
      .redefinirSenha({ email, token: this.token ?? '', senha })
      .subscribe({
        next: () => this.definida.set(true),
        error: (falha) => {
          this.salvando.set(false);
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
    this.tokenInvalido.set(problema.type === 'token-invalido');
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
    this.tokenInvalido.set(false);
    this.indisponivel.set(false);
    this.errosRemotos.set(new Map());
  }
}
