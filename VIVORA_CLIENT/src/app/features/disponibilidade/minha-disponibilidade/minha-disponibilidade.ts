import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import {
  AbstractControl,
  FormArray,
  FormBuilder,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { ButtonModule } from '@openng/optimus-ui/button';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DestroyRef } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  DisponibilidadeApiService,
  ExcecaoDisponibilidade,
  MinhaDisponibilidade as MinhaDisponibilidadeDados,
} from '../services/disponibilidade-api.service';
import { SessionService } from '../../../core/auth/session.service';
import { extractProblem, isUnavailable } from '../../../core/auth/problem';
import { Problema } from '../../../core/auth/models';
import {
  campoTemErro,
  controlarParaCampo,
} from '../../auth/form-errors';

/**
 * Configuração da própria disponibilidade (HU-007): a grade semanal editável por dia
 * (faixas de relógio local + duração de cada atendimento) e os bloqueios pontuais
 * (folga, feriado, bloqueio) com remoção. O servidor é a autoridade das regras —
 * sobreposição de faixas, duração × menor faixa e conflito com consultas voltam como
 * erro tipado e são exibidos no campo ou no aviso do formulário correspondente.
 * O fuso da âncora é somente leitura nesta entrega: grade e bloqueios são interpretados
 * nele, não escolhidos aqui.
 */
@Component({
  selector: 'app-minha-disponibilidade',
  templateUrl: './minha-disponibilidade.html',
  styleUrl: './minha-disponibilidade.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, ButtonModule, InputTextModule],
})
export class MinhaDisponibilidade {
  private readonly disponibilidadeApi = inject(DisponibilidadeApiService);
  protected readonly sessao = inject(SessionService);
  private readonly fb = inject(FormBuilder);
  private readonly destruir = inject(DestroyRef);

  protected readonly dias = [
    { diaSemana: 1, nome: 'Segunda-feira', rotulo: 'segunda-feira' },
    { diaSemana: 2, nome: 'Terça-feira', rotulo: 'terça-feira' },
    { diaSemana: 3, nome: 'Quarta-feira', rotulo: 'quarta-feira' },
    { diaSemana: 4, nome: 'Quinta-feira', rotulo: 'quinta-feira' },
    { diaSemana: 5, nome: 'Sexta-feira', rotulo: 'sexta-feira' },
    { diaSemana: 6, nome: 'Sábado', rotulo: 'sábado' },
    { diaSemana: 7, nome: 'Domingo', rotulo: 'domingo' },
  ];

  protected readonly formGrade = this.fb.nonNullable.group({
    duracaoMinutos: this.fb.nonNullable.control<number>(30, [
      Validators.required,
      Validators.min(1),
      Validators.max(480),
    ]),
    faixas: this.fb.nonNullable.array<FormGroup<FaixaForm>>([]),
  });

  protected readonly formBloqueio = this.fb.nonNullable.group(
    {
      tipo: this.fb.nonNullable.control<string>('day_off', [
        Validators.required,
      ]),
      inicioLocal: this.fb.nonNullable.control<string>('', [
        Validators.required,
      ]),
      fimLocal: this.fb.nonNullable.control<string>('', [
        Validators.required,
      ]),
      motivo: this.fb.nonNullable.control<string>('', [
        Validators.maxLength(500),
      ]),
    },
    { validators: periodoBloqueioValido },
  );

  protected readonly ehProfissional = computed(
    () => this.sessao.user()?.papel === 'profissional',
  );

