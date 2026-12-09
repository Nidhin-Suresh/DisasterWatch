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
  PasswordService,
  validateNewPassword,
  getPasswordError
} from '../../services/password';

@Component({
  selector: 'app-change-password',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './change-password.html',
  styleUrl: '../password-form.css'
})
export class ChangePassword {

  private readonly auth = inject(Auth);

  private readonly router = inject(Router);

  private readonly passwordService =
    inject(PasswordService);

  currentPassword = '';

  newPassword = '';

  confirmPassword = '';

  readonly loading = signal(false);

  readonly errorMessage = signal('');

  readonly showCurrentPassword = signal(false);

  readonly showNewPassword = signal(false);

  readonly showConfirmation = signal(false);

  submit(): void {

    if (this.loading()) {
      return;
    }

    this.errorMessage.set('');

    if (!this.currentPassword) {

      this.errorMessage.set(
        'Please enter your current password.'
      );

      return;
    }

    const validationError = validateNewPassword(
      this.newPassword,
      this.confirmPassword
    );

    if (validationError) {

      this.errorMessage.set(validationError);

      return;
    }

    if (this.currentPassword === this.newPassword) {

      this.errorMessage.set(
        'Your new password must be different from your current password.'
      );

      return;
    }

    this.loading.set(true);

    this.passwordService.changePassword({

      currentPassword: this.currentPassword,

      newPassword: this.newPassword,

      confirmPassword: this.confirmPassword

    }).subscribe({

      next: async response => {

        this.currentPassword = '';

        this.newPassword = '';

        this.confirmPassword = '';

        window.alert(response.message);

        await this.auth.logout();

        await this.router.navigate(
          ['/login'],
          { replaceUrl: true }
        );

      },

      error: error => {

        this.loading.set(false);

        this.errorMessage.set(
          getPasswordError(
            error,
            'Unable to change your password.'
          )
        );

      }

    });

  }

}