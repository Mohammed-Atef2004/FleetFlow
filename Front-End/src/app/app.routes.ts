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
        title: 'Sign in · SLFMS',
        canActivate: [guestGuard],
        loadComponent: () => import('./features/auth/login.component').then((m) => m.LoginComponent)
      },
      {
        path: 'register',
        title: 'Create account · SLFMS',
        canActivate: [guestGuard],
        loadComponent: () => import('./features/auth/register.component').then((m) => m.RegisterComponent)
      },
      {
        path: 'forgot-password',
        title: 'Forgot password · SLFMS',
        loadComponent: () =>
          import('./features/auth/forgot-password.component').then((m) => m.ForgotPasswordComponent)
      },
      {
        path: 'reset-password',
        title: 'Reset password · SLFMS',
        loadComponent: () =>
          import('./features/auth/reset-password.component').then((m) => m.ResetPasswordComponent)
      },
      {
        path: 'confirm-email',
        title: 'Confirm email · SLFMS',
        loadComponent: () =>
          import('./features/auth/confirm-email.component').then((m) => m.ConfirmEmailComponent)
      },
      {
        path: 'confirm-email-change',
        title: 'Confirm email change · SLFMS',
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
        title: 'Control Tower · SLFMS',
        loadComponent: () =>
          import('./features/dashboard/dashboard.component').then((m) => m.DashboardComponent)
      },
      {
        path: 'ai',
        title: 'AI Operations · SLFMS',
        loadComponent: () =>
          import('./features/ai/ai-operations.component').then((m) => m.AiOperationsComponent)
      },
      {
        path: 'shipments',
        title: 'Shipments · SLFMS',
        loadComponent: () =>
          import('./features/shipments/shipments-list.component').then((m) => m.ShipmentsListComponent)
      },
      {
        path: 'shipments/:id',
        title: 'Shipment details · SLFMS',
        loadComponent: () =>
          import('./features/shipments/shipment-detail.component').then((m) => m.ShipmentDetailComponent)
      },
      {
        path: 'vehicles',
        title: 'Vehicles · SLFMS',
        loadComponent: () =>
          import('./features/vehicles/vehicles.component').then((m) => m.VehiclesComponent)
      },
      {
        path: 'vehicles/:id',
        title: 'Vehicle details · SLFMS',
        loadComponent: () =>
          import('./features/vehicles/vehicle-detail.component').then((m) => m.VehicleDetailComponent)
      },
      {
        path: 'drivers',
        title: 'Drivers · SLFMS',
        loadComponent: () =>
          import('./features/drivers/drivers-list.component').then((m) => m.DriversListComponent)
      },
      {
        path: 'drivers/:id',
        title: 'Driver details · SLFMS',
        loadComponent: () =>
          import('./features/drivers/driver-detail.component').then((m) => m.DriverDetailComponent)
      },
      {
        path: 'shifts',
        title: 'Shifts · SLFMS',
        loadComponent: () => import('./features/shifts/shifts.component').then((m) => m.ShiftsComponent)
      },
      {
        path: 'warehouses',
        title: 'Warehouses · SLFMS',
        loadComponent: () =>
          import('./features/warehouses/warehouses-list.component').then((m) => m.WarehousesListComponent)
      },
      {
        path: 'warehouses/:id',
        title: 'Warehouse details · SLFMS',
        loadComponent: () =>
          import('./features/warehouses/warehouse-detail.component').then((m) => m.WarehouseDetailComponent)
      },
      {
        path: 'inventory',
        title: 'Inventory · SLFMS',
        loadComponent: () =>
          import('./features/inventory/inventory.component').then((m) => m.InventoryComponent)
      },
      {
        path: 'invoices',
        title: 'Invoices · SLFMS',
        loadComponent: () =>
          import('./features/invoices/invoices.component').then((m) => m.InvoicesComponent)
      },
      {
        path: 'invoices/:id',
        title: 'Invoice details · SLFMS',
        loadComponent: () =>
          import('./features/invoices/invoice-detail.component').then((m) => m.InvoiceDetailComponent)
      },
      {
        path: 'payments',
        title: 'Payments · SLFMS',
        loadComponent: () =>
          import('./features/payments/payments.component').then((m) => m.PaymentsComponent)
      },
      {
        path: 'claims',
        title: 'Insurance claims · SLFMS',
        loadComponent: () =>
          import('./features/claims/claims-list.component').then((m) => m.ClaimsListComponent)
      },
      {
        path: 'claims/:id',
        title: 'Claim details · SLFMS',
        loadComponent: () =>
          import('./features/claims/claim-detail.component').then((m) => m.ClaimDetailComponent)
      },
      {
        path: 'profile',
        title: 'Profile & security · SLFMS',
        loadComponent: () =>
          import('./features/profile/profile.component').then((m) => m.ProfileComponent)
      },
      {
        path: 'admin/users',
        title: 'User administration · SLFMS',
        canActivate: [roleGuard(['Admin', 'SuperAdmin'])],
        loadComponent: () =>
          import('./features/admin/admin-users.component').then((m) => m.AdminUsersComponent)
      },
      {
        path: 'admin/audit-logs',
        title: 'Audit trail · SLFMS',
        canActivate: [roleGuard(['Admin', 'SuperAdmin'])],
        loadComponent: () =>
          import('./features/admin/audit-logs.component').then((m) => m.AuditLogsComponent)
      },
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' }
    ]
  },
  { path: '**', redirectTo: 'dashboard' }
];
