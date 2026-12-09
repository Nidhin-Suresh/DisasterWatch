import {
  Component,
  inject,
  signal
} from '@angular/core';

import { FormsModule } from '@angular/forms';

import { RouterLink } from '@angular/router';

import {
  PasswordService,
  getPasswordError
} from '../../services/password';

@Component({
  selector: 'app-forgot-password',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './forgot-password.html',
  styleUrl: '../password-form.css'
})
export class ForgotPassword {

  private readonly passwordService =
    inject(PasswordService);

  email = '';

  readonly loading = signal(false);

  readonly errorMessage = signal('');

  readonly successMessage = signal('');

  submit(): void {

    if (this.loading()) {
      return;
    }

    this.errorMessage.set('');
    this.successMessage.set('');

    const email = this.email.trim();

    if (!email) {

      this.errorMessage.set(
        'Please enter your email address.'
      );

      return;
    }

    this.loading.set(true);

    this.passwordService
      .forgotPassword(email)
      .subscribe({

        next: response => {

          this.loading.set(false);

          this.successMessage.set(
            response.message
          );

        },

        error: error => {

          this.loading.set(false);

          this.errorMessage.set(
            getPasswordError(
              error,
              'Unable to request a password reset. Please try again.'
            )
          );

        }

      });

  }

}