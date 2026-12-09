import {
  Component,
  inject,
  signal
} from '@angular/core';

import { FormsModule } from '@angular/forms';

import {
  ActivatedRoute,
  RouterLink
} from '@angular/router';

import {
  PasswordService,
  validateNewPassword,
  getPasswordError
} from '../../services/password';

@Component({
  selector: 'app-reset-password',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './reset-password.html',
  styleUrl: '../password-form.css'
})
export class ResetPassword {

  private readonly passwordService =
    inject(PasswordService);

  private readonly route =
    inject(ActivatedRoute);

  private readonly userId =
    this.route.snapshot.queryParamMap.get('userId') ?? '';

  private readonly token =
    this.route.snapshot.queryParamMap.get('token') ?? '';

  readonly validLink =
    !!this.userId &&
    !!this.token &&
    this.userId.length <= 450 &&
    this.token.length <= 4096;

  newPassword = '';

  confirmPassword = '';

  readonly loading = signal(false);

  readonly errorMessage = signal('');

  readonly successMessage = signal('');

  readonly showPassword = signal(false);

  readonly showConfirmation = signal(false);

  togglePassword(): void {

    this.showPassword.update(value => !value);

  }

  toggleConfirmation(): void {

    this.showConfirmation.update(value => !value);

  }

  submit(): void {

    if (
      this.loading() ||
      !this.validLink ||
      this.successMessage()
    ) {
      return;
    }

    this.errorMessage.set('');

    const validationError = validateNewPassword(
      this.newPassword,
      this.confirmPassword
    );

    if (validationError) {

      this.errorMessage.set(validationError);

      return;
    }

    this.loading.set(true);

    this.passwordService.resetPassword({

      userId: this.userId,

      token: this.token,

      newPassword: this.newPassword,

      confirmPassword: this.confirmPassword

    }).subscribe({

      next: response => {

        this.loading.set(false);

        this.newPassword = '';

        this.confirmPassword = '';

        this.successMessage.set(
          response.message
        );

      },

      error: error => {

        this.loading.set(false);

        this.errorMessage.set(
          getPasswordError(
            error,
            'Unable to reset your password.'
          )
        );

      }

    });

  }

}