
import {
  Component,
  AfterViewInit,
  OnChanges,
  OnDestroy,
  SimpleChanges,
  Input,
  ElementRef,
  ViewChild
} from '@angular/core';

import * as L from 'leaflet';
import 'leaflet.markercluster';

import { DisasterEvent } from '../../services/disaster-event';

@Component({
  selector: 'app-disaster-map',
  standalone: true,
  templateUrl: './disaster-map.html',
  styleUrl: './disaster-map.css'
})
export class DisasterMap implements AfterViewInit, OnChanges, OnDestroy {

  @Input() events: DisasterEvent[] = [];

  @ViewChild('mapContainer')
  mapContainer!: ElementRef<HTMLElement>;

  @ViewChild('mapElement')
  mapElement!: ElementRef<HTMLDivElement>;

  private map!: L.Map;
  private mapReady = false;

  private markersLayer = L.markerClusterGroup({

    showCoverageOnHover: false,
    spiderfyOnMaxZoom: true,
    disableClusteringAtZoom: 8,
    maxClusterRadius: 60,

    iconCreateFunction: (cluster: L.MarkerCluster) => {

      const count = cluster.getChildCount();

      const size =
        count < 10 ? 36 :
        count < 50 ? 44 :
        52;

      return L.divIcon({

        className: 'custom-cluster',

        html: `
          <div class="cluster-icon">
            ${count}
          </div>
        `,

        iconSize: [size, size],
        iconAnchor: [size / 2, size / 2]

      });
    }
  });

  ngAfterViewInit(): void {

    this.map = L.map(this.mapElement.nativeElement, {

      scrollWheelZoom: false,
      touchZoom: true,
      dragging: true,
      doubleClickZoom: true,
      zoomControl: true

    }).setView([20, 0], 2);

    L.tileLayer(
      'https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png',
      {
        attribution: '&copy; OpenStreetMap contributors',
        maxZoom: 18
      }
    ).addTo(this.map);

    this.markersLayer.addTo(this.map);

    this.mapReady = true;

    this.updateMarkers();

    setTimeout(() => {
      this.map.invalidateSize(true);
    }, 200);
  }

  async toggleFullscreen(): Promise<void> {

    const container = this.mapContainer.nativeElement;

    try {

      if (document.fullscreenElement === container) {

        await document.exitFullscreen();

      } else if (!document.fullscreenElement) {

        await container.requestFullscreen();

      }

      setTimeout(() => {

        if (this.map) {
          this.map.invalidateSize(true);
        }

      }, 300);

    } catch (error) {

      console.error('Fullscreen error:', error);

    }
  }

  ngOnChanges(changes: SimpleChanges): void {

    if (changes['events'] && this.mapReady) {
      this.updateMarkers();
    }
  }

  private updateMarkers(): void {

    this.markersLayer.clearLayers();

    this.events.forEach(event => {

      const color = this.getMarkerColor(event.type);

      const marker = L.marker(
        [event.latitude, event.longitude],
        {
          icon: L.divIcon({

            className: '',

            html: `
              <div style="
                width: 14px;
                height: 14px;
                background: ${color};
                border: 2px solid white;
                border-radius: 50%;
                box-shadow: 0 1px 4px rgba(0,0,0,0.5);
              "></div>
            `,

            iconSize: [18, 18],
            iconAnchor: [9, 9]

          })
        }
      );

      marker.bindPopup(`
        <strong>${this.escapeHtml(event.title)}</strong><br>
        Type: ${this.escapeHtml(event.type)}<br>
        Source: ${this.escapeHtml(event.source)}<br>
        Magnitude: ${event.magnitude ?? 'N/A'}<br>

        <a href="${this.safeEventUrl(event.url)}"
           target="_blank"
           rel="noopener noreferrer">
           View Details
        </a>
      `);

      marker.addTo(this.markersLayer);

    });
  }

  private getMarkerColor(type: string): string {

    switch (type.toLowerCase()) {

      case 'earthquake':
        return '#dc2626';

      case 'flood':
        return '#2563eb';

      case 'cyclone':
        return '#9333ea';

      case 'wildfire':
        return '#ea580c';

      default:
        return '#16a34a';
    }
  }

  private escapeHtml(value: string): string {

    return value.replace(/[&<>"']/g, character => {

      const entities: Record<string, string> = {
        '&': '&amp;',
        '<': '&lt;',
        '>': '&gt;',
        '"': '&quot;',
        "'": '&#39;'
      };

      return entities[character];
    });
  }

  private safeEventUrl(url: string | null): string {

    if (!url) {
      return '#';
    }

    try {

      const parsed = new URL(url);

      if (
        parsed.protocol === 'https:' ||
        parsed.protocol === 'http:'
      ) {
        return parsed.href;
      }

    } catch {
      // Ignore invalid URLs.
    }

    return '#';
  }

  ngOnDestroy(): void {

    if (this.map) {
      this.map.remove();
    }
  }
}
