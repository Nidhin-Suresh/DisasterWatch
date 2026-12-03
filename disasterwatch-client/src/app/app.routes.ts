
import { Routes } from '@angular/router';

import { Dashboard } from './pages/dashboard/dashboard';
import { SavedLocations } from './pages/saved-locations/saved-locations';
import { Alerts } from './pages/alerts/alerts';

export const routes: Routes = [
  {
    path: '',
    component: Dashboard
  },
  {
    path: 'saved-locations',
    component: SavedLocations
  },
  { path: 'alerts', component: Alerts },
  {
    path: '**',
    redirectTo: ''
  }
  
];
