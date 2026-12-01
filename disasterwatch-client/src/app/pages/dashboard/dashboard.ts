
import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  DisasterEventService,
  DisasterEvent
} from '../../services/disaster-event';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css'
})
export class Dashboard implements OnInit {

  private disasterService = inject(DisasterEventService);

  events = signal<DisasterEvent[]>([]);
  loading = signal(true);
  errorMessage = signal('');

  ngOnInit(): void {
    this.loadEvents();
  }

  loadEvents(): void {
    this.loading.set(true);
    this.errorMessage.set('');

    console.log('Fetching disaster events...');

    this.disasterService.getAllEvents().subscribe({
      next: (data) => {
        console.log('API response received:', data.length);

        this.events.set(data);
        this.loading.set(false);

        console.log('Loading state:', this.loading());
      },
      error: (error) => {
        console.error('Error loading disaster events:', error);

        this.errorMessage.set('Unable to load disaster events.');
        this.loading.set(false);
      }
    });
  }

  countByType(type: string): number {
    return this.events().filter(
      event => event.type.toLowerCase() === type.toLowerCase()
    ).length;
  }
}
