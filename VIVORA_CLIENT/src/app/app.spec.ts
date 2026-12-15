import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { App } from './app';
import { routes } from './app.routes';

// HU-002: o cabeçalho (dentro da landing) ancora o arranque de sessão — os
// testes da aplicação usam o HttpClient de teste para atender essa renovação.
const httpProviders = [provideHttpClient(), provideHttpClientTesting()];

describe('App', () => {
  it('Deve_Exibir_Casca_Com_AreaDoRoteador_Quando_Criar_A_Aplicacao', async () => {
    const { fixture } = await render(App, {
      providers: [provideRouter(routes), ...httpProviders],
    });

    expect(fixture.componentInstance).toBeTruthy();
    expect(fixture.nativeElement.querySelector('router-outlet')).toBeTruthy();
  });

  it('Deve_Exibir_Plataforma_VIVORA_Quando_Abrir_A_Rota_Raiz', async () => {
    const { fixture } = await render(App, {
      providers: [provideRouter(routes), ...httpProviders],
    });

    // Em testes a navegação inicial é desabilitada; navegar para '/' é o
    // equivalente do usuário abrir a aplicação na raiz (convenção Angular).
    await TestBed.inject(Router).navigate(['/']);
    await fixture.whenStable();

    const titulo = await screen.findByRole('heading', { level: 1 });
    expect(titulo.textContent).toContain('confirmado na hora');
    expect(await screen.findByRole('banner')).toBeTruthy();
  });
});
