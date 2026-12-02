
import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface SavedLocation {
  id: number;
  name: string;
  latitude: number;
  longitude: number;
  alertRadiusKm: number;
  createdAt: string;
}

@Injectable({
  providedIn: 'root'
})
export class SavedLocationService {

  private http = inject(HttpClient);

  private apiUrl = 'http://localhost:5273/api/savedlocations';

  // Get all saved locations
  getAllLocations(): Observable<SavedLocation[]> {
    return this.http.get<SavedLocation[]>(this.apiUrl);
  }

  // Get a saved location by ID
  getLocationById(id: number): Observable<SavedLocation> {
    return this.http.get<SavedLocation>(`${this.apiUrl}/${id}`);
  }

  // Add a new saved location
  addLocation(location: Omit<SavedLocation, 'id' | 'createdAt'>): Observable<SavedLocation> {
    return this.http.post<SavedLocation>(this.apiUrl, location);
  }

  // Update an existing saved location
  updateLocation(
    id: number,
    location: Omit<SavedLocation, 'id' | 'createdAt'>
  ): Observable<SavedLocation> {
    return this.http.put<SavedLocation>(`${this.apiUrl}/${id}`, location);
  }

  // Delete a saved location
  deleteLocation(id: number): Observable<any> {
    return this.http.delete(`${this.apiUrl}/${id}`);
  }
}
