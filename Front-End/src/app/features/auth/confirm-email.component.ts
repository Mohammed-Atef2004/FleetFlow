import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AuthLayoutComponent } from './auth-layout.component';

@Component({
  selector: 'app-confirm-email',
  standalone: true,
  imports: [RouterLink, AuthLayoutComponent],
  template: `
    <app-auth-layout>
      <div class="auth-head">
        <h2>{{ isEmailChange() ? 'Confirm Email Change' : 'Confirm Email Address' }}</h2>
        <p>Verifying your confirmation link with FleetFlow...</p>
      </div>

      @if (loading()) {
        <div class="alert alert-info">Verifying your token, please wait...</div>
      } @else if (errorMsg()) {
        <div class="alert alert-danger">{{ errorMsg() }}</div>
      } @else if (successMsg()) {
        <div class="alert alert-success">{{ successMsg() }}</div>
      }

      <div class="auth-foot">
        <a routerLink="/auth/login" class="btn btn-primary">Go to Sign In</a>
      </div>
    </app-auth-layout>
  `,
  styles: [`
    .auth-head {
      margin-bottom: 20px;
      h2 { margin: 0 0 6px; font-size: 21px; font-weight: 700; }
      p { margin: 0; color: var(--text-secondary); font-size: 13.5px; }
    }
    .auth-foot { margin-top: 20px; }
  `]
})
export class ConfirmEmailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly auth = inject(AuthService);

  readonly loading = signal(true);
  readonly errorMsg = signal('');
  readonly successMsg = signal('');
  readonly isEmailChange = signal(false);

  ngOnInit(): void {
    const userId = this.route.snapshot.queryParamMap.get('userId') ?? '';
    const token = this.route.snapshot.queryParamMap.get('token') ?? '';
    const newEmail = this.route.snapshot.queryParamMap.get('newEmail');

    this.isEmailChange.set(Boolean(newEmail));

    if (!userId || !token) {
      this.loading.set(false);
      this.errorMsg.set('Missing confirmation parameters in URL.');
      return;
    }

    const req$ = newEmail
      ? this.auth.confirmEmailChange(userId, newEmail, token)
      : this.auth.confirmEmail(userId, token);

    req$.subscribe({
      next: (msg) => {
        this.loading.set(false);
        this.successMsg.set(msg || 'Confirmed successfully!');
      },
      error: (err) => {
        this.loading.set(false);
        this.errorMsg.set(parseApiError(err, 'Invalid or expired confirmation link.'));
      }
    });
  }
}
