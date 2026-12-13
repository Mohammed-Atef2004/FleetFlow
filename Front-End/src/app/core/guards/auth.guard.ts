import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../services/auth.service';
import { ToastService } from '../services/toast.service';

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (auth.isAuthenticated()) return true;
  return router.createUrlTree(['/auth/login']);
};

export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.isAuthenticated()) return true;
  return router.createUrlTree([auth.userRole() === 'Customer' ? '/shipments' : '/dashboard']);
};

export const customerPortalGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (auth.userRole() !== 'Customer') return true;
  if (state.url.startsWith('/shipments') || state.url.startsWith('/profile') || state.url.startsWith('/claims') || state.url.startsWith('/invoices') || state.url.startsWith('/payments')) return true;
  return router.createUrlTree(['/shipments']);
};

export const roleGuard = (allowedRoles: string[]): CanActivateFn => {
  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);
    const toast = inject(ToastService);

    if (!auth.isAuthenticated()) {
      return router.createUrlTree(['/auth/login']);
    }

    if (allowedRoles.includes(auth.userRole())) {
      return true;
    }

    toast.error('Access Denied', `This area requires one of: ${allowedRoles.join(', ')}`);
    return router.createUrlTree(['/dashboard']);
  };
};
