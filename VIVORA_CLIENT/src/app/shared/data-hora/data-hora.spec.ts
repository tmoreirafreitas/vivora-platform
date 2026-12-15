import { horaRelogio, mesmoDia, rotuloDiaLongo, rotuloMesAno } from './data-hora';

// Formatadores do relógio de quem lê (instantes montados no fuso local).

describe('data-hora', () => {
  it('Deve_FormatarHoraEMinuto_Quando_RecebeInstanteIso', () => {
    expect(horaRelogio(new Date(2026, 11, 18, 14, 30).toISOString())).toBe('14:30');
  });

  it('Deve_EscreverDiaPorExtensoComInicialMaiuscula_Quando_RecebeData', () => {
    expect(rotuloDiaLongo(new Date(2026, 11, 18))).toBe('Sexta-feira, 18 de dezembro');
  });

  it('Deve_AceitarInstanteIso_Quando_RotuloDoDiaVemDaApi', () => {
    expect(rotuloDiaLongo(new Date(2026, 11, 18, 9).toISOString())).toBe(
      'Sexta-feira, 18 de dezembro',
    );
  });

  it('Deve_ReconhecerMesmoDia_Quando_HorariosDiferentesNoMesmoCalendario', () => {
    expect(mesmoDia(new Date(2026, 11, 18, 8), new Date(2026, 11, 18, 23, 59))).toBe(true);
  });

  it('Deve_DistinguirDias_Quando_DataOuMesOuAnoMudam', () => {
    const base = new Date(2026, 11, 18);
    expect(mesmoDia(base, new Date(2026, 11, 19))).toBe(false);
    expect(mesmoDia(base, new Date(2026, 10, 18))).toBe(false);
    expect(mesmoDia(base, new Date(2025, 11, 18))).toBe(false);
  });

  it('Deve_EscreverMesEAnoComInicialMaiuscula_Quando_AgrupaPorMes', () => {
    expect(rotuloMesAno(new Date(2026, 11, 7, 9).toISOString())).toBe('Dezembro de 2026');
  });
});
