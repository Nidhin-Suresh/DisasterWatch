import {
  Component,
  inject,
  signal
} from '@angular/core';

import { FormsModule } from '@angular/forms';

import {
  Router,
  RouterLink
} from '@angular/router';

import { Auth } from '../../services/auth';

import {
  GoogleSignIn
} from '../../components/google-sign-in/google-sign-in';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
    GoogleSignIn
  ],
  templateUrl: './register.html',
  styleUrl: './register.css'
})
export class Register {

  private readonly auth = inject(Auth);

  private readonly router = inject(Router);

  fullName = '';

  email = '';

  password = '';

  confirmPassword = '';

  loading = signal(false);

  googleLoading = signal(false);

  registered = signal(false);

  errorMessage = signal('');

  successMessage = signal('');

  showPassword = signal(false);

  resending = signal(false);

  togglePassword(): void {

    this.showPassword.update(value => !value);

  }

  // EMAIL REGISTRATION

  register(): void {

    if (
      this.loading() ||
      this.googleLoading()
    ) {
      return;
    }

    this.errorMessage.set('');

    this.successMessage.set('');

    if (
      !this.fullName.trim() ||
      !this.email.trim() ||
      !this.password
    ) {

      this.errorMessage.set(
        'Please complete all required fields.'
      );

      return;

    }

    if (this.password !== this.confirmPassword) {

      this.errorMessage.set(
        'Passwords do not match.'
      );

      return;

    }

    const validPassword =
      this.password.length >= 8 &&
      /[A-Z]/.test(this.password) &&
      /[a-z]/.test(this.password) &&
      /[0-9]/.test(this.password) &&
      /[^a-zA-Z0-9]/.test(this.password);

    if (!validPassword) {

      this.errorMessage.set(
        'Your password does not meet the password requirements.'
      );

      return;

    }

    this.loading.set(true);

    this.auth.register({

      fullName: this.fullName.trim(),

      email: this.email.trim(),

      password: this.password

    }).subscribe({

      next: response => {

        this.loading.set(false);

        this.registered.set(true);

        this.successMessage.set(response.message);

        this.password = '';

        this.confirmPassword = '';

      },

      error: error => {

        this.loading.set(false);

        this.errorMessage.set(
          error.error?.message ||
          'Registration failed. Please try again.'
        );

      }

    });

  }

  // GOOGLE REGISTRATION

  registerWithGoogle(
    credential: string
  ): void {

    if (
      this.loading() ||
      this.googleLoading() ||
      this.registered() ||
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

        this.confirmPassword = '';

        void this.router.navigateByUrl('/');

      },

      error: error => {

        this.googleLoading.set(false);

        this.errorMessage.set(
          error.error?.message ||
          'Google registration failed. Please try again.'
        );

      }

    });

  }

  // RESEND VERIFICATION

  resendVerification(): void {

    if (
      this.resending() ||
      this.loading() ||
      this.googleLoading() ||
      !this.email.trim()
    ) {
      return;
    }

    this.resending.set(true);

    this.errorMessage.set('');

    this.successMessage.set('');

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
          'Unable to resend verification email.'
        );

      }

    });

  }

}