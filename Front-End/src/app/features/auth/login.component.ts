import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AppIconComponent } from '../../shared/components/app-icon.component';
import { AuthLayoutComponent } from './auth-layout.component';
import { environment } from '../../../environments/environment';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule, RouterLink, AuthLayoutComponent, AppIconComponent],
  template: `
    <app-auth-layout>
      @if (!twoFactorUserId()) {
        <div class="auth-head">
          <h2>Sign in to SLFMS</h2>
          <p>Enter your credentials to access the fleet &amp; logistics dashboard.</p>
        </div>

        @if (demoCredentials; as demo) {
          <aside class="demo-notice" aria-label="Public demo account">
            <strong>Explore the live demo</strong>
            <p>Shared customer account. Demo data is public and can be changed by visitors. Please don't enter real personal or payment information.</p>
            <div class="demo-login"><span>Email</span><code>{{ demo.email }}</code></div>
            <div class="demo-login"><span>Password</span><code>{{ demo.password }}</code></div>
            <button type="button" class="btn btn-secondary full-btn" (click)="useDemoAccount()">Use demo account</button>
          </aside>
        }

        @if (errorMsg()) {
          <div class="alert alert-danger">{{ errorMsg() }}</div>
        }

        <form (ngSubmit)="submitLogin()" class="auth-form">
          <div class="form-field">
            <label for="email">Email Address</label>
            <input
              id="email"
              name="email"
              type="email"
              required
              autocomplete="email"
              autofocus
              [(ngModel)]="email"
              placeholder="operator@slfms.com"
            />
          </div>

          <div class="form-field">
            <label for="password">Password</label>
            <div class="password-field">
              <input
                id="password"
                name="password"
                [type]="showPassword() ? 'text' : 'password'"
                required
                autocomplete="current-password"
                [(ngModel)]="password"
                placeholder="••••••••"
              />
              <button
                type="button"
                class="password-toggle"
                (click)="showPassword.update((visible) => !visible)"
                [attr.aria-label]="showPassword() ? 'Hide password' : 'Show password'"
                [attr.aria-pressed]="showPassword()"
              >
                <app-icon [name]="showPassword() ? 'eye-off' : 'eye'" [size]="16" />
              </button>
            </div>
          </div>

          <div class="row-between">
            <a routerLink="/auth/forgot-password">Forgot password?</a>
          </div>

          <button type="submit" class="btn btn-primary full-btn" [disabled]="loading()">
            {{ loading() ? 'Signing in...' : 'Sign In' }}
          </button>
        </form>

        <div class="auth-foot">
          Don't have an account? <a routerLink="/auth/register">Create account</a>
        </div>
      } @else {
        <div class="auth-head">
          <h2>Two-Factor Verification</h2>
          <p>Enter the 6-digit TOTP code from your authenticator app.</p>
        </div>

        @if (errorMsg()) {
          <div class="alert alert-danger">{{ errorMsg() }}</div>
        }

        <form (ngSubmit)="submitTwoFactor()" class="auth-form">
          <div class="form-field">
            <label for="totpCode">Authenticator Code</label>
            <input
              id="totpCode"
              name="totpCode"
              type="text"
              inputmode="numeric"
              autocomplete="one-time-code"
              pattern="[0-9]*"
              maxlength="6"
              required
              autofocus
              [(ngModel)]="totpCode"
              placeholder="123456"
              class="mono totp-input"
            />
          </div>

          <button type="submit" class="btn btn-primary full-btn" [disabled]="loading()">
            {{ loading() ? 'Verifying...' : 'Verify & Sign In' }}
          </button>

          <button
            type="button"
            class="btn btn-secondary full-btn"
            (click)="twoFactorUserId.set(null); errorMsg.set(''); showPassword.set(false)"
          >
            Back to Login
          </button>
        </form>
      }
    </app-auth-layout>
  `,
  styles: [`
    .auth-head {
      margin-bottom: 22px;
      h2 { margin: 0 0 6px; font-size: 21px; font-weight: 700; }
      p { margin: 0; color: var(--text-secondary); font-size: 13.5px; }
    }
    .demo-notice {
      display: grid;
      gap: 8px;
      margin: 0 0 18px;
      padding: 14px;
      border: 1px solid color-mix(in srgb, var(--accent, #d4a72c) 38%, transparent);
      border-radius: 10px;
      background: color-mix(in srgb, var(--accent, #d4a72c) 8%, transparent);
      font-size: 12px;
      p { margin: 0; color: var(--text-secondary); line-height: 1.5; }
      .demo-login { display: flex; justify-content: space-between; gap: 10px; }
      code { color: var(--text-primary); overflow-wrap: anywhere; }
      button { margin-top: 4px; }
    }
    .auth-form {
      display: flex;
      flex-direction: column;
      gap: 14px;
    }
    .row-between {
      display: flex;
      justify-content: flex-end;
      font-size: 13px;
    }
    .full-btn {
      width: 100%;
      height: 40px;
    }
    .auth-foot {
      margin-top: 20px;
      text-align: center;
      font-size: 13px;
      color: var(--text-secondary);
    }
    .totp-input {
      font-size: 20px;
      letter-spacing: 0.35em;
      text-align: center;
    }
  `]
})
export class LoginComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  readonly demoCredentials = environment.demoCredentials;

  email = '';
  password = '';
  totpCode = '';

  readonly loading = signal(false);
  readonly errorMsg = signal('');
  readonly showPassword = signal(false);
  readonly twoFactorUserId = signal<string | null>(null);

  useDemoAccount(): void {
    if (!this.demoCredentials) return;
    this.email = this.demoCredentials.email;
    this.password = this.demoCredentials.password;
  }

  submitLogin(): void {
    this.errorMsg.set('');
    this.loading.set(true);

    this.auth.login({ email: this.email.trim(), password: this.password }).subscribe({
      next: (res) => {
        this.loading.set(false);
        if (!res.isSuccess || !res.value) {
          this.errorMsg.set(res.error?.message || 'Login failed.');
          return;
        }
        if (res.value.requiresTwoFactor) {
          this.twoFactorUserId.set(res.value.userId);
          return;
        }
        this.toast.success('Welcome back', 'Signed in successfully.');
        this.router.navigate([this.auth.userRole() === 'Customer' ? '/shipments' : '/dashboard']);
      },
      error: (err) => {
        this.loading.set(false);
        this.errorMsg.set(parseApiError(err, 'Invalid email or password.'));
      }
    });
  }

  submitTwoFactor(): void {
    const userId = this.twoFactorUserId();
    if (!userId) return;

    this.errorMsg.set('');
    this.loading.set(true);

    this.auth.verifyTwoFactorLogin({ userId, totpCode: this.totpCode.trim() }).subscribe({
      next: (res) => {
        this.loading.set(false);
        if (!res.isSuccess) {
          this.errorMsg.set(res.error?.message || 'Invalid verification code.');
          return;
        }
        this.toast.success('Verified', '2FA verification succeeded.');
        this.router.navigate([this.auth.userRole() === 'Customer' ? '/shipments' : '/dashboard']);
      },
      error: (err) => {
        this.loading.set(false);
        this.errorMsg.set(parseApiError(err, 'Verification failed.'));
      }
    });
  }
}
