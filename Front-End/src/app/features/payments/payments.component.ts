import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { PaymentDetailsDto, PaymentListItemDto } from '../../core/models/api.models';
import { PaymentsService } from '../../core/services/api/payments.service';
import { ToastService } from '../../core/services/toast.service';
import { AuthService } from '../../core/services/auth.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AppIconComponent } from '../../shared/components/app-icon.component';
import { PaginationComponent } from '../../shared/components/pagination.component';
import { StatusBadgeComponent } from '../../shared/components/status-badge.component';
import { TableSkeletonComponent } from '../../shared/components/table-skeleton.component';
import { ModalDirective } from '../../shared/directives/modal.directive';

@Component({
  selector: 'app-payments',
  standalone: true,
  imports: [
    FormsModule,
    DatePipe,
    CurrencyPipe,
    AppIconComponent,
    PaginationComponent,
    StatusBadgeComponent,
    TableSkeletonComponent,
    ModalDirective
  ],
  template: `
    <div class="page-header">
      <div>
        <h1>{{ auth.userRole() === 'Customer' ? 'My Payment History' : 'Payments' }}</h1>
        <p>{{ auth.userRole() === 'Customer' ? 'Review payment activity for your invoices.' : 'Process invoice payments, review transaction history, and issue refunds.' }}</p>
      </div>
      <div class="header-actions">
        <button type="button" class="btn btn-secondary" (click)="load()" [disabled]="loading()">
          <app-icon name="refresh" [size]="15" /> Refresh
        </button>
        @if (auth.userRole() !== 'Customer') {
        <button type="button" class="btn btn-primary" (click)="showProcess.set(true)">
          <app-icon name="plus" [size]="15" /> Process Payment
        </button>
        }
      </div>
    </div>

    @if (errorMsg()) {
      <div class="alert alert-danger">{{ errorMsg() }}</div>
    }

    <div class="card">
      <div class="toolbar">
        <div class="filter-pills">
          @for (st of ['', 'Pending', 'Processed', 'Failed', 'Refunded']; track st) {
            <button
              type="button"
              class="filter-pill"
              [class.active]="statusFilter() === st"
              (click)="setStatusFilter(st)"
            >
              {{ st || 'All' }}
            </button>
          }
        </div>
        <div class="search-box">
          <span class="search-icon"><app-icon name="search" [size]="15" /></span>
          <input
            type="text"
            placeholder="Filter by Invoice UUID..."
            [value]="invoiceFilter()"
            (input)="invoiceFilter.set($any($event.target).value)"
            (keyup.enter)="applyInvoiceFilter()"
            class="mono"
          />
        </div>
      </div>

      @if (loading()) {
        <app-table-skeleton [rows]="5" [columns]="7" />
      } @else if (payments().length === 0) {
        <div class="empty-state">
          <div class="empty-icon"><app-icon name="credit-card" [size]="22" /></div>
          <h3>No payments found</h3>
          <p>Process a payment for an issued invoice to see it listed here.</p>
        </div>
      } @else {
        <div class="table-wrap">
          <table class="data-table">
            <thead>
              <tr>
                <th>Payment ID</th>
                <th>Invoice ID</th>
                <th>Amount</th>
                <th>Method</th>
                <th>Status</th>
                <th>Processed At</th>
                <th style="text-align:right">Actions</th>
              </tr>
            </thead>
            <tbody>
              @for (p of payments(); track p.id) {
                <tr>
                  <td class="mono">{{ p.id.slice(0, 8) }}...</td>
                  <td class="mono">{{ p.invoiceId.slice(0, 8) }}...</td>
                  <td class="tabular"><strong>{{ p.amount | currency }}</strong></td>
                  <td>{{ p.paymentMethodType }}</td>
                  <td><app-status-badge [status]="p.status" /></td>
                  <td class="tabular">{{ p.processedAt ? (p.processedAt | date: 'short') : '—' }}</td>
                  <td style="text-align:right">
                    <div style="display:inline-flex;gap:6px">
                      <button type="button" class="btn btn-sm btn-secondary" (click)="viewDetails(p.id)">
                        Details
                      </button>
                        @if (auth.userRole() !== 'Customer' && p.status === 'Processed') {
                        <button type="button" class="btn btn-sm btn-danger" (click)="refund(p.id)">
                          Refund
                        </button>
                      }
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }

      <app-pagination
        [page]="page()"
        [pageSize]="pageSize"
        [totalCount]="totalCount()"
        [totalPages]="totalPages()"
        [disabled]="loading()"
        (pageChange)="goToPage($event)"
      />
    </div>

    @if (auth.userRole() !== 'Customer' && showProcess()) {
      <div class="modal-backdrop" (click)="showProcess.set(false)">
        <div
          class="modal-panel"
          appModal
          appModalTitle="Process Payment"
          (closed)="showProcess.set(false)"
          (click)="$event.stopPropagation()"
        >
          <div class="modal-header">
            <h3>Process Payment</h3>
            <button type="button" class="btn btn-ghost btn-sm" (click)="showProcess.set(false)">
              <app-icon name="x" [size]="16" />
            </button>
          </div>
          <form (ngSubmit)="submitPayment()">
            <div class="modal-body form-grid">
              <div class="form-field full">
                <label>Invoice ID (UUID)</label>
                <input name="invoiceId" required [(ngModel)]="payForm.invoiceId" class="mono" />
              </div>
              <div class="form-field">
                <label>Amount</label>
                <input name="amount" type="number" step="0.01" min="0.01" required [(ngModel)]="payForm.amount" />
              </div>
              <div class="form-field">
                <label>Payment Method</label>
                <select name="method" [(ngModel)]="payForm.paymentMethodType">
                  <option value="CreditCard">CreditCard</option>
                  <option value="BankTransfer">BankTransfer</option>
                  <option value="Cash">Cash</option>
                </select>
              </div>
              @if (payForm.paymentMethodType === 'CreditCard') {
                <div class="form-field">
                  <label>Card Provider</label>
                  <input name="provider" [(ngModel)]="payForm.provider" placeholder="Visa / MasterCard" />
                </div>
                <div class="form-field">
                  <label>Last 4 Digits</label>
                  <input name="last4" maxlength="4" minlength="4" [(ngModel)]="payForm.last4Digits" class="mono" placeholder="4242" />
                </div>
              }
            </div>
            <div class="modal-footer">
              <button type="button" class="btn btn-secondary" (click)="showProcess.set(false)">Cancel</button>
              <button type="submit" class="btn btn-primary" [disabled]="submitting()">
                {{ submitting() ? 'Processing...' : 'Submit Payment' }}
              </button>
            </div>
          </form>
        </div>
      </div>
    }

    @if (selectedDetails(); as d) {
      <div class="modal-backdrop" (click)="selectedDetails.set(null)">
        <div
          class="modal-panel"
          appModal
          appModalTitle="Transaction Details"
          (closed)="selectedDetails.set(null)"
          (click)="$event.stopPropagation()"
        >
          <div class="modal-header">
            <h3>Transaction Details</h3>
            <button type="button" class="btn btn-ghost btn-sm" (click)="selectedDetails.set(null)">
              <app-icon name="x" [size]="16" />
            </button>
          </div>
          <div class="modal-body detail-grid">
            <div class="kv-item"><span class="kv-label">Payment ID</span><span class="kv-value mono">{{ d.id }}</span></div>
            <div class="kv-item"><span class="kv-label">Invoice ID</span><span class="kv-value mono">{{ d.invoiceId }}</span></div>
            <div class="kv-item"><span class="kv-label">Amount</span><span class="kv-value">{{ d.amount | currency }}</span></div>
            <div class="kv-item"><span class="kv-label">Status</span><span class="kv-value"><app-status-badge [status]="d.status" /></span></div>
            <div class="kv-item"><span class="kv-label">Method</span><span class="kv-value">{{ d.paymentMethodType }} {{ d.provider ? '(' + d.provider + ')' : '' }}</span></div>
            <div class="kv-item"><span class="kv-label">Card Last 4</span><span class="kv-value mono">{{ d.last4Digits || '—' }}</span></div>
            <div class="kv-item"><span class="kv-label">Transaction Ref</span><span class="kv-value mono">{{ d.transactionReference || '—' }}</span></div>
            <div class="kv-item"><span class="kv-label">Processed At</span><span class="kv-value">{{ d.processedAt ? (d.processedAt | date: 'medium') : '—' }}</span></div>
            @if (d.failureReason) {
              <div class="kv-item" style="grid-column:1/-1"><span class="kv-label">Failure Reason</span><span class="kv-value">{{ d.failureReason }}</span></div>
            }
          </div>
          <div class="modal-footer">
            <button type="button" class="btn btn-secondary" (click)="selectedDetails.set(null)">Close</button>
          </div>
        </div>
      </div>
    }
  `
})
export class PaymentsComponent implements OnInit {
  private readonly api = inject(PaymentsService);
  private readonly route = inject(ActivatedRoute);
  private readonly toast = inject(ToastService);
  readonly auth = inject(AuthService);

