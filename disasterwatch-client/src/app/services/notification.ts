import {
  Injectable,
  inject,
  signal
} from '@angular/core';

import { HttpClient } from '@angular/common/http';

import { Subscription } from 'rxjs';

import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState
} from '@microsoft/signalr';

import { Auth } from './auth';

export interface LiveAlert {
  id: number;
  savedLocationId: number;
  disasterEventId: number;
  distanceKm: number;
  createdAt: string;
}

export interface UnreadCountResponse {
  unreadCount: number;
}

@Injectable({
  providedIn: 'root'
})
export class NotificationService {

  private readonly auth = inject(Auth);

  private readonly http = inject(HttpClient);

  private readonly apiUrl =
    'http://localhost:5273/api/Alerts';

  private hubConnection?: HubConnection;

  private retryTimer:
    ReturnType<typeof setTimeout> | null = null;

  private unreadCountSubscription?: Subscription;

  private unreadRefreshTimer:
    ReturnType<typeof setTimeout> | null = null;

  alerts = signal<LiveAlert[]>([]);

  unreadCount = signal(0);

  connectionStatus = signal('Disconnected');

  // Retrieve the authenticated user's total unread alerts.
  refreshUnreadCount(): void {

    const userId = this.auth.currentUser()?.id;

    if (!this.auth.isAuthenticated() || !userId) {

      this.unreadCount.set(0);

      return;

    }

    this.unreadCountSubscription?.unsubscribe();

    this.unreadCountSubscription = this.http
      .get<UnreadCountResponse>(
        `${this.apiUrl}/unread-count`
      )
      .subscribe({

        next: response => {

          if (
            this.auth.isAuthenticated() &&
            this.auth.currentUser()?.id === userId
          ) {

            this.unreadCount.set(
              Math.max(0, response.unreadCount)
            );

          }

        },

        error: error => {

          console.error(
            'Unable to retrieve unread alert count:',
            error
          );

        }

      });

  }

  // Prevent excessive requests when several alerts
  // arrive within a short period.
  private scheduleUnreadCountRefresh(): void {

    if (this.unreadRefreshTimer !== null) {
      return;
    }

    this.unreadRefreshTimer = setTimeout(() => {

      this.unreadRefreshTimer = null;

      this.refreshUnreadCount();

    }, 250);

  }

  startConnection(): void {

    if (!this.auth.isAuthenticated()) {

      this.connectionStatus.set('Disconnected');

      return;

    }

    if (this.hubConnection) {
      return;
    }

    this.clearRetryTimer();

    // Retrieve existing unread alerts.
    this.refreshUnreadCount();

    this.connectionStatus.set('Connecting');

    const connection = new HubConnectionBuilder()
      .withUrl(
        'http://localhost:5273/hubs/notifications',
        {
          accessTokenFactory: async () => {

            const token =
              await this.auth.ensureAccessToken();

            return token ?? '';

          }
        }
      )
      .withAutomaticReconnect([
        0,
        2000,
        5000,
        10000,
        30000
      ])
      .build();

    this.hubConnection = connection;

    connection.on(
      'ReceiveAlert',
      (alert: LiveAlert) => {

        if (
          this.hubConnection !== connection ||
          !this.auth.isAuthenticated()
        ) {
          return;
        }

        this.alerts.update(currentAlerts => {

          if (
            currentAlerts.some(
              item => item.id === alert.id
            )
          ) {
            return currentAlerts;
          }

          return [
            alert,
            ...currentAlerts
          ];

        });

        // Refresh the actual unread count.
        this.scheduleUnreadCountRefresh();

      }
    );

    // Receive read-status changes from the backend.
    connection.on(
      'UnreadAlertsChanged',
      () => {

        if (
          this.hubConnection !== connection ||
          !this.auth.isAuthenticated()
        ) {
          return;
        }

        this.scheduleUnreadCountRefresh();

      }
    );

    connection.onreconnecting(() => {

      if (this.hubConnection === connection) {

        this.connectionStatus.set(
          'Reconnecting'
        );

      }

    });

    connection.onreconnected(() => {

      if (this.hubConnection === connection) {

        this.connectionStatus.set(
          'Connected'
        );

        // Retrieve any unread alerts received
        // while the connection was unavailable.
        this.refreshUnreadCount();

      }

    });

    connection.onclose(() => {

      if (this.hubConnection !== connection) {
        return;
      }

      this.hubConnection = undefined;

      this.connectionStatus.set(
        'Disconnected'
      );

      this.scheduleReconnect();

    });

    connection.start()
      .then(() => {

        if (this.hubConnection !== connection) {
          return;
        }

        console.log(
          'Authenticated SignalR connection established.'
        );

        this.connectionStatus.set(
          'Connected'
        );

        this.refreshUnreadCount();

      })
      .catch(error => {

        if (this.hubConnection !== connection) {
          return;
        }

        console.error(
          'SignalR connection failed:',
          error
        );

        this.hubConnection = undefined;

        this.connectionStatus.set(
          'Disconnected'
        );

        this.scheduleReconnect();

      });

  }

  async stopConnection(): Promise<void> {

    this.clearRetryTimer();

    // Cancel pending unread-count requests.
    this.unreadCountSubscription?.unsubscribe();

    this.unreadCountSubscription = undefined;

    if (this.unreadRefreshTimer !== null) {

      clearTimeout(this.unreadRefreshTimer);

      this.unreadRefreshTimer = null;

    }

    const connection = this.hubConnection;

    this.hubConnection = undefined;

    this.alerts.set([]);

    this.unreadCount.set(0);

    this.connectionStatus.set(
      'Disconnected'
    );

    if (!connection) {
      return;
    }

    connection.off('ReceiveAlert');

    connection.off('UnreadAlertsChanged');

    try {

      if (
        connection.state !==
        HubConnectionState.Disconnected
      ) {

        await connection.stop();

      }

    } catch (error) {

      console.error(
        'Error stopping SignalR connection:',
        error
      );

    }

  }

  private scheduleReconnect(): void {

    this.clearRetryTimer();

    if (!this.auth.isAuthenticated()) {
      return;
    }

    this.retryTimer = setTimeout(() => {

      this.retryTimer = null;

      if (this.auth.isAuthenticated()) {

        this.startConnection();

      }

    }, 5000);

  }

  private clearRetryTimer(): void {

    if (this.retryTimer !== null) {

      clearTimeout(this.retryTimer);

      this.retryTimer = null;

    }

  }

}