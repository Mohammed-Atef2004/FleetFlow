import { Component, inject } from '@angular/core';
import { ThemeService } from '../../core/services/theme.service';
import { AppIconComponent } from '../../shared/components/app-icon.component';

@Component({
  selector: 'app-auth-layout',
  standalone: true,
  imports: [AppIconComponent],
  template: `
    <div class="auth-page">
      <button
        type="button"
        class="auth-theme-toggle"
        (click)="theme.toggle()"
        [attr.aria-label]="theme.isDark() ? 'Switch to light theme' : 'Switch to dark theme'"
        [title]="theme.isDark() ? 'Switch to light theme' : 'Switch to dark theme'"
      >
        <app-icon [name]="theme.isDark() ? 'sun' : 'moon'" [size]="18" />
      </button>

      <div class="auth-hero">
        <div class="hero-inner">
          <div class="hero-badge">SLFMS v1.0 · .NET 10 + Angular</div>
          <h1>Smart Logistics &amp; Fleet Control Tower</h1>
          <p>
            End-to-end fleet lifecycle, dispatch operations, route tracking, warehouse inventory,
            billing, and insurance claims — unified in one command center.
          </p>
          <div class="hero-metrics">
            <div class="metric">
              <strong>10</strong>
              <span>Domain Aggregates</span>
            </div>
            <div class="metric">
              <strong>TOTP</strong>
              <span>2FA Protected</span>
            </div>
            <div class="metric">
              <strong>RBAC</strong>
              <span>Role-Based Access</span>
            </div>
          </div>
        </div>
      </div>
      <div class="auth-panel">
        <div class="auth-brand">
          <div class="brand-logo">SL</div>
          <div class="brand-text">
            <strong>SLFMS</strong>
            <span>Control Tower</span>
          </div>
        </div>
        <div class="auth-card">
          <ng-content />
        </div>
      </div>
    </div>
  `,
  styles: [`
    .auth-page {
      min-height: 100vh;
      display: grid;
      grid-template-columns: 1.05fr 1fr;
      background: var(--bg-canvas);
      position: relative;
    }

    .auth-theme-toggle {
      position: absolute;
      top: 18px;
      right: 18px;
      z-index: 10;
      width: 36px;
      height: 36px;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      border-radius: 9px;
      border: 1px solid var(--border-color);
      background: var(--bg-surface);
      color: var(--text-secondary);
      cursor: pointer;
      box-shadow: var(--shadow-xs);
      transition: background 0.14s ease, border-color 0.14s ease, color 0.14s ease;

      &:hover {
        background: var(--bg-subtle);
        border-color: var(--border-strong);
        color: var(--text-primary);
      }

      &:focus-visible {
        outline: none;
        box-shadow: 0 0 0 3px var(--primary-ring);
      }
    }

    .auth-hero {
      background: radial-gradient(circle at top right, #1e3a8a 0%, #0f172a 60%);
      color: #f8fafc;
      padding: 48px;
      display: flex;
      align-items: center;
      justify-content: center;
    }

    .hero-inner {
      max-width: 460px;
    }

    .hero-badge {
      display: inline-block;
      padding: 5px 12px;
      border-radius: 999px;
      background: rgba(59, 130, 246, 0.2);
      border: 1px solid rgba(96, 165, 250, 0.35);
      color: #93c5fd;
      font-size: 12px;
      font-weight: 600;
      margin-bottom: 18px;
    }

    .auth-hero h1 {
      margin: 0 0 14px;
      font-size: 32px;
      line-height: 1.2;
      font-weight: 700;
      letter-spacing: -0.02em;
    }

    .auth-hero p {
      margin: 0 0 28px;
      color: #cbd5e1;
      font-size: 15px;
      line-height: 1.6;
    }

    .hero-metrics {
      display: grid;
      grid-template-columns: repeat(3, 1fr);
      gap: 12px;
    }

    .metric {
      padding: 14px;
      border-radius: 10px;
      background: rgba(255, 255, 255, 0.06);
      border: 1px solid rgba(255, 255, 255, 0.08);
      strong {
        display: block;
        font-size: 18px;
        color: #ffffff;
      }
      span {
        font-size: 12px;
        color: #94a3b8;
      }
    }

    .auth-panel {
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      gap: 18px;
      padding: 32px 24px;
    }

    .auth-brand {
      display: none;
      align-items: center;
      gap: 10px;
    }

    .brand-logo {
      width: 38px;
      height: 38px;
      border-radius: 10px;
      background: linear-gradient(135deg, #2563eb, #06b6d4);
      color: #ffffff;
      display: grid;
      place-items: center;
      font-weight: 700;
      font-size: 14px;
      letter-spacing: 0.04em;
    }

    .brand-text {
      display: flex;
      flex-direction: column;
      line-height: 1.15;
      strong {
        font-size: 16px;
        letter-spacing: 0.02em;
      }
      span {
        font-size: 11.5px;
        color: var(--text-muted);
      }
    }

    .auth-card {
      width: 100%;
      max-width: 430px;
      background: var(--bg-surface);
      border: 1px solid var(--border-color);
      border-radius: 16px;
      padding: 32px;
      box-shadow: var(--shadow-md);
    }

    @media (max-width: 900px) {
      .auth-page { grid-template-columns: 1fr; }
      .auth-hero { display: none; }
      .auth-panel { padding-top: 56px; }
      .auth-brand { display: flex; }
    }

    @media (max-width: 480px) {
      .auth-panel { padding: 48px 16px 24px; }
      .auth-card { padding: 24px; }
    }
  `]
})
export class AuthLayoutComponent {
  readonly theme = inject(ThemeService);
}
