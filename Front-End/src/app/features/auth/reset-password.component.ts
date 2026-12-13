import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AppIconComponent } from '../../shared/components/app-icon.component';
import { AuthLayoutComponent } from './auth-layout.component';

@Component({
  selector: 'app-reset-password',
  standalone: true,
  imports: [FormsModule, RouterLink, AuthLayoutComponent, AppIconComponent],
  template: `
    <app-auth-layout>
      <div class="auth-head">
        <h2>Set new password</h2>
        <p>Complete your password reset using the token from your email.</p>
      </div>

      @if (errorMsg()) {
        <div class="alert alert-danger">{{ errorMsg() }}</div>
      }

      <form (ngSubmit)="submit()" class="auth-form">
        @if (fromLink()) {
          <div class="alert alert-info">
            Your reset credentials were loaded from the email link. Choose a new password below.
          </div>
        } @else {
          <div class="form-field">
            <label for="userId">User ID (UUID)</label>
            <input id="userId" name="userId" required [(ngModel)]="userId" class="mono" />
          </div>

          <div class="form-field">
            <label for="token">Reset Token (Base64Url)</label>
            <input id="token" name="token" required [(ngModel)]="token" class="mono" />
          </div>
        }

        <div class="form-field">
          <label for="newPassword">New Password</label>
          <div class="password-field">
            <input
              id="newPassword"
              name="newPassword"
              [type]="showPassword() ? 'text' : 'password'"
              autocomplete="new-password"
              required
              autofocus
              [(ngModel)]="newPassword"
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

        <div class="form-field">
          <label for="twoFactorCode">2FA Code (if enabled)</label>
          <input
            id="twoFactorCode"
            name="twoFactorCode"
            inputmode="numeric"
            autocomplete="one-time-code"
            maxlength="6"
            [(ngModel)]="twoFactorCode"
            placeholder="Optional 6-digit code"
          />
        </div>

        <button type="submit" class="btn btn-primary full-btn" [disabled]="loading()">
          {{ loading() ? 'Resetting...' : 'Reset Password' }}
        </button>
      </form>

      <div class="auth-foot">
        <a routerLink="/auth/login">Back to Sign In</a>
      </div>
    </app-auth-layout>
  `,
  styles: [`
    .auth-head {
      margin-bottom: 20px;
      h2 { margin: 0 0 6px; font-size: 21px; font-weight: 700; }
      p { margin: 0; color: var(--text-secondary); font-size: 13.5px; }
    }
    .auth-form { display: flex; flex-direction: column; gap: 14px; }
    .full-btn { width: 100%; height: 40px; }
    .auth-foot { margin-top: 20px; text-align: center; font-size: 13px; color: var(--text-secondary); }
  `]
})
export class ResetPasswordComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  userId = '';
  token = '';
  newPassword = '';
  twoFactorCode = '';

  readonly loading = signal(false);
  readonly errorMsg = signal('');
  readonly showPassword = signal(false);
  readonly fromLink = signal(false);

  ngOnInit(): void {
    this.userId = this.route.snapshot.queryParamMap.get('userId') ?? '';
    this.token = this.route.snapshot.queryParamMap.get('token') ?? '';
    this.fromLink.set(!!this.userId && !!this.token);
  }

  submit(): void {
    this.errorMsg.set('');
    this.loading.set(true);

    this.auth
      .resetPassword({
        userId: this.userId.trim(),
        token: this.token.trim(),
        newPassword: this.newPassword,
        twoFactorCode: this.twoFactorCode.trim() || null
      })
      .subscribe({
        next: () => {
          this.loading.set(false);
          this.toast.success('Password updated', 'You can now sign in with your new password.');
          this.router.navigate(['/auth/login']);
        },
        error: (err) => {
          this.loading.set(false);
          this.errorMsg.set(parseApiError(err, 'Failed to reset password.'));
        }
      });
  }
}
