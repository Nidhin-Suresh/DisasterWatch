import { Injectable, inject } from '@angular/core';
import {
  HttpClient,
  HttpErrorResponse
} from '@angular/common/http';

import { Observable, timeout } from 'rxjs';

import { AuthResponse } from './auth';

export interface ResetPasswordRequest {
  userId: string;
  token: string;
  newPassword: string;
  confirmPassword: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

@Injectable({
  providedIn: 'root'
})
export class PasswordService {

  private readonly http = inject(HttpClient);

  private readonly apiUrl =
    'http://localhost:5273/api/Auth';

  forgotPassword(
    email: string
  ): Observable<AuthResponse> {

    return this.http.post<AuthResponse>(
      `${this.apiUrl}/forgot-password`,
      { email }
    ).pipe(timeout(30000));

  }

  resetPassword(
    request: ResetPasswordRequest
  ): Observable<AuthResponse> {

    return this.http.post<AuthResponse>(
      `${this.apiUrl}/reset-password`,
      request
    ).pipe(timeout(30000));

  }

  changePassword(
    request: ChangePasswordRequest
  ): Observable<AuthResponse> {

    return this.http.post<AuthResponse>(
      `${this.apiUrl}/change-password`,
      request,
      { withCredentials: true }
    ).pipe(timeout(30000));

  }

}

export function validateNewPassword(
  password: string,
  confirmation: string
): string {

  if (password.length < 8 || password.length > 128) {
    return 'Password must contain 8 to 128 characters.';
  }

  if (
    !/[A-Z]/.test(password) ||
    !/[a-z]/.test(password) ||
    !/[0-9]/.test(password) ||
    !/[^a-zA-Z0-9]/.test(password)
  ) {
    return 'Password must include an uppercase letter, a lowercase letter, a number and a special character.';
  }

  if (password !== confirmation) {
    return 'Passwords do not match.';
  }

  return '';

}

export function getPasswordError(
  error: unknown,
  fallback: string
): string {

  if (!(error instanceof HttpErrorResponse)) {
    return fallback;
  }

  if (error.status === 0) {
    return 'Unable to connect to the server. Please try again.';
  }

  if (error.status === 429) {
    return 'Too many attempts. Please try again later.';
  }

  const errors = error.error?.errors;

  if (Array.isArray(errors)) {
    return errors.join(' ');
  }

  if (errors && typeof errors === 'object') {

    const messages = Object.values(errors)
      .flat()
      .filter(value => typeof value === 'string');

    if (messages.length > 0) {
      return messages.join(' ');
    }

  }

  return typeof error.error?.message === 'string'
    ? error.error.message
    : fallback;

}