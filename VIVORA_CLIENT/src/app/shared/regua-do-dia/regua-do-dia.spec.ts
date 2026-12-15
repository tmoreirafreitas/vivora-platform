import { inputBinding } from '@angular/core';
import { screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { BlocoRegua, ReguaDoDia } from './regua-do-dia';

// Régua do dia: só apresenta os blocos recebidos que caem no dia exibido, na
// faixa 08h–18h estendida quando preciso, e a agulha do "agora" só no dia de hoje.
// Instantes montados no relógio local para o teste valer em qualquer fuso.

const DIA = new Date(2026, 11, 14);

function iso(hora: number, minuto = 0, dia = 14): string {
  return new Date(2026, 11, dia, hora, minuto).toISOString();
}

function bloco(id: string, inicio: string, fim: string, titulo = `Paciente ${id}`): BlocoRegua {
  return { id, inicio, fim, titulo };
}

async function renderizar(
  blocos: readonly BlocoRegua[],
  agora: Date | null = null,
): Promise<HTMLElement> {
  const { container } = await render(ReguaDoDia, {
    bindings: [
      inputBinding('blocos', () => blocos),
      inputBinding('dia', () => DIA),
      inputBinding('agora', () => agora),
    ],
  });
  return container as HTMLElement;
}

describe('ReguaDoDia', () => {
  it('Deve_ResumirAtendimentosEFaixaPadrao_Quando_BlocosCabemNoExpediente', async () => {
    await renderizar([bloco('1', iso(9), iso(9, 30)), bloco('2', iso(14), iso(15))]);

    expect(screen.getByRole('group', { name: /2 atendimentos entre 8h e 18h/i })).toBeTruthy();
    expect(screen.getByText('Paciente 1')).toBeTruthy();
    expect(screen.getByText('Paciente 2')).toBeTruthy();
  });

  it('Deve_EstenderAFaixa_Quando_AtendimentoComecaCedoETerminaTarde', async () => {
    await renderizar([bloco('1', iso(6, 30), iso(7)), bloco('2', iso(19), iso(19, 30))]);

    expect(screen.getByRole('group', { name: /entre 6h e 20h/i })).toBeTruthy();
  });

  it('Deve_IrAteMeiaNoite_Quando_AtendimentoAtravessaODia', async () => {
    await renderizar([bloco('1', iso(23), iso(0, 30, 15))]);

    expect(screen.getByRole('group', { name: /1 atendimento entre 8h e 24h/i })).toBeTruthy();
  });

  it('Deve_IgnorarBlocosDeOutroDia_Quando_ListaTrazDiasMisturados', async () => {
    await renderizar([bloco('1', iso(10, 0, 15), iso(11, 0, 15))]);

    expect(screen.getByRole('group', { name: /nenhum atendimento/i })).toBeTruthy();
    expect(screen.queryByText('Paciente 1')).toBeNull();
  });

  it('Deve_MostrarAgulhaDoAgora_Quando_DiaExibidoEHoje', async () => {
    const container = await renderizar([], new Date(2026, 11, 14, 11, 0));

    expect(container.querySelector('.regua__agora')).not.toBeNull();
  });

  it('Deve_OcultarAgulha_Quando_AgoraEDeOutroDia', async () => {
    const container = await renderizar([], new Date(2026, 11, 15, 11, 0));

    expect(container.querySelector('.regua__agora')).toBeNull();
  });

  it('Deve_OcultarAgulha_Quando_AgoraFicaForaDaFaixa', async () => {
    const container = await renderizar([], new Date(2026, 11, 14, 22, 0));

    expect(container.querySelector('.regua__agora')).toBeNull();
  });
});