  protected readonly servidor = signal<MinhaDisponibilidadeDados | null>(null);
  protected readonly carregando = signal(false);
  protected readonly erroCarregamento = signal(false);
  protected readonly salvandoGrade = signal(false);
  protected readonly tentouSalvarGrade = signal(false);
  protected readonly gradeSalva = signal(false);
  protected readonly erroGrade = signal<string | null>(null);
  protected readonly indisponivelGrade = signal(false);
  protected readonly bloqueando = signal(false);
  protected readonly tentouBloquear = signal(false);
  protected readonly bloqueioCriado = signal(false);
  protected readonly erroBloqueio = signal<string | null>(null);
  protected readonly indisponivelBloqueio = signal(false);
  protected readonly removendoId = signal<string | null>(null);
  protected readonly erroRemocao = signal<string | null>(null);
  protected readonly bloqueios = signal<ExcecaoDisponibilidade[]>([]);
  protected readonly proximaPaginaBloqueios = signal<number | null>(null);
  protected readonly carregandoBloqueios = signal(false);
  protected readonly erroBloqueios = signal(false);
  private readonly paginaFalhaBloqueios = signal(1);

  private readonly errosRemotosGrade = signal<ReadonlyMap<string, string>>(
    new Map(),
  );
  private readonly errosRemotosBloqueio = signal<ReadonlyMap<string, string>>(
    new Map(),
  );
  private disponibilidadeBuscada = false;

  constructor() {
    this.formGrade.valueChanges
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe(() => this.recomputarPrevia());
    effect(() => {
      const usuario = this.sessao.user();
      if (usuario?.papel !== 'profissional' || this.disponibilidadeBuscada) {
        return;
      }
      this.disponibilidadeBuscada = true;
      this.carregar();
    });
  }

  protected get faixasForm(): FormArray<FormGroup<FaixaForm>> {
    return this.formGrade.controls.faixas;
  }

  protected indicesDoDia(diaSemana: number): number[] {
    return this.faixasForm.controls
      .map((grupo, indice) => ({
        indice,
        dia: grupo.controls.diaSemana.value,
      }))
      .filter((item) => item.dia === diaSemana)
      .map((item) => item.indice);
  }

  protected adicionarFaixa(diaSemana: number): void {
    this.faixasForm.push(this.novaFaixa(diaSemana));
    this.gradeSalva.set(false);
  }

  // ── Copiar/replicar (refatoração UX/UI §6.3): manipulação do formulário ──

  protected readonly destinosCopia = signal<ReadonlyMap<number, number>>(new Map());

  protected destinoDe(origem: number): number {
    return this.destinosCopia().get(origem) ?? (origem === 7 ? 1 : origem + 1);
  }

  protected aoEscolherDestino(origem: number, evento: Event): void {
    const destino = Number((evento.target as HTMLSelectElement).value);
    this.destinosCopia.update((atuais) => new Map(atuais).set(origem, destino));
  }

  protected copiarDia(origem: number): void {
    this.copiarFaixas(origem, this.destinoDe(origem));
  }

  protected replicarSemana(origem: number): void {
    for (const dia of this.dias) {
      if (dia.diaSemana !== origem) {
        this.copiarFaixas(origem, dia.diaSemana);
      }
    }
  }

  private copiarFaixas(origem: number, destino: number): void {
    const faixasOrigem = this.formGrade
      .getRawValue()
      .faixas.filter((faixa) => faixa.diaSemana === origem);
    const indicesDestino = this.indicesDoDia(destino).sort((a, b) => b - a);
    for (const indice of indicesDestino) {
      this.faixasForm.removeAt(indice);
    }
    for (const faixa of faixasOrigem) {
      this.faixasForm.push(this.novaFaixa(destino, faixa.inicio, faixa.fim));
    }
    this.gradeSalva.set(false);
  }

  // ── Prévia (§6.3): horários que a grade do formulário geraria, sem salvar ──

  protected readonly previa = signal<PreviaDia[]>([]);

  private recomputarPrevia(): void {
    const { duracaoMinutos, faixas } = this.formGrade.getRawValue();
    this.previa.set(gerarPrevia(faixas, duracaoMinutos));
  }

  // ── Atalho de dia inteiro nos bloqueios (§6.3) ─────────────────────────────

  protected readonly dataDiaInteiro = signal('');

