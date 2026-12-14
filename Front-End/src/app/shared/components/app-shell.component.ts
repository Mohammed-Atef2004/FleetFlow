import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ApiStatusService } from '../../core/services/api-status.service';
import { AuthService } from '../../core/services/auth.service';
import { ThemeService } from '../../core/services/theme.service';
import { AppIconComponent } from './app-icon.component';

interface NavGroup {
  label: string;
  items: { label: string; route: string; icon: string; adminOnly?: boolean }[];
}

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [FormsModule, RouterOutlet, RouterLink, RouterLinkActive, AppIconComponent],
  template: `
    <div class="shell" [class.sidebar-collapsed]="collapsed()">
      <a class="skip-link" href="#main-content">Skip to main content</a>
      <aside class="sidebar" [class.mobile-open]="mobileOpen()">
        <div class="brand">
          <div class="brand-logo">FF</div>
          @if (!collapsed()) {
            <div class="brand-text">
              <strong>FleetFlow</strong>
              <span>{{ auth.userRole() === 'Customer' ? 'Customer Portal' : 'Control Tower' }}</span>
            </div>
          }
          <button type="button" class="collapse-btn" (click)="collapsed.set(!collapsed())" title="Toggle sidebar">
            <app-icon name="menu" [size]="16" />
          </button>
        </div>

        <nav class="nav-groups" aria-label="Primary">
          @for (group of visibleGroups(); track group.label) {
            <div class="nav-group">
              @if (!collapsed()) {
                <div class="nav-group-label">{{ group.label }}</div>
              }
              @for (item of group.items; track item.route) {
                <a
                  [routerLink]="item.route"
                  routerLinkActive="active"
                  ariaCurrentWhenActive="page"
                  class="nav-item"
                  (click)="mobileOpen.set(false)"
                  [title]="item.label"
                >
                  <app-icon [name]="item.icon" [size]="18" />
                  @if (!collapsed()) {
                    <span>{{ item.label }}</span>
                  }
                </a>
              }
            </div>
          }
        </nav>

        <div class="sidebar-footer">
          @if (auth.session(); as user) {
            <div class="user-card">
              <div class="user-avatar">{{ (user.username || user.email).slice(0, 2).toUpperCase() }}</div>
              @if (!collapsed()) {
                <div class="user-meta">
                  <strong>{{ user.username || user.email }}</strong>
                  <span>{{ user.role }}</span>
                </div>
              }
            </div>
          }
          <button type="button" class="logout-btn" (click)="onLogout()" title="Sign out">
            <app-icon name="logout" [size]="17" />
            @if (!collapsed()) {
              <span>Sign out</span>
            }
          </button>
        </div>
      </aside>

      @if (mobileOpen()) {
        <div class="mobile-backdrop" (click)="mobileOpen.set(false)"></div>
      }

      <div class="main-area">
        <header class="topbar">
          <div class="topbar-left">
            <button type="button" class="mobile-menu-btn" (click)="mobileOpen.set(!mobileOpen())">
              <app-icon name="menu" [size]="18" />
            </button>
            <form class="quick-jump" (ngSubmit)="jumpToShipment()">
              <app-icon name="search" [size]="15" />
              <input
                type="text"
                placeholder="Jump to Shipment UUID..."
                [value]="quickId()"
                (input)="quickId.set($any($event.target).value)"
              />
            </form>
          </div>
          <div class="topbar-right">
            <button
              type="button"
              class="theme-toggle"
              (click)="theme.toggle()"
              [attr.aria-label]="theme.isDark() ? 'Switch to light theme' : 'Switch to dark theme'"
              [title]="theme.isDark() ? 'Switch to light theme' : 'Switch to dark theme'"
            >
              <app-icon [name]="theme.isDark() ? 'sun' : 'moon'" [size]="17" />
            </button>
            <span
              class="api-pill"
              [class.api-pill--offline]="apiStatus.status() === 'offline'"
              [class.api-pill--checking]="apiStatus.status() === 'checking'"
              [title]="apiStatusTitle()"
            >
              <span class="dot"></span>
              {{ apiStatusLabel() }}
            </span>
            @if (auth.session(); as user) {
              <a routerLink="/profile" class="role-pill">{{ user.role }}</a>
            }
          </div>
        </header>

        <main class="content" id="main-content" tabindex="-1">
          <router-outlet />
        </main>
      </div>
    </div>
  `,
  styles: [`
    .shell {
      display: flex;
      min-height: 100vh;
    }

    .sidebar {
      width: 256px;
      background: var(--bg-sidebar);
      color: var(--text-inverse);
      display: flex;
      flex-direction: column;
      position: fixed;
      inset: 0 auto 0 0;
      z-index: 900;
      transition: width 0.2s ease, transform 0.2s ease;
    }

    .shell.sidebar-collapsed .sidebar {
      width: 72px;
    }

    .brand {
      height: 62px;
      padding: 0 14px;
      display: flex;
      align-items: center;
      gap: 10px;
      border-bottom: 1px solid rgba(255, 255, 255, 0.08);
    }

    .brand-logo {
      width: 34px;
      height: 34px;
      border-radius: 9px;
      background: linear-gradient(135deg, #2563eb, #06b6d4);
      display: grid;
      place-items: center;
      font-weight: 700;
      font-size: 13px;
      letter-spacing: 0.04em;
      flex-shrink: 0;
    }

    .brand-text {
      display: flex;
      flex-direction: column;
      line-height: 1.15;
      flex: 1;
      strong { font-size: 14.5px; letter-spacing: 0.02em; }
      span { font-size: 11px; color: #94a3b8; }
    }

    .collapse-btn {
      background: transparent;
      border: none;
      color: #94a3b8;
      cursor: pointer;
      padding: 6px;
      border-radius: 6px;
      &:hover { color: #ffffff; background: rgba(255, 255, 255, 0.08); }
    }

    .nav-groups {
      flex: 1;
      overflow-y: auto;
      padding: 12px 10px;
      display: flex;
      flex-direction: column;
      gap: 16px;
    }

    .nav-group-label {
      padding: 0 10px 6px;
      font-size: 10.5px;
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.08em;
      color: #64748b;
    }

    .nav-item {
      display: flex;
      align-items: center;
      gap: 11px;
      padding: 9px 11px;
      border-radius: 8px;
      color: #cbd5e1;
      font-size: 13.5px;
      font-weight: 500;
      text-decoration: none;
      margin-bottom: 2px;
      transition: background 0.14s ease, color 0.14s ease;

      &:hover {
        background: var(--bg-sidebar-hover);
        color: #ffffff;
        text-decoration: none;
      }

      &.active {
        background: var(--bg-sidebar-active);
        color: #60a5fa;
      }
    }

    .sidebar-footer {
      padding: 12px 10px;
      border-top: 1px solid rgba(255, 255, 255, 0.08);
      display: flex;
      flex-direction: column;
      gap: 8px;
    }

    .user-card {
      display: flex;
      align-items: center;
      gap: 10px;
      padding: 6px 8px;
    }

    .user-avatar {
      width: 32px;
      height: 32px;
      border-radius: 8px;
      background: #1e293b;
      color: #93c5fd;
      display: grid;
      place-items: center;
      font-size: 12px;
      font-weight: 700;
      flex-shrink: 0;
    }

    .user-meta {
      overflow: hidden;
      strong {
        display: block;
        font-size: 12.5px;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }
      span {
        display: block;
        font-size: 11px;
        color: #94a3b8;
      }
    }

    .logout-btn {
      display: flex;
      align-items: center;
      gap: 10px;
      width: 100%;
      padding: 8px 11px;
      border: none;
      border-radius: 8px;
      background: rgba(239, 68, 68, 0.1);
      color: #fca5a5;
      font-family: inherit;
      font-size: 13px;
      font-weight: 500;
      cursor: pointer;
      &:hover { background: rgba(239, 68, 68, 0.2); color: #fecaca; }
    }

    .main-area {
      flex: 1;
      margin-left: 256px;
      display: flex;
      flex-direction: column;
      min-width: 0;
      transition: margin-left 0.2s ease;
    }

    .shell.sidebar-collapsed .main-area {
      margin-left: 72px;
    }

    .topbar {
      height: 62px;
      background: var(--bg-surface);
      border-bottom: 1px solid var(--border-color);
      padding: 0 24px;
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 16px;
      position: sticky;
      top: 0;
      z-index: 500;
    }

    .topbar-left {
      display: flex;
      align-items: center;
      gap: 12px;
      flex: 1;
    }

    .mobile-menu-btn {
      display: none;
      background: transparent;
      border: 1px solid var(--border-color);
      border-radius: 6px;
      padding: 6px;
      cursor: pointer;
    }

    .quick-jump {
      display: flex;
      align-items: center;
      gap: 8px;
      background: var(--bg-subtle);
      border: 1px solid var(--border-color);
      border-radius: 8px;
      padding: 0 12px;
      height: 36px;
      width: min(360px, 100%);
      color: var(--text-muted);

      input {
        border: none;
        background: transparent;
        outline: none;
        width: 100%;
        font-size: 13px;
        color: var(--text-primary);
      }
    }

    .topbar-right {
      display: flex;
      align-items: center;
      gap: 10px;
    }

    .theme-toggle {
      width: 34px;
      height: 34px;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      border-radius: 9px;
      border: 1px solid var(--border-color);
      background: var(--bg-subtle);
      color: var(--text-secondary);
      cursor: pointer;
      transition: background 0.14s ease, border-color 0.14s ease, color 0.14s ease;

      &:hover {
        background: var(--bg-surface);
        border-color: var(--border-strong);
        color: var(--text-primary);
      }

      &:focus-visible {
        outline: none;
        box-shadow: 0 0 0 3px var(--primary-ring);
      }
    }

    .api-pill {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 4px 10px;
      border-radius: 999px;
      background: var(--success-soft);
      color: var(--success);
      font-size: 12px;
      font-weight: 600;
      white-space: nowrap;

      .dot {
        width: 7px;
        height: 7px;
        border-radius: 50%;
        background: var(--success);
      }

      &.api-pill--offline {
        background: var(--danger-soft);
        color: var(--danger);

        .dot { background: var(--danger); }
      }

      &.api-pill--checking {
        background: var(--bg-muted);
        color: var(--text-muted);

        .dot {
          background: var(--text-faint);
          animation: api-pulse 1.2s ease-in-out infinite;
        }
      }
    }

    @keyframes api-pulse {
      0%, 100% { opacity: 1; }
      50% { opacity: 0.35; }
    }

    .role-pill {
      padding: 5px 11px;
      border-radius: 999px;
      background: var(--primary-soft);
      color: var(--primary);
      font-size: 12px;
      font-weight: 600;
      text-decoration: none;
    }

    .content {
      padding: 24px;
      max-width: 1440px;
      width: 100%;
      margin: 0 auto;
    }

    .mobile-backdrop {
      display: none;
    }

    @media (max-width: 960px) {
      .sidebar {
        transform: translateX(-100%);
      }
      .sidebar.mobile-open {
        transform: translateX(0);
      }
      .main-area,
      .shell.sidebar-collapsed .main-area {
        margin-left: 0;
      }
      .mobile-menu-btn {
        display: flex;
      }
      .collapse-btn {
        display: none;
      }
      .mobile-backdrop {
        display: block;
        position: fixed;
        inset: 0;
        background: rgba(15, 23, 42, 0.45);
        z-index: 850;
      }
      .content {
        padding: 16px;
      }
    }
  `]
})
export class AppShellComponent {
  readonly auth = inject(AuthService);
  readonly apiStatus = inject(ApiStatusService);
  readonly theme = inject(ThemeService);
  private readonly router = inject(Router);

