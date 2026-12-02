
import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface DisasterEvent {
  id: number;
  source: string;
  externalId: string;
  type: string;
  title: string;
  magnitude: number | null;
  latitude: number;
  longitude: number;
  occurredAt: string;
  url: string | null;
  canonicalEventId: number | null;
}

@Injectable({
  providedIn: 'root'
})
export class DisasterEventService {
  private http = inject(HttpClient);

  private apiUrl = 'http://localhost:5273/api/events';

  getAllEvents(): Observable<DisasterEvent[]> {
    return this.http.get<DisasterEvent[]>(this.apiUrl);
  }

  getEventById(id: number): Observable<DisasterEvent> {
    return this.http.get<DisasterEvent>(`${this.apiUrl}/${id}`);
  }

  
}
