import { Routes } from '@angular/router';

import { AppLayout } from './layout/app-layout/app-layout';

import { Dashboard } from './pages/dashboard/dashboard';
import { SavedLocations } from './pages/saved-locations/saved-locations';
import { Alerts } from './pages/alerts/alerts';

import { VerifyEmail } from './pages/verify-email/verify-email';
import { Login } from './pages/login/login';
import { Register } from './pages/register/register';

import { ForgotPassword } from './pages/forgot-password/forgot-password';
import { ResetPassword } from './pages/reset-password/reset-password';
import { ChangePassword } from './pages/change-password/change-password';

import { authGuard } from './guards/auth-guard';

export const routes: Routes = [

  {
    path: 'login',
    component: Login
  },

  {
    path: 'register',
    component: Register
  },

  {
    path: 'verify-email',
    component: VerifyEmail
  },

  {
    path: 'forgot-password',
    component: ForgotPassword
  },

  {
    path: 'reset-password',
    component: ResetPassword
  },

  {
    path: '',
    component: AppLayout,
    canActivate: [authGuard],
    canActivateChild: [authGuard],

    children: [

      {
        path: '',
        component: Dashboard
      },

      {
        path: 'saved-locations',
        component: SavedLocations
      },

      {
        path: 'alerts',
        component: Alerts
      },

      {
        path: 'change-password',
        component: ChangePassword
      }

    ]
  },

  {
    path: '**',
    redirectTo: ''
  }

];