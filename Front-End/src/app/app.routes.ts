import { Routes } from '@angular/router';
import { authGuard, customerPortalGuard, guestGuard, roleGuard } from './core/guards/auth.guard';
import { AppShellComponent } from './shared/components/app-shell.component';

// Every leaf route carries a `title`, so the browser tab reflects the current
// page instead of always showing the app name (Angular's default
// TitleStrategy copies the deepest title onto document.title).
export const routes: Routes = [
  {
    path: 'auth',
    children: [
      {
        path: 'login',
        title: 'Sign in · FleetFlow',
        canActivate: [guestGuard],
        loadComponent: () => import('./features/auth/login.component').then((m) => m.LoginComponent)
      },
      {
        path: 'register',
        title: 'Create account · FleetFlow',
        canActivate: [guestGuard],
        loadComponent: () => import('./features/auth/register.component').then((m) => m.RegisterComponent)
      },
      {
        path: 'forgot-password',
        title: 'Forgot password · FleetFlow',
        loadComponent: () =>
          import('./features/auth/forgot-password.component').then((m) => m.ForgotPasswordComponent)
      },
      {
        path: 'reset-password',
        title: 'Reset password · FleetFlow',
        loadComponent: () =>
          import('./features/auth/reset-password.component').then((m) => m.ResetPasswordComponent)
      },
      {
        path: 'confirm-email',
        title: 'Confirm email · FleetFlow',
        loadComponent: () =>
          import('./features/auth/confirm-email.component').then((m) => m.ConfirmEmailComponent)
      },
      {
        path: 'confirm-email-change',
        title: 'Confirm email change · FleetFlow',
        loadComponent: () =>
          import('./features/auth/confirm-email.component').then((m) => m.ConfirmEmailComponent)
      },
      { path: '', redirectTo: 'login', pathMatch: 'full' }
    ]
  },
  {
    path: '',
    component: AppShellComponent,
    canActivate: [authGuard],
    canActivateChild: [customerPortalGuard],
    children: [
      {
        path: 'dashboard',
        title: 'Control Tower · FleetFlow',
        loadComponent: () =>
          import('./features/dashboard/dashboard.component').then((m) => m.DashboardComponent)
      },
      {
        path: 'ai',
        title: 'AI Operations · FleetFlow',
        loadComponent: () =>
          import('./features/ai/ai-operations.component').then((m) => m.AiOperationsComponent)
      },
      {
        path: 'shipments',
        title: 'Shipments · FleetFlow',
        loadComponent: () =>
          import('./features/shipments/shipments-list.component').then((m) => m.ShipmentsListComponent)
      },
      {
        path: 'shipments/:id',
        title: 'Shipment details · FleetFlow',
        loadComponent: () =>
          import('./features/shipments/shipment-detail.component').then((m) => m.ShipmentDetailComponent)
      },
      {
        path: 'vehicles',
        title: 'Vehicles · FleetFlow',
        loadComponent: () =>
          import('./features/vehicles/vehicles.component').then((m) => m.VehiclesComponent)
      },
      {
        path: 'vehicles/:id',
        title: 'Vehicle details · FleetFlow',
        loadComponent: () =>
          import('./features/vehicles/vehicle-detail.component').then((m) => m.VehicleDetailComponent)
      },
      {
        path: 'drivers',
        title: 'Drivers · FleetFlow',
        loadComponent: () =>
          import('./features/drivers/drivers-list.component').then((m) => m.DriversListComponent)
      },
      {
        path: 'drivers/:id',
        title: 'Driver details · FleetFlow',
        loadComponent: () =>
          import('./features/drivers/driver-detail.component').then((m) => m.DriverDetailComponent)
      },
      {
        path: 'shifts',
        title: 'Shifts · FleetFlow',
        loadComponent: () => import('./features/shifts/shifts.component').then((m) => m.ShiftsComponent)
      },
      {
        path: 'warehouses',
        title: 'Warehouses · FleetFlow',
        loadComponent: () =>
          import('./features/warehouses/warehouses-list.component').then((m) => m.WarehousesListComponent)
      },
      {
        path: 'warehouses/:id',
        title: 'Warehouse details · FleetFlow',
        loadComponent: () =>
          import('./features/warehouses/warehouse-detail.component').then((m) => m.WarehouseDetailComponent)
      },
      {
        path: 'inventory',
        title: 'Inventory · FleetFlow',
        loadComponent: () =>
          import('./features/inventory/inventory.component').then((m) => m.InventoryComponent)
      },
      {
        path: 'invoices',
        title: 'Invoices · FleetFlow',
        loadComponent: () =>
          import('./features/invoices/invoices.component').then((m) => m.InvoicesComponent)
      },
      {
        path: 'invoices/:id',
        title: 'Invoice details · FleetFlow',
        loadComponent: () =>
          import('./features/invoices/invoice-detail.component').then((m) => m.InvoiceDetailComponent)
      },
      {
        path: 'payments',
        title: 'Payments · FleetFlow',
        loadComponent: () =>
          import('./features/payments/payments.component').then((m) => m.PaymentsComponent)
      },
      {
        path: 'claims',
        title: 'Insurance claims · FleetFlow',
        loadComponent: () =>
          import('./features/claims/claims-list.component').then((m) => m.ClaimsListComponent)
      },
      {
        path: 'claims/:id',
        title: 'Claim details · FleetFlow',
        loadComponent: () =>
          import('./features/claims/claim-detail.component').then((m) => m.ClaimDetailComponent)
      },
      {
        path: 'profile',
        title: 'Profile & security · FleetFlow',
        loadComponent: () =>
          import('./features/profile/profile.component').then((m) => m.ProfileComponent)
      },
      {
        path: 'admin/users',
        title: 'User administration · FleetFlow',
        canActivate: [roleGuard(['Admin', 'SuperAdmin'])],
        loadComponent: () =>
          import('./features/admin/admin-users.component').then((m) => m.AdminUsersComponent)
      },
      {
        path: 'admin/audit-logs',
        title: 'Audit trail · FleetFlow',
        canActivate: [roleGuard(['Admin', 'SuperAdmin'])],
        loadComponent: () =>
          import('./features/admin/audit-logs.component').then((m) => m.AuditLogsComponent)
      },
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' }
    ]
  },
  { path: '**', redirectTo: 'dashboard' }
];
