import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  OnDestroy,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpClient } from '@angular/common/http';
import * as L from 'leaflet';

interface ResultadoGeocodificacao {
  lat: string;
  lon: string;
}

/**
 * Mapa do local de atendimento (Leaflet + OpenStreetMap), montado só quando
 * esta casca aparece (a expansão do endereço no perfil público). O contrato
 * do perfil não carrega coordenadas — só o endereço público em texto —,
 * então a coordenada é localizada em tempo de execução pelo Nominatim
 * (serviço público do OSM, sem chave e sem token nosso: o interceptor de
 * auth só anexa Bearer no prefixo da API, nunca aqui). Qualquer falha
 * (rede, endereço não localizado, biblioteca indisponível) vira aviso
 * honesto: o endereço em texto continua visível no perfil e nenhum dado é
 * inventado. Evolução natural: o backend guardar lat/lng do local único.
 */
@Component({
  selector: 'app-mapa-localizacao',
  templateUrl: './mapa-localizacao.html',
  styleUrl: './mapa-localizacao.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MapaLocalizacao implements AfterViewInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly destruir = inject(DestroyRef);
  private readonly container = viewChild<ElementRef<HTMLDivElement>>('mapa');

  /** Texto buscado no geocodificador (endereço + cidade + região). */
  readonly enderecoBusca = input('');

  protected readonly erroMapa = signal(false);
  private mapa: L.Map | null = null;

  ngAfterViewInit(): void {
    this.buscarCoordenadas();
  }

  ngOnDestroy(): void {
    this.mapa?.remove();
    this.mapa = null;
  }

  private buscarCoordenadas(): void {
    const termo = this.enderecoBusca().trim();
    if (!termo) {
      this.erroMapa.set(true);
      return;
    }
    this.http
      .get<ResultadoGeocodificacao[]>('https://nominatim.openstreetmap.org/search', {
        params: { format: 'json', limit: '1', q: termo },
      })
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (resultados) => {
          const primeiro = resultados[0];
          if (!primeiro) {
            this.erroMapa.set(true);
            return;
          }
          this.montarMapa(Number(primeiro.lat), Number(primeiro.lon));
        },
        error: () => this.erroMapa.set(true),
      });
  }

  private montarMapa(latitude: number, longitude: number): void {
    const elemento = this.container()?.nativeElement;
    if (!elemento || Number.isNaN(latitude) || Number.isNaN(longitude)) {
      this.erroMapa.set(true);
      return;
    }
    try {
      // circleMarker: os ícones padrão do Leaflet dependem de assets de
      // imagem que o empacotador não serve — o círculo é vetor, sem asset.
      this.mapa = L.map(elemento).setView([latitude, longitude], 15);
      L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        attribution:
          '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors',
      }).addTo(this.mapa);
      L.circleMarker([latitude, longitude], { radius: 8 }).addTo(this.mapa);
    } catch {
      this.erroMapa.set(true);
    }
  }
}