  protected aoAlterarDataDiaInteiro(evento: Event): void {
    this.dataDiaInteiro.set((evento.target as HTMLInputElement).value);
  }

  protected usarDiaInteiro(): void {
    const data = this.dataDiaInteiro();
    if (!data) {
      return;
    }
    const amanha = dataLocalIso(adicionarDias(dataLocal(data), 1));
    this.formBloqueio.controls.inicioLocal.setValue(`${data}T00:00`);
    this.formBloqueio.controls.fimLocal.setValue(`${amanha}T00:00`);
    this.tentouBloquear.set(false);
  }

  protected removerFaixa(indice: number): void {
    this.faixasForm.removeAt(indice);
    this.gradeSalva.set(false);
  }

  protected faixaInvalidaExibida(indice: number): boolean {
    const grupo = this.faixasForm.at(indice);
    return (
      grupo.hasError('faixaInvalida') &&
      (grupo.touched || this.tentouSalvarGrade())
    );
  }

  protected salvarGrade(): void {
    this.tentouSalvarGrade.set(true);
    this.gradeSalva.set(false);
    if (this.salvandoGrade() || this.formGrade.invalid) {
      return;
    }
    this.salvandoGrade.set(true);
    this.limparErrosGrade();

    const valores = this.formGrade.getRawValue();
    this.disponibilidadeApi
      .salvarGrade({
        duracaoMinutos: valores.duracaoMinutos,
        faixas: valores.faixas.map((faixa) => ({
          diaSemana: faixa.diaSemana,
          inicio: faixa.inicio,
          fim: faixa.fim,
        })),
      })
      .subscribe({
        next: (atualizada) => {
          this.salvandoGrade.set(false);
          this.servidor.set(atualizada);
          this.preencherGrade(atualizada);
          this.gradeSalva.set(true);
        },
        error: (falha) => {
          this.salvandoGrade.set(false);
          if (isUnavailable(falha)) {
            this.indisponivelGrade.set(true);
            return;
          }
          this.aplicarProblemaGrade(extractProblem(falha));
        },
      });
  }

  protected bloquear(): void {
    this.tentouBloquear.set(true);
    this.bloqueioCriado.set(false);
    if (this.bloqueando() || this.formBloqueio.invalid) {
      return;
    }
    this.bloqueando.set(true);
    this.limparErrosBloqueio();

    const valores = this.formBloqueio.getRawValue();
    this.disponibilidadeApi
      .criarBloqueio({
        tipo: valores.tipo,
        inicioLocal: valores.inicioLocal,
        fimLocal: valores.fimLocal,
        motivo: valores.motivo.trim().length > 0 ? valores.motivo.trim() : null,
      })
      .subscribe({
        next: (criada) => {
          this.bloqueando.set(false);
          this.inserirBloqueio(criada);
          this.formBloqueio.reset({
            tipo: 'day_off',
            inicioLocal: '',
            fimLocal: '',
            motivo: '',
          });
          this.tentouBloquear.set(false);
          this.bloqueioCriado.set(true);
        },
        error: (falha) => {
          this.bloqueando.set(false);
          if (isUnavailable(falha)) {
            this.indisponivelBloqueio.set(true);
            return;
          }
          this.aplicarProblemaBloqueio(extractProblem(falha));
        },
      });
  }

  protected removerBloqueio(excecaoId: string): void {
    if (this.removendoId()) {
      return;
    }
    this.removendoId.set(excecaoId);
    this.erroRemocao.set(null);
    this.disponibilidadeApi.removerBloqueio(excecaoId).subscribe({
      next: () => {
        this.removendoId.set(null);
        this.bloqueios.update((atuais) =>
          atuais.filter((e) => e.id !== excecaoId),
        );
      },
      error: (falha) => {
        this.removendoId.set(null);
        const problema = extractProblem(falha);
        this.erroRemocao.set(
          problema?.detail ??
            'Não foi possível remover o bloqueio agora. Tente novamente.',
        );
      },
    });
  }

