
import {
  Component,
  OnInit,
  OnDestroy,
  inject,
  signal,
  effect
} from '@angular/core';

import { CommonModule } from '@angular/common';

import {
  SavedLocationService,
  SavedLocation
} from '../../services/saved-location';

import {
  AlertService,
  DisasterAlert
} from '../../services/alert';

import { NotificationService } from '../../services/notification';

@Component({
  selector: 'app-alerts',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './alerts.html',
  styleUrl: './alerts.css'
})
export class Alerts implements OnInit, OnDestroy {

  private locationService = inject(SavedLocationService);
  private alertService = inject(AlertService);
  private notificationService = inject(NotificationService);

  locations = signal<SavedLocation[]>([]);
  alerts = signal<DisasterAlert[]>([]);

  selectedLocationId = signal<number | null>(null);

  totalAlerts = signal(0);
  unreadAlerts = signal(0);

  loading = signal(false);
  generating = signal(false);

  errorMessage = signal('');
  successMessage = signal('');

  connectionStatus = this.notificationService.connectionStatus;

  private lastProcessedLiveAlertId: number | null = null;

  private liveAlertEffect = effect(() => {
    const liveAlerts = this.notificationService.alerts();

    if (liveAlerts.length === 0) {
      return;
    }

    const latestAlert = liveAlerts[0];
    const selectedId = this.selectedLocationId();

    if (
      selectedId !== null &&
      latestAlert.savedLocationId === selectedId &&
      latestAlert.id !== this.lastProcessedLiveAlertId
    ) {
      this.lastProcessedLiveAlertId = latestAlert.id;
      this.loadAlerts();
    }
  });

  ngOnInit(): void {
    this.notificationService.startConnection();
    this.loadLocations();
  }

  ngOnDestroy(): void {
    this.liveAlertEffect.destroy();
  }

  loadLocations(): void {
    this.locationService.getAllLocations().subscribe({
      next: (data) => {
        this.locations.set(data);

        if (data.length > 0) {
          const firstLocationId = data[0].id;
          this.selectedLocationId.set(firstLocationId);
          this.loadAlerts();
        } else {
          this.alerts.set([]);
          this.totalAlerts.set(0);
          this.unreadAlerts.set(0);
        }
      },
      error: (error) => {
        console.error('Error loading saved locations:', error);
        this.errorMessage.set('Unable to load saved locations.');
      }
    });
  }

  onLocationChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const locationId = Number(value);

    this.selectedLocationId.set(locationId);
    this.loadAlerts();
  }

  loadAlerts(): void {
    const locationId = this.selectedLocationId();

    if (locationId === null) {
      return;
    }

    this.loading.set(true);
    this.errorMessage.set('');

    this.alertService.getAlertsByLocation(locationId).subscribe({
      next: (response) => {
        this.alerts.set(response.alerts);
        this.totalAlerts.set(response.totalAlerts);
        this.unreadAlerts.set(response.unreadAlerts);
        this.loading.set(false);
      },
      error: (error) => {
        console.error('Error loading alerts:', error);
        this.errorMessage.set('Unable to load alerts.');
        this.loading.set(false);
      }
    });
  }

  generateAlerts(): void {
    if (this.generating()) {
      return;
    }

    this.generating.set(true);
    this.errorMessage.set('');
    this.successMessage.set('');

    this.alertService.generateAlerts().subscribe({
      next: (response) => {
        this.generating.set(false);

        this.successMessage.set(
          `Alert generation completed. ${response.totalGenerated} new alert(s) generated.`
        );

        this.loadAlerts();
      },
      error: (error) => {
        console.error('Error generating alerts:', error);
        this.errorMessage.set('Unable to generate alerts.');
        this.generating.set(false);
      }
    });
  }

  markAsRead(alert: DisasterAlert): void {
    if (alert.isRead) {
      return;
    }

    this.alertService.markAsRead(alert.id).subscribe({
      next: () => {
        this.alerts.update(current =>
          current.map(item =>
            item.id === alert.id
              ? { ...item, isRead: true }
              : item
          )
        );

        this.unreadAlerts.update(count => Math.max(0, count - 1));
      },
      error: (error) => {
        console.error('Error marking alert as read:', error);
        this.errorMessage.set('Unable to mark alert as read.');
      }
    });
  }
}
