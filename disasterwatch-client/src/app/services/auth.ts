import {
  Injectable,
  inject,
  signal,
  computed
} from '@angular/core';

import {
  HttpClient,
  HttpErrorResponse
} from '@angular/common/http';

import {
  Observable,
  firstValueFrom,
  from,
  defer,
  timeout
} from 'rxjs';

export interface AuthUser {
  id: string;
  fullName: string;
  email: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface RegisterRequest {
  fullName: string;
  email: string;
  password: string;
}

export interface GoogleLoginRequest {
  credential: string;
}

export interface LoginResponse {
  message: string;
  accessToken: string;
  tokenType: string;
  expiresAt: string;
  user: AuthUser;
}

export interface AuthResponse {
  message: string;
}

@Injectable({
  providedIn: 'root'
})
export class Auth {

  private readonly http = inject(HttpClient);

  private readonly apiUrl =
    'http://localhost:5273/api/Auth';

  private readonly accessTokenState =
    signal<string | null>(null);

  private readonly userState =
    signal<AuthUser | null>(null);

  private readonly expiresAtState =
    signal<string | null>(null);

  private readonly initializedState =
    signal(false);

  private readonly loggingOutState =
    signal(false);

  private expirationTimer:
    ReturnType<typeof setTimeout> | null = null;

  private refreshPromise:
    Promise<string | null> | null = null;

  private initializationPromise:
    Promise<void> | null = null;

  private logoutPromise:
    Promise<void> | null = null;

  private sessionVersion = 0;

  private sessionQueue: Promise<unknown> =
    Promise.resolve();

  private readonly sessionChannel =
    typeof BroadcastChannel !== 'undefined'
      ? new BroadcastChannel('disasterwatch-auth')
      : null;

  readonly currentUser =
    this.userState.asReadonly();

  readonly accessToken =
    this.accessTokenState.asReadonly();

  readonly expiresAt =
    this.expiresAtState.asReadonly();

  readonly initialized =
    this.initializedState.asReadonly();

  readonly loggingOut =
    this.loggingOutState.asReadonly();

  readonly isAuthenticated = computed(() => {

    return (
      !!this.accessTokenState() &&
      !!this.userState() &&
      !this.loggingOutState()
    );

  });

  constructor() {

    if (this.sessionChannel) {

      this.sessionChannel.onmessage = event => {

        if (
          event.data?.type === 'logout' ||
          event.data?.type === 'session-replaced'
        ) {

          this.sessionVersion++;

          this.clearSession();

        }

      };

    }

  }

  // INITIALIZE SESSION

  initialize(): Promise<void> {

    if (this.initializationPromise) {
      return this.initializationPromise;
    }

    this.initializationPromise = (async () => {

      try {

        await this.refreshAccessToken();

      } finally {

        this.initializedState.set(true);

      }

    })();

    return this.initializationPromise;

  }

  // REGISTER

  register(
    request: RegisterRequest
  ): Observable<AuthResponse> {

    return this.http.post<AuthResponse>(
      `${this.apiUrl}/register`,
      request
    );

  }

  // EMAIL AND PASSWORD LOGIN

  login(
    request: LoginRequest
  ): Observable<LoginResponse> {

    return this.authenticate(
      'login',
      request
    );

  }

  // GOOGLE LOGIN

  googleLogin(
    credential: string
  ): Observable<LoginResponse> {

    const request: GoogleLoginRequest = {
      credential
    };

    return this.authenticate(
      'google-login',
      request
    );

  }

  // COMMON AUTHENTICATION FLOW

  private authenticate(
    endpoint: 'login' | 'google-login',
    request: LoginRequest | GoogleLoginRequest
  ): Observable<LoginResponse> {

    return defer(() => {

      const version = ++this.sessionVersion;

      this.clearSession();

      return from(
        this.runSessionOperation(async () => {

          if (
            version !== this.sessionVersion ||
            this.loggingOutState()
          ) {

            throw new Error(
              'The authentication session changed.'
            );

          }

          const response = await firstValueFrom(
            this.http.post<LoginResponse>(
              `${this.apiUrl}/${endpoint}`,
              request,
              {
                withCredentials: true
              }
            ).pipe(timeout(30000))
          );

          if (version !== this.sessionVersion) {

            throw new Error(
              'The authentication session changed.'
            );

          }

          this.setSession(response);

          this.initializedState.set(true);

          this.sessionChannel?.postMessage({
            type: 'session-replaced'
          });

          return response;

        })
      );

    });

  }

  // VERIFY EMAIL

  verifyEmail(
    userId: string,
    token: string
  ): Observable<AuthResponse> {

    return this.http.post<AuthResponse>(
      `${this.apiUrl}/verify-email`,
      {
        userId,
        token
      }
    );

  }

  // RESEND VERIFICATION

  resendVerification(
    email: string
  ): Observable<AuthResponse> {

    return this.http.post<AuthResponse>(
      `${this.apiUrl}/resend-verification`,
      {
        email
      }
    );

  }

  // RESTORE OR REFRESH SESSION

