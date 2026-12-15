import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  FormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthPortal } from '../../../layout/auth-portal/auth-portal';
import {
  AuthApiService,
  EspecialidadeResumo,
} from '../services/auth-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { extractProblem, isUnavailable } from '../../../core/auth/problem';
import { Problema } from '../../../core/auth/models';
import {
  MensagensErro,
  campoTemErro,
  controlarParaCampo,
  mensagemLocal,
} from '../form-errors';

/**
 * HU-003 AC1–AC3 — cadastro de profissional: dados pessoais, conselho/registro e as
 * especialidades do catálogo fixo. A conta nasce pendente de validação e a sessão chega
 * no corpo da resposta (entrada imediata, como o paciente); sem especialidade ou sem
 * conselho o formulário nem sai — e o que o servidor recusar volta marcado no campo.
 * O catálogo carrega ao abrir a tela, com estados próprios de carregando e de erro
 * (com nova tentativa): sem catálogo não há escolha válida para enviar.
 */
@Component({
  selector: 'app-cadastro-profissional',
  templateUrl: './cadastro-profissional.html',
  styleUrl: './cadastro-profissional.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthPortal, ReactiveFormsModule, RouterLink],
})
export class CadastroProfissional {
  private readonly api = inject(AuthApiService);
  private readonly sessao = inject(SessionService);
  private readonly router = inject(Router);

  private readonly fb = inject(FormBuilder);

  protected readonly form = this.fb.nonNullable.group({
    nome: ['', [Validators.required, Validators.minLength(3)]],
    email: ['', [Validators.required, Validators.email]],
    senha: ['', [Validators.required, Validators.minLength(10)]],
    // \S além do required: só espaços passa pelo required do Angular, mas o
    // FluentValidation da borda recusa — a validação do navegador espelha a dele.
    nomeConselho: ['', [Validators.required, Validators.pattern(/\S/)]],
    registroConselho: ['', [Validators.required, Validators.pattern(/\S/)]],
    especialidades: this.fb.nonNullable.control<string[]>([], [
      Validators.required,
    ]),
  });

  protected readonly enviando = signal(false);
  protected readonly tentouEnviar = signal(false);
  protected readonly erroDeFormulario = signal<string | null>(null);
  protected readonly indisponivel = signal(false);
  protected readonly emailEmUso = signal(false);

  // Catálogo: null = carregando; lista vazia = rol vazio (estado honesto, sem escolha).
  protected readonly especialidades = signal<EspecialidadeResumo[] | null>(null);
  protected readonly catalogoFalhou = signal(false);

  private readonly errosRemotos = signal<ReadonlyMap<string, string>>(
    new Map(),
  );

  private readonly mensagens: MensagensErro = {
    required: () => 'Campo obrigatório.',
    email: () => 'Informe um e-mail válido.',
    minlength: (erro) =>
      `Mínimo de ${(erro as { requiredLength?: number }).requiredLength} caracteres.`,
  };

  constructor() {
    this.carregarEspecialidades();
  }

  protected carregarEspecialidades(): void {
    this.especialidades.set(null);
    this.catalogoFalhou.set(false);
    this.api.listarEspecialidades().subscribe({
      next: (pagina) => this.especialidades.set(pagina.itens),
      error: () => {
        this.especialidades.set([]);
        this.catalogoFalhou.set(true);
      },
    });
  }

  protected selecionada(id: string): boolean {
    return this.form.controls.especialidades.value.includes(id);
  }

  protected alternarEspecialidade(id: string, evento: Event): void {
    const marcado = (evento.target as HTMLInputElement).checked;
    const controle = this.form.controls.especialidades;
    const atuais = controle.value;
    controle.setValue(
      marcado
        ? [...atuais, id]
        : atuais.filter((selecionada) => selecionada !== id),
    );
    controle.markAsTouched();
  }

  protected enviar(): void {
    this.tentouEnviar.set(true);
    if (this.enviando() || this.form.invalid || this.especialidades() === null) {
      return;
    }
    this.enviando.set(true);
    this.limparErros();

    const valores = this.form.getRawValue();
    this.api
      .cadastrarProfissional({
        nome: valores.nome,
        email: valores.email,
        senha: valores.senha,
        nomeConselho: valores.nomeConselho,
        registroConselho: valores.registroConselho,
        especialidades: valores.especialidades,
      })
      .subscribe({
        next: (sessaoEmitida) => {
          // AC1: quem cadastra já entra — a sessão vem no corpo da resposta.
          this.sessao.adoptSession(sessaoEmitida);
          void this.router.navigate(['/minha-conta']);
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
    const controle = this.form.controls[nome as keyof typeof this.form.controls];
    const remoto = this.errosRemotos().get(nome);
    if (remoto) {
      return remoto;
    }
    // Erro local só após tocar o campo ou tentar enviar — formulário recém-aberto
    // não nasce gritando "campo obrigatório" em tudo.
    if (!controle.touched && !this.tentouEnviar()) {
      return null;
    }
    // Mensagens próprias dos campos sem equivalente no formulário do paciente.
    if (controle.hasError('required') || controle.hasError('pattern')) {
      if (nome === 'nomeConselho') {
        return 'Informe o nome do conselho (ex.: CRM, CRP).';
      }
      if (nome === 'registroConselho') {
        return 'Informe o registro no conselho.';
      }
      if (nome === 'especialidades') {
        return 'Selecione ao menos uma especialidade que você atende.';
      }
    }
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
