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
          <div class="hero-brand">
            <div class="brand-logo">FF</div>
            <div class="brand-text">
              <strong>FleetFlow</strong>
              <span>Logistics operations</span>
            </div>
          </div>
          <div class="hero-copy">
            <span class="hero-kicker">LOGISTICS MANAGEMENT</span>
            <h1>Keep every delivery moving.</h1>
            <p>
              Coordinate your fleet, teams, inventory, and shipments from one clear operational workspace.
            </p>
            <div class="hero-capabilities" aria-label="Operations supported">
              <div>Fleet and driver management</div>
              <div>Dispatch and shipment tracking</div>
              <div>Warehouse, billing, and claims</div>
            </div>
          </div>
          <div class="hero-footer">A connected view of the delivery lifecycle.</div>
        </div>
      </div>
      <div class="auth-panel">
        <div class="auth-panel-inner">
          <div class="auth-brand">
            <div class="brand-logo">FF</div>
            <div class="brand-text">
              <strong>FleetFlow</strong>
              <span>Logistics workspace</span>
            </div>
          </div>
          <div class="auth-card">
            <ng-content />
          </div>
          <p class="auth-caption">Secure access to your operations workspace</p>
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
      background: linear-gradient(145deg, #101f32 0%, #142b45 100%);
      color: #f8fafc;
      padding: clamp(40px, 6vw, 88px);
      display: flex;
      align-items: center;
      justify-content: center;
      border-right: 1px solid rgba(255, 255, 255, 0.08);
    }

    .hero-inner {
      width: 100%;
      max-width: 480px;
      min-height: min(620px, 76vh);
      display: flex;
      flex-direction: column;
      justify-content: space-between;
    }

    .hero-brand, .auth-brand {
      display: flex;
      align-items: center;
      gap: 12px;
    }

    .hero-brand .brand-logo {
      background: #23466b;
      border: 1px solid rgba(255, 255, 255, 0.13);
    }

    .hero-brand .brand-text span { color: #9cafc2; }

    .hero-copy { margin: 64px 0; }

    .hero-kicker {
      display: inline-block;
      margin-bottom: 18px;
      color: #a9bfd5;
      font-size: 11px;
      font-weight: 700;
      letter-spacing: 0.14em;
    }

    .auth-hero h1 {
      max-width: 430px;
      margin: 0 0 16px;
      font-size: clamp(34px, 4vw, 48px);
      line-height: 1.12;
      font-weight: 700;
      letter-spacing: -0.02em;
    }

    .auth-hero p {
      max-width: 430px;
      margin: 0;
      color: #c0ccda;
      font-size: 16px;
      line-height: 1.7;
    }

    .hero-capabilities {
      display: grid;
      gap: 0;
      margin-top: 38px;
      border-top: 1px solid rgba(255, 255, 255, 0.14);
    }

    .hero-capabilities > div {
      padding: 13px 0;
      border-bottom: 1px solid rgba(255, 255, 255, 0.14);
      color: #e1e9f1;
      font-size: 13px;
    }

    .hero-footer {
      color: #9cafc2;
      font-size: 12px;
      letter-spacing: 0.02em;
    }

    .auth-panel {
      display: flex;
      justify-content: center;
      padding: 48px clamp(24px, 5vw, 72px);
      background: var(--bg-canvas);
    }

    .auth-panel-inner {
      width: 100%;
      max-width: 440px;
    }

    .brand-logo {
      width: 38px;
      height: 38px;
      border-radius: 8px;
      background: #1d4f7a;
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
        font-size: 12px;
        color: var(--text-muted);
      }
    }

    .auth-card {
      width: 100%;
      margin-top: 26px;
      background: var(--bg-surface);
      border: 1px solid var(--border-color);
      border-radius: 12px;
      padding: 32px;
      box-shadow: var(--shadow-sm, var(--shadow-md));
    }

    .auth-caption {
      margin: 18px 0 0;
      color: var(--text-muted);
      text-align: center;
      font-size: 12px;
    }

    @media (max-width: 900px) {
      .auth-page { grid-template-columns: 1fr; }
      .auth-hero { display: none; }
      .auth-panel { min-height: 100vh; padding: 40px 24px; }
    }

    @media (max-width: 480px) {
      .auth-panel { padding: 32px 16px 24px; }
      .auth-card { padding: 24px; margin-top: 20px; }
    }
  `]
})
export class AuthLayoutComponent {
  readonly theme = inject(ThemeService);
}
