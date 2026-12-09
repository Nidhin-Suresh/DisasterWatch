import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';

@Component({
  selector: 'app-verify-email',
  standalone: true,
  imports: [],
  templateUrl: './verify-email.html',
  styleUrl: './verify-email.css'
})
export class VerifyEmail implements OnInit {

  private http = inject(HttpClient);

  private readonly apiUrl =
    'http://localhost:5273/api/Auth/verify-email';

  status = signal<'loading' | 'success' | 'error'>('loading');

  message = signal(
    'Verifying your email address. Please wait...'
  );

  ngOnInit(): void {
    this.verifyEmail();
  }

  verifyEmail(): void {

    this.status.set('loading');

    this.message.set(
      'Verifying your email address. Please wait...'
    );

    const params = new URLSearchParams(window.location.search);

    const userId = params.get('userId');
    const token = params.get('token');

    if (!userId || !token) {

      this.status.set('error');

      this.message.set(
        'The verification link is invalid or incomplete. Please request a new verification email.'
      );

      return;
    }

    this.http.post<{ message: string }>(
      this.apiUrl,
      {
        userId,
        token
      }
    ).subscribe({

      next: (response) => {

        this.message.set(response.message);
        this.status.set('success');

      },

      error: (error: HttpErrorResponse) => {

        this.message.set(
          error.error?.message ||
          'Email verification failed. The link may have expired.'
        );

        this.status.set('error');

      }

    });
  }
}