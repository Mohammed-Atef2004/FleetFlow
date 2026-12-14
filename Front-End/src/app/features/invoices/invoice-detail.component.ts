import { CurrencyPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { InvoiceDetailsDto, InvoiceStatus, extractId } from '../../core/models/api.models';
import { InvoicesService } from '../../core/services/api/invoices.service';
import { ToastService } from '../../core/services/toast.service';
import { AuthService } from '../../core/services/auth.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AppIconComponent } from '../../shared/components/app-icon.component';
import { StatusBadgeComponent } from '../../shared/components/status-badge.component';
import { PaymentsService } from '../../core/services/api/payments.service';

@Component({
  selector: 'app-invoice-detail',
  standalone: true,
  imports: [FormsModule, RouterLink, CurrencyPipe, AppIconComponent, StatusBadgeComponent],
  template: `
    <div class="page-header">
      <div>
        <a routerLink="/invoices" class="back-link">
          <app-icon name="arrow-left" [size]="15" /> Back to Invoices
        </a>
        <h1>Invoice Details</h1>
        <p class="mono">{{ invoiceId }}</p>
      </div>
      @if (auth.userRole() !== 'Customer') {
      <div class="header-actions">
        <button type="button" class="btn btn-primary" (click)="issue()">Issue Invoice</button>
        <button type="button" class="btn btn-danger" (click)="cancel()">Cancel Invoice</button>
        <a [routerLink]="['/payments']" [queryParams]="{ invoiceId: invoiceId }" class="btn btn-secondary">Payment history</a>
      </div>
      } @else {
        <div class="header-actions">
          @if (invoice() && statusName(invoice()!.status) === 'Issued') {
            @if (stripeCheckoutAvailable()) {
              <button type="button" class="btn btn-primary" (click)="checkout()" [disabled]="submitting()">{{ submitting() ? 'Opening checkout...' : 'Pay securely' }}</button>
            } @else if (invoice() && statusName(invoice()!.status) === 'Issued') {
              <span class="muted">Online checkout is not configured for this demo.</span>
            }
          }
          <a [routerLink]="['/payments']" [queryParams]="{ invoiceId: invoiceId }" class="btn btn-secondary">Payment history</a>
        </div>
      }
    </div>

    @if (errorMsg()) {
      <div class="alert alert-danger">
        <app-icon name="alert" [size]="17" />
        <span>{{ errorMsg() }}</span>
      </div>
    }

    @if (invoice(); as inv) {
      @if (inv.shipmentId) {
        <div class="card" style="margin-bottom:16px"><div class="card-body">Shipment: <a [routerLink]="['/shipments', inv.shipmentId]" class="mono">{{ inv.shipmentId }}</a></div></div>
      }
      <div class="stats-grid">
        <div class="stat-card">
          <div class="stat-top"><span>Invoice ID</span></div>
          <div class="stat-value mono" style="font-size:15px">{{ extractId(inv.id) }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-top"><span>Total Amount</span></div>
          <div class="stat-value">{{ inv.totalPrice | currency }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-top"><span>Line Items</span></div>
          <div class="stat-value">{{ inv.items.length }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-top"><span>Status</span></div>
          <div class="stat-value"><app-status-badge [status]="statusName(inv.status)" /></div>
        </div>
      </div>

      <div class="card">
        <div class="card-header"><h2>Line Items</h2></div>
        @if (inv.items.length === 0) {
          <div class="empty-state">
            <div class="empty-icon"><app-icon name="file-text" [size]="22" /></div>
            <h3>No line items yet</h3>
            <p>Add a line item below before issuing this invoice.</p>
          </div>
        } @else {
          <div class="table-wrap">
            <table class="data-table">
              <thead>
                <tr>
                  <th>Description</th>
                  <th>Unit Price</th>
                  <th>Quantity</th>
                  <th style="text-align:right">Line Total</th>
                </tr>
              </thead>
              <tbody>
                @for (item of inv.items; track $index) {
                  <tr>
                    <td>{{ item.description }}</td>
                    <td class="tabular">{{ item.price | currency }}</td>
                    <td class="tabular">{{ item.quantity }}</td>
                    <td class="tabular" style="text-align:right">
                      <strong>{{ item.lineTotal | currency }}</strong>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    }

    @if (auth.userRole() !== 'Customer') {
    <div class="card">
      <div class="card-header"><h2>Add Line Item</h2></div>
      <form class="card-body form-grid" (ngSubmit)="addItem()">
        <div class="form-field full">
          <label>Description</label>
          <input name="desc" required [(ngModel)]="itemForm.description" placeholder="Freight shipping fee" />
        </div>
        <div class="form-field">
          <label>Unit Price</label>
          <input name="price" type="number" step="0.01" min="0.01" required [(ngModel)]="itemForm.price" />
        </div>
        <div class="form-field">
          <label>Quantity</label>
          <input name="qty" type="number" min="1" required [(ngModel)]="itemForm.quantity" />
        </div>
        <div class="form-field full">
          <button type="submit" class="btn btn-primary" [disabled]="submitting()">Add Item to Invoice</button>
        </div>
      </form>
    </div>
    }
  `,
  styles: [`
    .back-link {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      font-size: 13px;
      margin-bottom: 6px;
    }
  `]
})
export class InvoiceDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(InvoicesService);
  readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly payments = inject(PaymentsService);

  readonly invoice = signal<InvoiceDetailsDto | null>(null);
  readonly errorMsg = signal('');
  readonly submitting = signal(false);
  readonly stripeCheckoutAvailable = signal(false);
  readonly extractId = extractId;

  invoiceId = '';
  itemForm = { description: '', price: 100, quantity: 1 };

  ngOnInit(): void {
    this.payments.getCapabilities().subscribe({
      next: (capabilities) => this.stripeCheckoutAvailable.set(capabilities.stripeCheckoutAvailable),
      error: () => this.stripeCheckoutAvailable.set(false)
    });
    this.route.paramMap.subscribe((p) => {
      this.invoiceId = p.get('id') ?? '';
      if (this.invoiceId) this.load();
    });
  }

  load(): void {
    this.errorMsg.set('');
    this.api.getById(this.invoiceId).subscribe({
      next: (inv) => this.invoice.set(inv),
      error: (err) => this.errorMsg.set(parseApiError(err))
    });
  }

  addItem(): void {
    this.submitting.set(true);
    this.api.addItem(this.invoiceId, this.itemForm).subscribe({
      next: () => {
        this.submitting.set(false);
        this.toast.success('Line item added');
        this.itemForm = { description: '', price: 100, quantity: 1 };
        this.load();
      },
      error: (err) => {
        this.submitting.set(false);
        this.toast.error('Failed to add item', parseApiError(err));
      }
    });
  }

  issue(): void {
    this.api.issue(this.invoiceId).subscribe({
      next: () => {
        this.toast.success('Invoice issued');
        this.load();
      },
      error: (err) => this.toast.error('Issue failed', parseApiError(err))
    });
  }

  cancel(): void {
    if (!confirm('Cancel this invoice?')) return;
    this.api.cancel(this.invoiceId).subscribe({
      next: () => {
        this.toast.info('Invoice cancelled');
        this.load();
      },
      error: (err) => this.toast.error('Cancel failed', parseApiError(err))
    });
  }

  checkout(): void {
    this.submitting.set(true);
    this.payments.startInvoiceCheckout(this.invoiceId).subscribe({
      next: ({ checkoutUrl }) => window.location.assign(checkoutUrl),
      error: (err) => {
        this.submitting.set(false);
        this.toast.error('Checkout unavailable', parseApiError(err));
      }
    });
  }

  statusName(status: InvoiceStatus | string): string {
    if (typeof status === 'string') return status;
    return InvoiceStatus[status] ?? String(status);
  }
}