  refreshAccessToken(): Promise<string | null> {

    if (this.loggingOutState()) {
      return Promise.resolve(null);
    }

    if (this.refreshPromise) {
      return this.refreshPromise;
    }

    const version = this.sessionVersion;

    const operation = this.runSessionOperation(
      async () => {

        if (
          version !== this.sessionVersion ||
          this.loggingOutState()
        ) {
          return null;
        }

        try {

          const response = await firstValueFrom(
            this.http.post<LoginResponse>(
              `${this.apiUrl}/refresh`,
              {},
              {
                withCredentials: true
              }
            ).pipe(timeout(15000))
          );

          if (
            version !== this.sessionVersion ||
            this.loggingOutState()
          ) {
            return null;
          }

          this.setSession(response);

          return response.accessToken;

        } catch (error) {

          if (version !== this.sessionVersion) {
            return null;
          }

          if (
            error instanceof HttpErrorResponse &&
            (error.status === 401 ||
             error.status === 403)
          ) {

            this.clearSession();

            return null;

          }

          console.warn(
            'Unable to refresh the authentication session.'
          );

          const currentToken =
            this.getAccessToken();

          if (currentToken) {

            this.scheduleRefresh(5000);

            return null;

          }

          this.clearSession();

          return null;

        }

      }
    );

    this.refreshPromise = operation.finally(() => {

      this.refreshPromise = null;

    });

    return this.refreshPromise;

  }

  // RETURN A VALID ACCESS TOKEN

  getAccessToken(): string | null {

    if (
      this.loggingOutState() ||
      this.isTokenExpired()
    ) {
      return null;
    }

    return this.accessTokenState();

  }

  async ensureAccessToken(): Promise<string | null> {

    if (this.loggingOutState()) {
      return null;
    }

    const token = this.getAccessToken();

    if (token) {
      return token;
    }

    if (!this.initializedState()) {

      await this.initialize();

      return this.getAccessToken();

    }

    if (!this.userState()) {
      return null;
    }

    return this.refreshAccessToken();

  }

  isTokenExpired(): boolean {

    const expiresAt = this.expiresAtState();

    if (!expiresAt) {
      return true;
    }

    const expirationTime =
      new Date(expiresAt).getTime();

    return (
      !Number.isFinite(expirationTime) ||
      expirationTime <= Date.now()
    );

  }

  // STORE AUTHENTICATION SESSION

  private setSession(
    response: LoginResponse
  ): void {

    const expirationTime =
      new Date(response.expiresAt).getTime();

    const remainingTime =
      expirationTime - Date.now();

    if (
      !response.accessToken ||
      !response.user ||
      !Number.isFinite(expirationTime) ||
      remainingTime <= 0
    ) {

      this.clearSession();

      throw new Error(
        'The server returned an invalid authentication session.'
      );

    }

    this.accessTokenState.set(
      response.accessToken
    );

    this.userState.set(
      response.user
    );

    this.expiresAtState.set(
      response.expiresAt
    );

    this.scheduleRefresh(
      Math.max(1000, remainingTime - 60000)
    );

  }

  // AUTOMATIC TOKEN RENEWAL

  private scheduleRefresh(
    delay: number
  ): void {

    this.clearExpirationTimer();

    this.expirationTimer = setTimeout(() => {

      this.expirationTimer = null;

      if (
        this.userState() &&
        !this.loggingOutState()
      ) {

        void this.refreshAccessToken();

      }

    }, delay);

  }

  // SERVER-SIDE LOGOUT

  logout(): Promise<void> {

    if (this.logoutPromise) {
      return this.logoutPromise;
    }

    this.sessionVersion++;

    this.loggingOutState.set(true);

    this.clearSession();

    this.sessionChannel?.postMessage({
      type: 'logout'
    });

    this.logoutPromise = this.runSessionOperation(
      async () => {

        try {

          await firstValueFrom(
            this.http.post<AuthResponse>(
              `${this.apiUrl}/logout`,
              {},
              {
                withCredentials: true
              }
            ).pipe(timeout(15000))
          );

        } catch (error) {

          console.error(
            'Server-side logout could not be confirmed.',
            error
          );

          window.alert(
            'You have been signed out locally, but the server session could not be revoked. Please reconnect and sign out again.'
          );

        } finally {

          this.clearSession();

          this.loggingOutState.set(false);

          this.initializedState.set(true);

        }

      }
    ).finally(() => {

      this.logoutPromise = null;

    });

    return this.logoutPromise;

  }

  // COORDINATE SESSION OPERATIONS

  private runSessionOperation<T>(
    operation: () => Promise<T>
  ): Promise<T> {

    const execute = async (): Promise<T> => {

      if (
        typeof navigator !== 'undefined' &&
        navigator.locks
      ) {

        return navigator.locks.request(
          'disasterwatch-auth-session',
          () => operation()
        );

      }

      return operation();

    };

    const result = this.sessionQueue.then(
      execute,
      execute
    );

    this.sessionQueue = result.then(
      () => undefined,
      () => undefined
    );

    return result;

  }

  // CLEAR LOCAL SESSION

  private clearSession(): void {

    this.clearExpirationTimer();

    this.accessTokenState.set(null);

    this.userState.set(null);

    this.expiresAtState.set(null);

  }

  private clearExpirationTimer(): void {

    if (this.expirationTimer !== null) {

      clearTimeout(this.expirationTimer);

      this.expirationTimer = null;

    }

  }

}