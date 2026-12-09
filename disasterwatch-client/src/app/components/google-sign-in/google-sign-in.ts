import {
  Component,
  AfterViewInit,
  OnDestroy,
  ElementRef,
  ViewChild,
  EventEmitter,
  Output,
  Input,
  NgZone,
  inject,
  signal
} from '@angular/core';

import {
  GOOGLE_CLIENT_ID
} from '../../config/google-auth.config';

interface GoogleCredentialResponse {
  credential: string;
  select_by?: string;
}

interface GoogleIdentityApi {

  initialize(config: {
    client_id: string;
    callback: (
      response: GoogleCredentialResponse
    ) => void;
    auto_select: boolean;
    ux_mode: 'popup';
  }): void;

  renderButton(
    parent: HTMLElement,
    options: {
      theme: 'outline';
      size: 'large';
      type: 'standard';
      shape: 'rectangular';
      text: 'signin_with' | 'signup_with';
      logo_alignment: 'left';
      width: number;
    }
  ): void;

  cancel(): void;

}

@Component({
  selector: 'app-google-sign-in',
  standalone: true,
  templateUrl: './google-sign-in.html',
  styleUrl: './google-sign-in.css'
})
export class GoogleSignIn
  implements AfterViewInit, OnDestroy {

  @Input()
  mode: 'signin' | 'signup' = 'signin';

  @Input()
  disabled = false;

  @Output()
  credentialReceived =
    new EventEmitter<string>();

  @ViewChild('googleButton')
  private googleButton!: ElementRef<HTMLDivElement>;

  private readonly zone = inject(NgZone);

  readonly ready = signal(false);

  readonly errorMessage = signal('');

  private retryTimer:
    ReturnType<typeof setTimeout> | null = null;

  private attempts = 0;

  private destroyed = false;

  private readonly maxAttempts = 40;

  ngAfterViewInit(): void {

    this.initializeGoogle();

  }

  private getGoogleApi():
    GoogleIdentityApi | undefined {

    const googleWindow = window as Window & {
      google?: {
        accounts?: {
          id?: GoogleIdentityApi;
        };
      };
    };

    return googleWindow.google?.accounts?.id;

  }

  private initializeGoogle(): void {

    if (this.destroyed) {
      return;
    }

    const googleApi = this.getGoogleApi();

    if (!googleApi) {

      this.attempts++;

      if (this.attempts >= this.maxAttempts) {

        this.errorMessage.set(
          'Google Sign-In is unavailable. Please refresh the page or use email and password.'
        );

        return;

      }

      this.retryTimer = setTimeout(() => {

        this.retryTimer = null;

        this.initializeGoogle();

      }, 250);

      return;

    }

    try {

      googleApi.initialize({

        client_id: GOOGLE_CLIENT_ID,

        auto_select: false,

        ux_mode: 'popup',

        callback: response => {

          this.zone.run(() => {

            if (
              this.destroyed ||
              this.disabled
            ) {
              return;
            }

            if (!response.credential) {

              this.errorMessage.set(
                'Google authentication did not return a valid credential.'
              );

              return;

            }

            this.errorMessage.set('');

            this.credentialReceived.emit(
              response.credential
            );

          });

        }

      });

      const container =
        this.googleButton.nativeElement;

      container.replaceChildren();

      const width = Math.min(
        400,
        Math.floor(container.clientWidth)
      );

      googleApi.renderButton(
        container,
        {
          theme: 'outline',

          size: 'large',

          type: 'standard',

          shape: 'rectangular',

          text: this.mode === 'signup'
            ? 'signup_with'
            : 'signin_with',

          logo_alignment: 'left',

          width: Math.max(200, width)
        }
      );

      this.ready.set(true);

    } catch {

      this.errorMessage.set(
        'Unable to initialize Google Sign-In. Please try again later.'
      );

    }

  }

  ngOnDestroy(): void {

    this.destroyed = true;

    if (this.retryTimer !== null) {

      clearTimeout(this.retryTimer);

      this.retryTimer = null;

    }

    this.getGoogleApi()?.cancel();

  }

}