import { Routes } from '@angular/router';
import { guestGuard, memberGuard, signedInGuard } from './core/auth/guards';
import { Dashboard } from './features/dashboard/dashboard';
import { Login } from './features/login/login';
import { NotFound } from './features/not-found/not-found';
import { Onboarding } from './features/onboarding/onboarding';
import { PaymentDetails } from './features/payment-details/payment-details';
import { PaymentsList } from './features/payments-list/payments-list';
import { Register } from './features/register/register';
import { Shell } from './layout/shell';

export const routes: Routes = [
  { path: 'login', component: Login, canActivate: [guestGuard], title: 'Sign in · PayCore' },
  {
    path: 'register',
    component: Register,
    canActivate: [guestGuard],
    title: 'Create account · PayCore',
  },
  {
    path: 'onboarding',
    component: Onboarding,
    canActivate: [signedInGuard],
    title: 'Set up your business · PayCore',
  },
  {
    path: '',
    component: Shell,
    canActivate: [memberGuard],
    children: [
      {
        path: '',
        component: Dashboard,
        title: 'Overview · PayCore',
        data: { heading: 'Overview', hint: 'All payments for your business.' },
      },
      {
        path: 'payments',
        component: PaymentsList,
        title: 'Payments · PayCore',
        data: { heading: 'Payments', hint: 'Newest first. Select a payment to see its history.' },
      },
      {
        path: 'payments/:id',
        component: PaymentDetails,
        title: 'Payment · PayCore',
        data: { heading: 'Payment details' },
      },
      {
        path: '**',
        component: NotFound,
        title: 'Not found · PayCore',
        data: { heading: 'Not found' },
      },
    ],
  },
];
