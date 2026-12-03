
import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface AlertDisasterEvent {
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

export interface DisasterAlert {
  id: number;
  savedLocationId: number;
  disasterEventId: number;
  distanceKm: number;
  isRead: boolean;
  createdAt: string;
  disasterEvent: AlertDisasterEvent;
}

export interface AlertResponse {
  locationId: number;
  totalAlerts: number;
  unreadAlerts: number;
  alerts: DisasterAlert[];
}

export interface GenerateAlertResponse {
  message: string;
  totalGenerated: number;
}

@Injectable({
  providedIn: 'root'
})
export class AlertService {
  private http = inject(HttpClient);

  private apiUrl = 'http://localhost:5273/api/alerts';

  getAlertsByLocation(locationId: number): Observable<AlertResponse> {
    return this.http.get<AlertResponse>(
      `${this.apiUrl}/location/${locationId}`
    );
  }

  markAsRead(alertId: number): Observable<any> {
    return this.http.put(
      `${this.apiUrl}/${alertId}/read`,
      {}
    );
  }

  generateAlerts(): Observable<GenerateAlertResponse> {
    return this.http.post<GenerateAlertResponse>(
      `${this.apiUrl}/generate`,
      {}
    );
  }
}