  readonly loading = signal(false);
  readonly submitting = signal(false);
  readonly errorMsg = signal('');
  readonly payments = signal<PaymentListItemDto[]>([]);
  readonly statusFilter = signal('');
  readonly invoiceFilter = signal('');
  readonly page = signal(1);
  readonly totalPages = signal(0);
  readonly totalCount = signal(0);
  readonly pageSize = 20;
  readonly showProcess = signal(false);
  readonly selectedDetails = signal<PaymentDetailsDto | null>(null);

  payForm: {
    invoiceId: string;
    amount: number;
    paymentMethodType: 'CreditCard' | 'BankTransfer' | 'Cash';
    provider: string;
    last4Digits: string;
  } = {
    invoiceId: '',
    amount: 0,
    paymentMethodType: 'CreditCard',
    provider: 'Visa',
    last4Digits: '4242'
  };

  ngOnInit(): void {
    const qp = this.route.snapshot.queryParamMap;
    const inv = qp.get('invoiceId');
    const amt = qp.get('amount');
    if (inv && this.auth.userRole() !== 'Customer') {
      this.payForm.invoiceId = inv;
      this.payForm.amount = Number(amt || 0);
      this.showProcess.set(true);
    }
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.errorMsg.set('');
    this.api
      .getHistoryPage(
        this.invoiceFilter().trim() || undefined,
        this.statusFilter() || undefined,
        this.page(),
        this.pageSize
      )
      .subscribe({
        next: (result) => {
          this.payments.set(result.items);
          this.page.set(result.pageNumber);
          this.totalPages.set(result.totalPages);
          this.totalCount.set(result.totalCount);
          this.loading.set(false);
        },
        error: (err) => {
          this.loading.set(false);
          this.errorMsg.set(parseApiError(err));
        }
      });
  }