  protected rotuloTipo(tipo: string): string {
    switch (tipo) {
      case 'day_off':
        return 'Folga';
      case 'holiday':
        return 'Feriado';
      default:
        return 'Bloqueio';
    }
  }

  protected formatarIntervalo(excecao: ExcecaoDisponibilidade): string {
    const fuso = this.servidor()?.fuso;
    const formato = new Intl.DateTimeFormat('pt-BR', {
      timeZone: fuso,
      day: '2-digit',
      month: '2-digit',
      hour: '2-digit',
      minute: '2-digit',
    });
    return `${formato.format(new Date(excecao.inicio))} até ${formato.format(new Date(excecao.fim))}`;
  }

  protected erroDuracaoExibido(): boolean {
    return campoTemErro(
      this.formGrade.controls.duracaoMinutos,
      this.tentouSalvarGrade(),
      this.errosRemotosGrade().get('duracaoMinutos'),
    );
  }

  protected mensagemDuracao(): string | null {
    const remoto = this.errosRemotosGrade().get('duracaoMinutos');
    if (remoto) {
      return remoto;
    }
    const controle = this.formGrade.controls.duracaoMinutos;
    if (!controle.touched && !this.tentouSalvarGrade()) {
      return null;
    }
    if (controle.hasError('required')) {
      return 'Informe a duração de cada atendimento.';
    }
    if (controle.hasError('min') || controle.hasError('max')) {
      return 'A duração precisa estar entre 1 e 480 minutos.';
    }
    return null;
  }

  protected erroFaixasRemoto(): string | null {
    return this.errosRemotosGrade().get('faixas') ?? null;
  }

  protected erroBloqueioExibido(nome: keyof typeof this.formBloqueio.controls): boolean {
    return campoTemErro(
      this.formBloqueio.controls[nome],
      this.tentouBloquear(),
      this.errosRemotosBloqueio().get(nome),
    );
  }

  protected mensagemBloqueio(nome: keyof typeof this.formBloqueio.controls): string | null {
    const remoto = this.errosRemotosBloqueio().get(nome);
    if (remoto) {
      return remoto;
    }
    const controle = this.formBloqueio.controls[nome];
    if (!controle.touched && !this.tentouBloquear()) {
      return null;
    }
    if (controle.hasError('required')) {
      return nome === 'tipo'
        ? 'Escolha o tipo de bloqueio.'
        : nome === 'inicioLocal'
          ? 'Informe o início do bloqueio.'
          : 'Informe o fim do bloqueio.';
    }
    if (nome === 'fimLocal' && this.formBloqueio.hasError('periodoInvalido')) {
      return 'O bloqueio precisa terminar depois de começar.';
    }
    if (nome === 'motivo' && controle.hasError('maxlength')) {
      return 'O motivo pode ter no máximo 500 caracteres.';
    }
    return null;
  }

  protected mostrarMaisBloqueios(): void {
    const proxima = this.proximaPaginaBloqueios();
    if (proxima !== null) {
      this.carregarBloqueios(proxima, true);
    }
  }

  protected tentarNovamenteBloqueios(): void {
    const pagina = this.paginaFalhaBloqueios();
    this.carregarBloqueios(pagina, pagina > 1);
  }

  protected tentarNovamente(): void {
    this.carregar();
  }

  private carregarBloqueios(pagina: number, anexar: boolean): void {
    this.carregandoBloqueios.set(true);
    this.erroBloqueios.set(false);
    this.disponibilidadeApi.listarBloqueios(pagina).subscribe({
      next: (paginaBloqueios) => {
        this.bloqueios.set(
          anexar
            ? [...this.bloqueios(), ...paginaBloqueios.itens]
            : paginaBloqueios.itens,
        );
        this.proximaPaginaBloqueios.set(
          paginaBloqueios.temProximaPagina ? pagina + 1 : null,
        );
        this.carregandoBloqueios.set(false);
      },
      error: () => {
        this.carregandoBloqueios.set(false);
        this.erroBloqueios.set(true);
        this.paginaFalhaBloqueios.set(pagina);
      },
    });
  }

