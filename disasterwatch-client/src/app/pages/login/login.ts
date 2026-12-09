import {
  Component,
  inject,
  signal
} from '@angular/core';

import { FormsModule } from '@angular/forms';

import {
  ActivatedRoute,
  Router,
  RouterLink
} from '@angular/router';

import { Auth } from '../../services/auth';

import {
  GoogleSignIn
} from '../../components/google-sign-in/google-sign-in';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
    GoogleSignIn
  ],
  templateUrl: './login.html',
  styleUrl: './login.css'
})
export class Login {

  private readonly auth = inject(Auth);

  private readonly router = inject(Router);

  private readonly route = inject(ActivatedRoute);

  email = '';

  password = '';

  loading = signal(false);

  googleLoading = signal(false);

  errorMessage = signal('');

  successMessage = signal('');

  showPassword = signal(false);

  resending = signal(false);

  togglePassword(): void {

    this.showPassword.update(value => !value);

  }

  // EMAIL AND PASSWORD LOGIN

  login(): void {

    if (
      this.loading() ||
      this.googleLoading()
    ) {
      return;
    }

    this.errorMessage.set('');

    this.successMessage.set('');

    if (!this.email.trim() || !this.password) {

      this.errorMessage.set(
        'Please enter your email and password.'
      );

      return;

    }

    this.loading.set(true);

    this.auth.login({

      email: this.email.trim(),

      password: this.password

    }).subscribe({

      next: () => {

        this.loading.set(false);

        this.password = '';

        this.navigateAfterLogin();

      },

      error: error => {

        this.loading.set(false);

        this.errorMessage.set(
          error.error?.message ||
          'Unable to log in. Please check your credentials and try again.'
        );

      }

    });

  }

  // GOOGLE LOGIN

  loginWithGoogle(
    credential: string
  ): void {

    if (
      this.loading() ||
      this.googleLoading() ||
      !credential
    ) {
      return;
    }

    this.errorMessage.set('');

    this.successMessage.set('');

    this.googleLoading.set(true);

    this.auth.googleLogin(
      credential
    ).subscribe({

      next: () => {

        this.googleLoading.set(false);

        this.password = '';

        this.navigateAfterLogin();

      },

      error: error => {

        this.googleLoading.set(false);

        this.errorMessage.set(
          error.error?.message ||
          'Google Sign-In failed. Please try again.'
        );

      }

    });

  }

  // NAVIGATION AFTER AUTHENTICATION

  private navigateAfterLogin(): void {

    const returnUrl =
      this.route.snapshot.queryParamMap.get(
        'returnUrl'
      );

    const allowedRoutes = [
      '/',
      '/saved-locations',
      '/alerts'
    ];

    const destination =
      returnUrl && allowedRoutes.includes(returnUrl)
        ? returnUrl
        : '/';

    void this.router.navigateByUrl(destination);

  }

  // RESEND VERIFICATION

  resendVerification(): void {

    if (
      this.resending() ||
      this.loading() ||
      this.googleLoading()
    ) {
      return;
    }

    this.errorMessage.set('');

    this.successMessage.set('');

    if (!this.email.trim()) {

      this.errorMessage.set(
        'Enter your email address first.'
      );

      return;

    }

    this.resending.set(true);

    this.auth.resendVerification(
      this.email.trim()
    ).subscribe({

      next: response => {

        this.resending.set(false);

        this.successMessage.set(response.message);

      },

      error: error => {

        this.resending.set(false);

        this.errorMessage.set(
          error.error?.message ||
          'Unable to resend the verification email.'
        );

      }

    });

  }

}