  setStatusFilter(status: string): void {
    this.statusFilter.set(status);
    this.page.set(1);
    this.load();
  }

  applyInvoiceFilter(): void {
    this.page.set(1);
    this.load();
  }

  goToPage(page: number): void {
    this.page.set(page);
    this.load();
  }

  submitPayment(): void {
    this.submitting.set(true);
    this.api
      .process({
        invoiceId: this.payForm.invoiceId.trim(),
        amount: Number(this.payForm.amount),
        paymentMethodType: this.payForm.paymentMethodType,
        provider: this.payForm.paymentMethodType === 'CreditCard' ? this.payForm.provider : null,
        last4Digits: this.payForm.paymentMethodType === 'CreditCard' ? this.payForm.last4Digits : null
      })
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.showProcess.set(false);
          this.toast.success('Payment processed');
          this.load();
        },
        error: (err) => {
          this.submitting.set(false);
          this.toast.error('Payment failed', parseApiError(err));
        }
      });
  }

  viewDetails(id: string): void {
    this.api.getById(id).subscribe({
      next: (d) => this.selectedDetails.set(d),
      error: (err) => this.toast.error('Failed to load payment', parseApiError(err))
    });
  }

  refund(id: string): void {
    if (!confirm('Issue full refund for this payment?')) return;
    this.api.refund(id).subscribe({
      next: () => {
        this.toast.info('Payment refunded');
        this.load();
      },
      error: (err) => this.toast.error('Refund failed', parseApiError(err))
    });
  }
}
