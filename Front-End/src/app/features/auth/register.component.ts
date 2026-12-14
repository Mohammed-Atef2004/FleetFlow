import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AuthLayoutComponent } from './auth-layout.component';
import { AppIconComponent } from '../../shared/components/app-icon.component';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [FormsModule, RouterLink, AuthLayoutComponent, AppIconComponent],
  template: `
    <app-auth-layout>
      <div class="auth-head">
        <h2>Create an account</h2>
        <p>Register as a new SLFMS customer account.</p>
      </div>

      @if (errorMsg()) {
        <div class="alert alert-danger">{{ errorMsg() }}</div>
      }
      @if (successMsg()) {
        <div class="alert alert-success">
          <div>
            <strong>Account created!</strong>
            <div>{{ successMsg() }}</div>
          </div>
        </div>
      }

      <form (ngSubmit)="submit()" class="auth-form">
        <div class="form-grid">
          <div class="form-field">
            <label for="firstName">First Name</label>
            <input id="firstName" name="firstName" autocomplete="given-name" required [(ngModel)]="firstName" />
          </div>
          <div class="form-field">
            <label for="lastName">Last Name</label>
            <input id="lastName" name="lastName" autocomplete="family-name" required [(ngModel)]="lastName" />
          </div>
        </div>

        <div class="form-field">
          <label for="username">Username</label>
          <input
            id="username"
            name="username"
            autocomplete="username"
            required
            [(ngModel)]="username"
            placeholder="jdoe_logistics"
          />
        </div>

        <div class="form-field">
          <label for="email">Email Address</label>
          <input
            id="email"
            name="email"
            type="email"
            autocomplete="email"
            required
            [(ngModel)]="email"
            placeholder="you@company.com"
          />
        </div>

        <div class="form-field">
          <label for="password">Password</label>
          <div class="password-field">
            <input
              id="password"
              name="password"
              [type]="showPassword() ? 'text' : 'password'"
              autocomplete="new-password"
              required
              [(ngModel)]="password"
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
          <span class="field-hint">Use at least 8 characters. A longer passphrase is recommended.</span>
        </div>

        <button type="submit" class="btn btn-primary full-btn" [disabled]="loading()">
          {{ loading() ? 'Creating account...' : 'Create Account' }}
        </button>
      </form>

      <div class="auth-foot">
        Already have an account? <a routerLink="/auth/login">Sign in</a>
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
    .password-field { position: relative; display: flex; align-items: center; }
    .password-field input { width: 100%; padding-right: 44px; }
    .password-toggle {
      position: absolute;
      right: 4px;
      width: 36px;
      height: 36px;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      border: 0;
      border-radius: 7px;
      background: transparent;
      color: var(--text-secondary);
      cursor: pointer;
    }
    .password-toggle:hover { color: var(--text-primary); background: var(--bg-subtle); }
    .full-btn { width: 100%; height: 40px; }
    .auth-foot { margin-top: 20px; text-align: center; font-size: 13px; color: var(--text-secondary); }
  `]
})
export class RegisterComponent {
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  firstName = '';
  lastName = '';
  username = '';
  email = '';
  password = '';

  readonly loading = signal(false);
  readonly errorMsg = signal('');
  readonly successMsg = signal('');
  readonly showPassword = signal(false);

  submit(): void {
    this.errorMsg.set('');
    this.successMsg.set('');
    this.loading.set(true);

    this.auth
      .register({
        firstName: this.firstName.trim(),
        lastName: this.lastName.trim(),
        username: this.username.trim(),
        email: this.email.trim(),
        password: this.password
      })
      .subscribe({
        next: (res) => {
          this.loading.set(false);
          if (!res.isSuccess) {
            this.errorMsg.set(res.error?.message || 'Registration failed.');
            return;
          }
          this.toast.success('Registration complete', 'Your account is ready — you can sign in now.');
          this.successMsg.set(
            'Your account is ready. Sign in to continue.'
          );
        },
        error: (err) => {
          this.loading.set(false);
          this.errorMsg.set(parseApiError(err, 'Registration failed.'));
        }
      });
  }
}
