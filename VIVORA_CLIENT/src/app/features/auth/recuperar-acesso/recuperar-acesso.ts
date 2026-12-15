import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  FormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthPortal } from '../../../layout/auth-portal/auth-portal';
import { AuthApiService } from '../services/auth-api.service';
import {
  MensagensErro,
  campoTemErro,
  mensagemLocal,
} from '../form-errors';

/**
 * HU-002 AC5 — solicitar link de recuperação. A API responde 202 igual com ou
 * sem conta (SEG-A11): a tela confirma o envio sem jamais revelar se o e-mail
 * existe. O e-mail sai pelo outbox/worker (Fase 4).
 */
@Component({
  selector: 'app-recuperar-acesso',
  templateUrl: './recuperar-acesso.html',
  styleUrl: './recuperar-acesso.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthPortal, ReactiveFormsModule, RouterLink],
})
export class RecuperarAcesso {
  private readonly api = inject(AuthApiService);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
  });

  protected readonly enviando = signal(false);
  protected readonly tentouEnviar = signal(false);
  protected readonly enviado = signal(false);
  protected readonly falhaAoEnviar = signal(false);

  private readonly mensagens: MensagensErro = {
    required: () => 'Informe um e-mail.',
    email: () => 'Informe um e-mail válido.',
  };

  protected enviar(): void {
    this.tentouEnviar.set(true);
    if (this.enviando() || this.form.invalid) {
      return;
    }
    this.enviando.set(true);
    this.falhaAoEnviar.set(false);

    const { email } = this.form.getRawValue();
    this.api.solicitarRecuperacao(email).subscribe({
      // 202 é sempre igual — a tela nunca sabe (nem deve saber) se a conta existe.
      next: () => this.enviado.set(true),
      error: () => {
        // Qualquer falha de envio (servidor ou rede) recebe a mesma
        // orientação genérica — nada aqui pode sugerir existência de conta.
        this.enviando.set(false);
        this.falhaAoEnviar.set(true);
      },
    });
  }

  protected erroExibido(nome: string): boolean {
    const controle = this.form.controls[nome as keyof typeof this.form.controls];
    return campoTemErro(controle, this.tentouEnviar(), undefined);
  }

  protected mensagemDeErro(nome: string): string | null {
    if (!this.erroExibido(nome)) {
      return null;
    }
    const controle = this.form.controls[nome as keyof typeof this.form.controls];
    return mensagemLocal(controle, this.mensagens);
  }
}
