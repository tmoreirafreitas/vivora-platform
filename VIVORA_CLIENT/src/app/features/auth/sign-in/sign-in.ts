import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  FormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthPortal } from '../../../layout/auth-portal/auth-portal';
import { SessionService } from '../../../core/auth/session.service';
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
 * HU-002 AC3/AC4 — acesso: credenciais válidas abrem a plataforma; as inválidas
 * recebem o erro genérico único sem revelar se a conta existe (SEG-A11); o
 * bloqueio por tentativas orienta a esperar. O SessionService assume a sessão e
 * difunde entre abas (D11).
 */
@Component({
  selector: 'app-sign-in',
  templateUrl: './sign-in.html',
  styleUrl: './sign-in.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthPortal, ReactiveFormsModule, RouterLink],
})
export class SignIn {
  private readonly sessao = inject(SessionService);
  private readonly router = inject(Router);
  private readonly rota = inject(ActivatedRoute);

  // HU-008 AC4: vindo de um horário, o retorno validado viaja para o cadastro
  // se a pessoa ainda não tem conta — o destino é decidido no sucesso do login.
  protected readonly retornoCadastro = signal(
    retornoParaPropagar(this.rota.snapshot.queryParamMap.get('returnUrl')),
  );

  protected readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    senha: ['', Validators.required],
  });

  protected readonly enviando = signal(false);
  protected readonly tentouEnviar = signal(false);
  protected readonly erroDeFormulario = signal<string | null>(null);
  protected readonly credenciaisRecusadas = signal(false);
  protected readonly indisponivel = signal(false);
  private readonly errosRemotos = signal<ReadonlyMap<string, string>>(
    new Map(),
  );

  private readonly mensagens: MensagensErro = {
    required: () => 'Campo obrigatório.',
    email: () => 'Informe um e-mail válido.',
  };

  protected enviar(): void {
    this.tentouEnviar.set(true);
    if (this.enviando() || this.form.invalid) {
      return;
    }
    this.enviando.set(true);
    this.limparErros();

    const { email, senha } = this.form.getRawValue();
    this.sessao.login(email, senha).then(
      () =>
        void this.router.navigate([
          destinoPosLogin(this.rota.snapshot.queryParamMap.get('returnUrl')),
        ]),
      (falha: unknown) => {
        this.enviando.set(false);
        if (isUnavailable(falha)) {
          this.indisponivel.set(true);
          return;
        }
        this.aplicarProblema(extractProblem(falha));
      },
    );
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
    this.credenciaisRecusadas.set(problema.type === 'credenciais-invalidas');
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
    this.credenciaisRecusadas.set(false);
    this.indisponivel.set(false);
    this.errosRemotos.set(new Map());
  }
}
