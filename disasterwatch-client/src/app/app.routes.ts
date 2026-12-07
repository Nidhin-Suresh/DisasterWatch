import { Routes } from '@angular/router';

import { AppLayout } from './layout/app-layout/app-layout';
import { Dashboard } from './pages/dashboard/dashboard';
import { SavedLocations } from './pages/saved-locations/saved-locations';
import { Alerts } from './pages/alerts/alerts';

export const routes: Routes = [
  {
    path: '',
    component: AppLayout,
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
      }
    ]
  },
  {
    path: '**',
    redirectTo: ''
  }
];