  readonly collapsed = signal(false);
  readonly mobileOpen = signal(false);
  readonly quickId = signal('');

  readonly apiStatusLabel = computed(() => {
    switch (this.apiStatus.status()) {
      case 'online':
        return 'API Online';
      case 'offline':
        return 'API Offline';
      default:
        return 'Checking API…';
    }
  });

  readonly apiStatusTitle = computed(() =>
    this.apiStatus.status() === 'offline'
      ? 'The FleetFlow API is not reachable. Some actions will fail until it recovers.'
      : 'Health is checked every 60 seconds via /health/live.'
  );

  constructor() {
    this.apiStatus.start();
  }

  private readonly navGroups: NavGroup[] = [
    {
      label: 'Overview',
      items: [
        { label: 'Control Tower', route: '/dashboard', icon: 'dashboard' },
        { label: 'Fleet Insights', route: '/ai', icon: 'shield' }
      ]
    },
    {
      label: 'Fleet & Logistics',
      items: [
        { label: 'Shipments', route: '/shipments', icon: 'package' },
        { label: 'Vehicles', route: '/vehicles', icon: 'truck' },
        { label: 'Drivers', route: '/drivers', icon: 'users' },
        { label: 'Shifts', route: '/shifts', icon: 'clock' }
      ]
    },
    {
      label: 'Supply Chain',
      items: [
        { label: 'Warehouses', route: '/warehouses', icon: 'warehouse' },
        { label: 'Inventory', route: '/inventory', icon: 'boxes' }
      ]
    },
    {
      label: 'Finance & Claims',
      items: [
        { label: 'Invoices', route: '/invoices', icon: 'file-text' },
        { label: 'Payments', route: '/payments', icon: 'credit-card' },
        { label: 'Insurance Claims', route: '/claims', icon: 'shield' }
      ]
    },
    {
      label: 'Account & Admin',
      items: [
        { label: 'Profile & 2FA', route: '/profile', icon: 'user' },
        { label: 'Admin Users', route: '/admin/users', icon: 'settings', adminOnly: true },
        { label: 'Audit Trail', route: '/admin/audit-logs', icon: 'shield', adminOnly: true }
      ]
    }
  ];

  readonly visibleGroups = computed(() => {
    const isAdmin = this.auth.isAdmin();
    const isCustomer = this.auth.userRole() === 'Customer';
    return this.navGroups
      .map((g) => ({
        ...g,
        items: g.items.filter((i) =>
          (!i.adminOnly || isAdmin) &&
          (!isCustomer || i.route === '/shipments' || i.route === '/profile' || i.route === '/claims' || i.route === '/invoices' || i.route === '/payments')
        )
      }))
      .filter((g) => g.items.length > 0);
  });

  jumpToShipment(): void {
    const id = this.quickId().trim();
    if (!id) return;
    this.router.navigate(['/shipments', id]);
    this.quickId.set('');
  }

  onLogout(): void {
    this.auth.logout().subscribe();
  }
}
