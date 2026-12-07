
import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

import {
  SavedLocationService,
  SavedLocation
} from '../../services/saved-location';

@Component({
  selector: 'app-saved-locations',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './saved-locations.html',
  styleUrl: './saved-locations.css'
})
export class SavedLocations implements OnInit {

  private locationService = inject(SavedLocationService);

  locations = signal<SavedLocation[]>([]);

  loading = signal(false);
  saving = signal(false);
  deletingId = signal<number | null>(null);
  showForm = signal(false);

  errorMessage = signal('');
  successMessage = signal('');

  editingId = signal<number | null>(null);

  locationForm = {
    name: '',
    latitude: 0,
    longitude: 0,
    alertRadiusKm: 50
  };

  ngOnInit(): void {
    this.loadLocations();
  }

  loadLocations(): void {
    this.loading.set(true);
    this.errorMessage.set('');

    this.locationService.getAllLocations().subscribe({
      next: (data) => {
        this.locations.set(data);
        this.loading.set(false);
      },
      error: (error) => {
        console.error('Error loading saved locations:', error);
        this.errorMessage.set('Unable to load saved locations.');
        this.loading.set(false);
      }
    });
  }

  openAddForm(): void {
    this.resetForm();
    this.showForm.set(true);
  }

  editLocation(location: SavedLocation): void {
    this.editingId.set(location.id);

    this.locationForm = {
      name: location.name,
      latitude: location.latitude,
      longitude: location.longitude,
      alertRadiusKm: location.alertRadiusKm
    };

    this.errorMessage.set('');
    this.successMessage.set('');
    this.showForm.set(true);
  }

  saveLocation(): void {
    this.errorMessage.set('');
    this.successMessage.set('');

    if (
      !this.locationForm.name.trim() ||
      !Number.isFinite(Number(this.locationForm.latitude)) ||
      this.locationForm.latitude < -90 ||
      this.locationForm.latitude > 90 ||
      !Number.isFinite(Number(this.locationForm.longitude)) ||
      this.locationForm.longitude < -180 ||
      this.locationForm.longitude > 180 ||
      !Number.isFinite(Number(this.locationForm.alertRadiusKm)) ||
      this.locationForm.alertRadiusKm <= 0
    ) {
      this.errorMessage.set('Please enter valid location details.');
      return;
    }

    if (this.saving() || this.deletingId() !== null) {
      return;
    }

    this.saving.set(true);

    const locationData = {
      name: this.locationForm.name.trim(),
      latitude: Number(this.locationForm.latitude),
      longitude: Number(this.locationForm.longitude),
      alertRadiusKm: Number(this.locationForm.alertRadiusKm)
    };

    const currentEditingId = this.editingId();

    const request = currentEditingId !== null
      ? this.locationService.updateLocation(currentEditingId, locationData)
      : this.locationService.addLocation(locationData);

    request.subscribe({
      next: () => {
        this.saving.set(false);

        this.successMessage.set(
          currentEditingId !== null
            ? 'Location updated successfully.'
            : 'Location added successfully.'
        );

        this.showForm.set(false);
        this.resetForm(false);
        this.loadLocations();
      },
      error: (error) => {
        console.error('Error saving location:', error);

        this.errorMessage.set(
          typeof error.error === 'string'
            ? error.error
            : 'Unable to save location. Please try again.'
        );

        this.saving.set(false);
      }
    });
  }

  deleteLocation(id: number): void {
    if (this.saving() || this.deletingId() !== null) {
      return;
    }

    const confirmed = window.confirm(
      'Are you sure you want to delete this saved location?'
    );

    if (!confirmed) {
      return;
    }

    this.errorMessage.set('');
    this.successMessage.set('');
    this.deletingId.set(id);

    this.locationService.deleteLocation(id).subscribe({
      next: () => {
        this.deletingId.set(null);
        this.successMessage.set('Location deleted successfully.');
        this.loadLocations();
      },
      error: (error) => {
        console.error('Error deleting location:', error);
        this.errorMessage.set('Unable to delete location.');
        this.deletingId.set(null);
      }
    });
  }

  cancelForm(): void {
    this.showForm.set(false);
    this.resetForm();
  }

  private resetForm(clearMessages: boolean = true): void {
    this.editingId.set(null);

    this.locationForm = {
      name: '',
      latitude: 0,
      longitude: 0,
      alertRadiusKm: 50
    };

    if (clearMessages) {
      this.errorMessage.set('');
      this.successMessage.set('');
    }
  }
}
