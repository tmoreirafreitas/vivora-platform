import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  FormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { RouterLink } from '@angular/router';
import { CartaoPerfilPublico } from '../cartao-perfil-publico/cartao-perfil-publico';
import {
  MeuPerfil,
  PerfilApiService,
} from '../services/perfil-api.service';
import {
  AuthApiService,
  EspecialidadeResumo,
} from '../../auth/services/auth-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { extractProblem, isUnavailable } from '../../../core/auth/problem';
import { Problema } from '../../../core/auth/models';
import {
  MensagensErro,
  campoTemErro,
  controlarParaCampo,
  mensagemLocal,
} from '../../auth/form-errors';

/**
 * Edição do próprio perfil público (HU-004 AC1/AC4/AC5): especialidades do catálogo
 * fixo + local único de atendimento, com a prévia do cartão público ao lado do
 * formulário — o dono confere antes de salvar o que o paciente verá. Salvar substitui
 * o conjunto inteiro e vale na hora (sem nova validação do administrador); a situação
 * de publicação vem do servidor (completo/publicado derivados da política de Profiles).
 */
@Component({
  selector: 'app-editar-meu-perfil',
  templateUrl: './editar-meu-perfil.html',
  styleUrl: './editar-meu-perfil.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CartaoPerfilPublico, ReactiveFormsModule, RouterLink],
})
export class EditarMeuPerfil {
  private readonly perfilApi = inject(PerfilApiService);
  private readonly authApi = inject(AuthApiService);
  protected readonly sessao = inject(SessionService);

  private readonly fb = inject(FormBuilder);

  protected readonly form = this.fb.nonNullable.group({
    especialidades: this.fb.nonNullable.control<string[]>([], [
      Validators.required,
    ]),
    cidade: ['', [Validators.required, Validators.pattern(/\S/)]],
    regiao: [''],
    endereco: [''],
  });

  protected readonly ehProfissional = computed(
    () => this.sessao.user()?.papel === 'profissional',
  );

  protected readonly servidor = signal<MeuPerfil | null>(null);
  protected readonly carregandoPerfil = signal(false);
  protected readonly erroCarregamento = signal(false);
  protected readonly especialidades = signal<EspecialidadeResumo[] | null>(null);
  protected readonly catalogoFalhou = signal(false);
  protected readonly enviando = signal(false);
  protected readonly tentouEnviar = signal(false);
  protected readonly salvo = signal(false);
  protected readonly erroDeFormulario = signal<string | null>(null);
  protected readonly indisponivel = signal(false);

  private readonly errosRemotos = signal<ReadonlyMap<string, string>>(new Map());
  private perfilBuscado = false;

  // Prévia ao vivo: os valores do formulário como sinais — a cada digitação/seleção o
  // cartão acompanha, antes mesmo de salvar.
  private readonly especialidadesDigitadas = toSignal(
    this.form.controls.especialidades.valueChanges,
    { initialValue: [] as string[] },
  );
  private readonly cidadeDigitada = toSignal(
    this.form.controls.cidade.valueChanges,
    { initialValue: '' },
  );
  private readonly regiaoDigitada = toSignal(
    this.form.controls.regiao.valueChanges,
    { initialValue: '' },
  );
  private readonly enderecoDigitado = toSignal(
    this.form.controls.endereco.valueChanges,
    { initialValue: '' },
  );

  protected readonly nomesEspecialidadesPrevia = computed(() => {
    const catalogo = this.especialidades() ?? [];
    const selecionadas = new Set(this.especialidadesDigitadas());
    return catalogo
      .filter((especialidade) => selecionadas.has(especialidade.id))
      .map((especialidade) => especialidade.nome);
  });

  protected readonly cidadePrevia = computed(() => {
    const cidade = this.cidadeDigitada().trim();
    return cidade.length > 0 ? cidade : null;
  });

  protected readonly regiaoPrevia = computed(() => {
    const regiao = this.regiaoDigitada().trim();
    return regiao.length > 0 ? regiao : null;
  });

