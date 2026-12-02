
import { Injectable, signal } from '@angular/core';
import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState
} from '@microsoft/signalr';

export interface LiveAlert {
  id: number;
  savedLocationId: number;
  disasterEventId: number;
  distanceKm: number;
  createdAt: string;
}

@Injectable({
  providedIn: 'root'
})
export class NotificationService {
  private hubConnection?: HubConnection;

  alerts = signal<LiveAlert[]>([]);
  connectionStatus = signal('Disconnected');

  startConnection(): void {
    if (
      this.hubConnection?.state === HubConnectionState.Connected ||
      this.hubConnection?.state === HubConnectionState.Connecting
    ) {
      return;
    }

    this.hubConnection = new HubConnectionBuilder()
      .withUrl('http://localhost:5273/hubs/notifications')
      .withAutomaticReconnect()
      .build();

    this.hubConnection.on('ReceiveAlert', (alert: LiveAlert) => {
      console.log('New disaster alert received:', alert);

      this.alerts.update(currentAlerts => [
        alert,
        ...currentAlerts
      ]);
    });

    this.hubConnection.onreconnecting(() => {
      this.connectionStatus.set('Reconnecting');
    });

    this.hubConnection.onreconnected(() => {
      this.connectionStatus.set('Connected');
    });

    this.hubConnection.onclose(() => {
      this.connectionStatus.set('Disconnected');
    });

    this.hubConnection
      .start()
      .then(() => {
        console.log('SignalR connected successfully.');
        this.connectionStatus.set('Connected');
      })
      .catch(error => {
        console.error('SignalR connection failed:', error);
        this.connectionStatus.set('Disconnected');
      });
  }
}