  private carregar(): void {
    this.carregando.set(true);
    this.erroCarregamento.set(false);
    this.disponibilidadeApi.obterMinhaDisponibilidade().subscribe({
      next: (disponibilidade) => {
        this.servidor.set(disponibilidade);
        this.preencherGrade(disponibilidade);
        this.carregando.set(false);
        this.carregarBloqueios(1, false);
      },
      error: () => {
        this.carregando.set(false);
        this.erroCarregamento.set(true);
      },
    });
  }

  private preencherGrade(disponibilidade: MinhaDisponibilidadeDados): void {
    this.formGrade.controls.duracaoMinutos.setValue(
      disponibilidade.duracaoMinutos,
    );
    this.faixasForm.clear();
    for (const faixa of disponibilidade.faixas) {
      this.faixasForm.push(
        this.novaFaixa(faixa.diaSemana, faixa.inicio, faixa.fim),
      );
    }
    this.formGrade.markAsPristine();
    this.tentouSalvarGrade.set(false);
    this.errosRemotosGrade.set(new Map());
  }

  private novaFaixa(
    diaSemana: number,
    inicio = '',
    fim = '',
  ): FormGroup<FaixaForm> {
    return this.fb.nonNullable.group(
      {
        diaSemana: this.fb.nonNullable.control<number>(diaSemana, [
          Validators.required,
          Validators.min(1),
          Validators.max(7),
        ]),
        inicio: this.fb.nonNullable.control<string>(inicio, [
          Validators.required,
          Validators.pattern(/^\d{2}:\d{2}$/),
        ]),
        fim: this.fb.nonNullable.control<string>(fim, [
          Validators.required,
          Validators.pattern(/^\d{2}:\d{2}$/),
        ]),
      },
      { validators: faixaValida },
    );
  }

  private inserirBloqueio(criada: ExcecaoDisponibilidade): void {
    this.bloqueios.update((atuais) =>
      [...atuais, criada].sort((a, b) => a.inicio.localeCompare(b.inicio)),
    );
  }

  private aplicarProblemaGrade(problema: Problema | null): void {
    if (!problema) {
      this.indisponivelGrade.set(true);
      return;
    }
    this.erroGrade.set(problema.detail);
    this.errosRemotosGrade.set(
      this.mapearErros(problema, this.formGrade.controls),
    );
  }

  private aplicarProblemaBloqueio(problema: Problema | null): void {
    if (!problema) {
      this.indisponivelBloqueio.set(true);
      return;
    }
    this.erroBloqueio.set(problema.detail);
    this.errosRemotosBloqueio.set(
      this.mapearErros(problema, this.formBloqueio.controls),
    );
  }

  private mapearErros(
    problema: Problema,
    controles: Record<string, AbstractControl>,
  ): ReadonlyMap<string, string> {
    const remotos = new Map<string, string>();
    for (const erro of problema.errors ?? []) {
      const controle = controlarParaCampo(controles, erro.field);
      if (controle) {
        remotos.set(controle, erro.message);
      }
    }
    return remotos;
  }

  private limparErrosGrade(): void {
    this.erroGrade.set(null);
    this.indisponivelGrade.set(false);
    this.errosRemotosGrade.set(new Map());
  }

  private limparErrosBloqueio(): void {
    this.erroBloqueio.set(null);
    this.indisponivelBloqueio.set(false);
    this.errosRemotosBloqueio.set(new Map());
  }
}

type FaixaForm = {
  diaSemana: FormControl<number>;
  inicio: FormControl<string>;
  fim: FormControl<string>;
};

