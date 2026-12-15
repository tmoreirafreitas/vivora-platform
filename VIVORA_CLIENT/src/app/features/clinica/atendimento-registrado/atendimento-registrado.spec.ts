import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { inputBinding } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { AtendimentoRegistrado } from './atendimento-registrado';
import { SessionPaths } from '../../../core/auth/session-paths';

// HU-015 AC4 — o que foi registrado numa consulta realizada, para o próprio paciente: o
// registro daquele atendimento e os pedidos de exames vinculados a ele, com autor e data.

const CONSULTA_ID = '3fa85f64-5717-4562-b3fc-2c963f66afc2';
const URL = `${SessionPaths.meuProntuario}?consultaId=${CONSULTA_ID}&pagina=1&tamanhoPagina=10`;

const REGISTRO = {
  tipo: 'registro',
  id: '3fa85f64-5717-4562-b3fc-2c963f66ad01',
  autorId: '3fa85f64-5717-4562-b3fc-2c963f66afa6',
  autorNome: 'Dra. Ana Souza',
  consultaId: CONSULTA_ID,
  consultaInicio: '2026-12-07T11:00:00Z',
  consultaFim: '2026-12-07T11:30:00Z',
  conteudo: 'Pressão controlada. Manter a caminhada diária.',
  exames: null,
  instrucoes: null,
  criadoEm: '2026-12-07T12:00:00Z',
  atualizadoEm: '2026-12-07T12:00:00Z',
};

const PEDIDO = {
  ...REGISTRO,
  tipo: 'pedido-exames',
  id: '3fa85f64-5717-4562-b3fc-2c963f66ad02',
  conteudo: null,
  exames: 'Hemograma completo.',
  instrucoes: 'Jejum de 8 horas.',
  criadoEm: '2026-12-07T12:10:00Z',
  atualizadoEm: '2026-12-07T12:10:00Z',
};

function pagina(itens: unknown[], temProximaPagina = false, numero = 1) {
  return {
    pacienteId: '3fa85f64-5717-4562-b3fc-2c963f66afa9',
    pacienteNome: 'Paciente Teste',
    itens,
    pagina: numero,
    tamanhoPagina: 10,
    totalRegistros: temProximaPagina ? 11 : itens.length,
    totalPaginas: temProximaPagina ? 2 : 1,
    temProximaPagina,
    temPaginaAnterior: numero > 1,
  };
}

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('AtendimentoRegistrado', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await render(AtendimentoRegistrado, {
      providers: [provideHttpClient(), provideHttpClientTesting()],
      bindings: [inputBinding('consultaId', () => CONSULTA_ID)],
    });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('Deve_MostrarRegistroEPedidosDoAtendimento_QuandoCarregar', async () => {
    httpMock.expectOne(URL).flush(pagina([PEDIDO, REGISTRO]));
    await assentar();

    expect(await screen.findByText('Pressão controlada. Manter a caminhada diária.')).toBeTruthy();
    expect(screen.getByText('Hemograma completo.')).toBeTruthy();
    expect(screen.getByText('Jejum de 8 horas.')).toBeTruthy();
    expect(screen.getByRole('heading', { name: 'Registro do atendimento' })).toBeTruthy();
    expect(screen.getByRole('heading', { name: 'Pedido de exames' })).toBeTruthy();
    expect(screen.getAllByText(/Dra\. Ana Souza/)).toHaveLength(2);
  });

  it('Deve_AvisarQueNadaFoiRegistrado_QuandoAtendimentoNaoTemItens', async () => {
    httpMock.expectOne(URL).flush(pagina([]));
    await assentar();

    expect(await screen.findByText(/nada foi registrado neste atendimento/i)).toBeTruthy();
  });

  it('Deve_PermitirNovaTentativa_QuandoCargaFalhar', async () => {
    httpMock.expectOne(URL).error(new ProgressEvent('error'));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /tentar novamente/i }));
    httpMock.expectOne(URL).flush(pagina([REGISTRO]));
    await assentar();

    expect(await screen.findByText('Pressão controlada. Manter a caminhada diária.')).toBeTruthy();
  });

  it('Deve_AnexarItensSeguintes_QuandoAtendimentoTemMaisDeUmaPagina', async () => {
    httpMock.expectOne(URL).flush(pagina([PEDIDO], true));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /mostrar mais deste atendimento/i }));
    httpMock
      .expectOne(`${SessionPaths.meuProntuario}?consultaId=${CONSULTA_ID}&pagina=2&tamanhoPagina=10`)
      .flush(pagina([REGISTRO], false, 2));
    await assentar();

    expect(screen.getByText('Pressão controlada. Manter a caminhada diária.')).toBeTruthy();
    expect(screen.queryByRole('button', { name: /mostrar mais deste atendimento/i })).toBeNull();
  });
});
