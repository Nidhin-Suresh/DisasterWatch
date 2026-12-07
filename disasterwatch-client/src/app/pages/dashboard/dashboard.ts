import {
  Component,
  OnInit,
  inject,
  signal
} from '@angular/core';

import { CommonModule } from '@angular/common';

import {
  DisasterEventService,
  DisasterEvent
} from '../../services/disaster-event';

import { NotificationService } from '../../services/notification';
import { DisasterMap } from '../disaster-map/disaster-map';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule, DisasterMap],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css'
})
export class Dashboard implements OnInit {

  private disasterService = inject(DisasterEventService);

  notificationService = inject(NotificationService);

  events = signal<DisasterEvent[]>([]);
  loading = signal(true);
  refreshing = signal(false);
  errorMessage = signal('');

  selectedType = signal('All');
  selectedSource = signal('All');
  searchTerm = signal('');

  currentPage = signal(1);
  pageSize = 6;

  private readonly minimumRefreshDuration = 700;

  ngOnInit(): void {
    this.loadEvents();
    this.notificationService.startConnection();
  }

  loadEvents(isRefresh: boolean = false): void {

    if (this.refreshing()) {
      return;
    }

    const requestStartTime = Date.now();

    this.loading.set(true);
    this.refreshing.set(isRefresh);
    this.errorMessage.set('');

    this.disasterService.getAllEvents().subscribe({

      next: (data) => {

        const canonicalEvents = data.filter(
          event => event.canonicalEventId === null
        );

        this.events.set(canonicalEvents);
        this.currentPage.set(1);

        this.finishLoading(isRefresh, requestStartTime);
      },

      error: (error) => {

        console.error('Error loading disaster events:', error);

        this.errorMessage.set(
          'Unable to load disaster events. Please check your connection and try again.'
        );

        this.finishLoading(isRefresh, requestStartTime);
      }
    });
  }

  private finishLoading(
    isRefresh: boolean,
    requestStartTime: number
  ): void {

    const elapsed = Date.now() - requestStartTime;

    const remainingTime = isRefresh
      ? Math.max(0, this.minimumRefreshDuration - elapsed)
      : 0;

    setTimeout(() => {
      this.loading.set(false);
      this.refreshing.set(false);
    }, remainingTime);
  }

  get availableTypes(): string[] {
    return [
      ...new Set(
        this.events()
          .map(event => event.type)
          .filter(type => !!type)
      )
    ].sort();
  }

  get availableSources(): string[] {
    return [
      ...new Set(
        this.events()
          .map(event => event.source)
          .filter(source => !!source)
      )
    ].sort();
  }

  get filteredEvents(): DisasterEvent[] {

    const search = this.searchTerm().trim().toLowerCase();

    return this.events().filter(event => {

      const matchesType =
        this.selectedType() === 'All' ||
        event.type.toLowerCase() === this.selectedType().toLowerCase();

      const matchesSource =
        this.selectedSource() === 'All' ||
        event.source.toLowerCase() === this.selectedSource().toLowerCase();

      const matchesSearch =
        !search ||
        event.title.toLowerCase().includes(search) ||
        event.type.toLowerCase().includes(search) ||
        event.source.toLowerCase().includes(search);

      return matchesType && matchesSource && matchesSearch;
    });
  }

  get paginatedEvents(): DisasterEvent[] {

    const startIndex =
      (this.currentPage() - 1) * this.pageSize;

    return this.filteredEvents.slice(
      startIndex,
      startIndex + this.pageSize
    );
  }

  get totalPages(): number {
    return Math.ceil(this.filteredEvents.length / this.pageSize);
  }

  onTypeChange(value: string): void {
    this.selectedType.set(value);
    this.currentPage.set(1);
  }

  onSourceChange(value: string): void {
    this.selectedSource.set(value);
    this.currentPage.set(1);
  }

  onSearchChange(value: string): void {
    this.searchTerm.set(value);
    this.currentPage.set(1);
  }

  clearFilters(): void {
    this.selectedType.set('All');
    this.selectedSource.set('All');
    this.searchTerm.set('');
    this.currentPage.set(1);
  }

  changePage(page: number): void {

    if (page < 1 || page > this.totalPages) {
      return;
    }

    this.currentPage.set(page);
  }

  countByType(type: string): number {

    return this.events().filter(
      event => event.type.toLowerCase() === type.toLowerCase()
    ).length;
  }
}