  protected readonly enderecoPrevia = computed(() => {
    const endereco = this.enderecoDigitado().trim();
    return endereco.length > 0 ? endereco : null;
  });

  /** Situação de publicação como o servidor a deriva — o dono lê, não recalcula. */
  protected readonly situacao = computed(() => {
    const perfil = this.servidor();
    if (!perfil) {
      return null;
    }
    if (perfil.publicado) {
      return {
        titulo: 'Perfil publicado',
        texto:
          'Seu perfil já está visível para pacientes na busca. Alterações salvam na hora, sem nova validação.',
      };
    }
    if (perfil.perfilCompleto) {
      return {
        titulo: 'Perfil completo',
        texto:
          perfil.statusCredenciamento === 'rejected'
            ? 'Seu cadastro não foi aprovado. O perfil completo aparecerá na busca após a aprovação.'
            : 'Perfil completo. Ele aparecerá na busca assim que o cadastro for aprovado.',
      };
    }
    return {
      titulo: 'Perfil incompleto',
      texto:
        'Informe ao menos uma especialidade e o local de atendimento para o perfil aparecer na busca após a aprovação.',
    };
  });

  private readonly mensagens: MensagensErro = {
    required: () => 'Campo obrigatório.',
  };

  constructor() {
    effect(() => {
      const usuario = this.sessao.user();
      if (usuario?.papel !== 'profissional' || this.perfilBuscado) {
        return;
      }
      this.perfilBuscado = true;
      this.carregarTudo();
    });
  }

  protected tentarNovamente(): void {
    this.carregarTudo();
  }

  protected carregarEspecialidades(): void {
    this.especialidades.set(null);
    this.catalogoFalhou.set(false);
    this.authApi.listarEspecialidades().subscribe({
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
      marcado ? [...atuais, id] : atuais.filter((s) => s !== id),
    );
    controle.markAsTouched();
  }

  protected enviar(): void {
    this.tentouEnviar.set(true);
    this.salvo.set(false);
    if (this.enviando() || this.form.invalid || this.especialidades() === null) {
      return;
    }
    this.enviando.set(true);
    this.limparErros();

    const valores = this.form.getRawValue();
    this.perfilApi
      .salvarMeuPerfil({
        especialidades: valores.especialidades,
        cidade: valores.cidade,
        regiao: valores.regiao.trim().length > 0 ? valores.regiao : null,
        endereco: valores.endereco.trim().length > 0 ? valores.endereco : null,
      })
      .subscribe({
        next: (perfilAtualizado) => {
          this.enviando.set(false);
          this.servidor.set(perfilAtualizado);
          this.preencherFormulario(perfilAtualizado);
          this.salvo.set(true);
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
    if (!controle.touched && !this.tentouEnviar()) {
      return null;
    }
    if (controle.hasError('required') || controle.hasError('pattern')) {
      if (nome === 'cidade') {
        return 'Informe a cidade do local de atendimento.';
      }
      if (nome === 'especialidades') {
        return 'Selecione ao menos uma especialidade que você atende.';
      }
    }
    return mensagemLocal(controle, this.mensagens);
  }

  private carregarTudo(): void {
    this.carregandoPerfil.set(true);
    this.erroCarregamento.set(false);
    this.perfilApi.obterMeuPerfil().subscribe({
      next: (perfil) => {
        this.servidor.set(perfil);
        this.preencherFormulario(perfil);
        this.carregandoPerfil.set(false);
        this.carregarEspecialidades();
      },
      error: () => {
        this.carregandoPerfil.set(false);
        this.erroCarregamento.set(true);
      },
    });
  }

  private preencherFormulario(perfil: MeuPerfil): void {
    this.form.patchValue({
      especialidades: perfil.especialidades.map((e) => e.id),
      cidade: perfil.local?.cidade ?? '',
      regiao: perfil.local?.regiao ?? '',
      endereco: perfil.local?.endereco ?? '',
    });
    this.form.markAsPristine();
  }

  private aplicarProblema(problema: Problema | null): void {
    if (!problema) {
      this.indisponivel.set(true);
      return;
    }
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
    this.errosRemotos.set(new Map());
  }
}