interface PreviaDia {
  rotulo: string;
  horarios: string[];
}

/**
 * Prévia dos horários que a grade do formulário geraria nos próximos 7 dias
 * (sem exceções nem consultas — o salvamento e o servidor decidem o final):
 * para cada faixa válida, inícios de passo `duracaoMinutos` cuja consulta
 * inteira cabe na faixa.
 */
function gerarPrevia(
  faixas: { diaSemana: number; inicio: string; fim: string }[],
  duracaoMinutos: number,
): PreviaDia[] {
  if (!duracaoMinutos || duracaoMinutos < 1 || duracaoMinutos > 480) {
    return [];
  }
  const validas = faixas.filter(
    (faixa) =>
      /^\d{2}:\d{2}$/.test(faixa.inicio) &&
      /^\d{2}:\d{2}$/.test(faixa.fim) &&
      minutosDe(faixa.fim) > minutosDe(faixa.inicio),
  );
  const dias: PreviaDia[] = [];
  for (let deslocamento = 1; deslocamento <= 7; deslocamento++) {
    const data = adicionarDias(new Date(), deslocamento);
    const diaSemana = ((data.getDay() + 6) % 7) + 1;
    const horarios: string[] = [];
    for (const faixa of validas.filter((item) => item.diaSemana === diaSemana)) {
      for (
        let inicio = minutosDe(faixa.inicio);
        inicio + duracaoMinutos <= minutosDe(faixa.fim);
        inicio += duracaoMinutos
      ) {
        horarios.push(formatarRelogio(inicio));
      }
    }
    const rotulo = new Intl.DateTimeFormat('pt-BR', {
      weekday: 'long',
      day: 'numeric',
      month: 'long',
    }).format(data);
    dias.push({
      rotulo: rotulo.charAt(0).toUpperCase() + rotulo.slice(1),
      horarios,
    });
  }
  return dias;
}

function minutosDe(hhmm: string): number {
  const [hora, minuto] = hhmm.split(':').map(Number);
  return (hora ?? 0) * 60 + (minuto ?? 0);
}

function formatarRelogio(minutos: number): string {
  const hora = String(Math.floor(minutos / 60)).padStart(2, '0');
  const minuto = String(minutos % 60).padStart(2, '0');
  return `${hora}:${minuto}`;
}

function adicionarDias(data: Date, dias: number): Date {
  const copia = new Date(data);
  copia.setDate(copia.getDate() + dias);
  return copia;
}

function dataLocal(iso: string): Date {
  const [ano, mes, dia] = iso.split('-').map(Number);
  return new Date(ano, (mes ?? 1) - 1, dia ?? 1);
}

function dataLocalIso(instante: Date): string {
  const mes = String(instante.getMonth() + 1).padStart(2, '0');
  const dia = String(instante.getDate()).padStart(2, '0');
  return `${instante.getFullYear()}-${mes}-${dia}`;
}

/** Fim posterior ao início quando os dois relógios estão preenchidos ("HH:mm" compara em ordem). */
function faixaValida(grupo: AbstractControl): ValidationErrors | null {
  const inicio = grupo.get('inicio')?.value as string;
  const fim = grupo.get('fim')?.value as string;
  if (
    typeof inicio === 'string' &&
    typeof fim === 'string' &&
    inicio &&
    fim &&
    fim <= inicio
  ) {
    return { faixaInvalida: true };
  }
  return null;
}

/** O período do bloqueio precisa terminar depois de começar (comparação local ISO). */
function periodoBloqueioValido(
  grupo: AbstractControl,
): ValidationErrors | null {
  const inicio = grupo.get('inicioLocal')?.value as string;
  const fim = grupo.get('fimLocal')?.value as string;
  if (
    typeof inicio === 'string' &&
    typeof fim === 'string' &&
    inicio &&
    fim &&
    fim <= inicio
  ) {
    return { periodoInvalido: true };
  }
  return null;
}
