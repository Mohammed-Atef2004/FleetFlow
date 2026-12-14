import { CurrencyPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { InvoiceDto, InvoiceStatus, extractId } from '../../core/models/api.models';
import { InvoicesService } from '../../core/services/api/invoices.service';
import { ToastService } from '../../core/services/toast.service';
import { AuthService } from '../../core/services/auth.service';
import { ShipmentsService } from '../../core/services/api/shipments.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AppIconComponent } from '../../shared/components/app-icon.component';
import { PaginationComponent } from '../../shared/components/pagination.component';
import { StatusBadgeComponent } from '../../shared/components/status-badge.component';
import { TableSkeletonComponent } from '../../shared/components/table-skeleton.component';
import { PaymentsService } from '../../core/services/api/payments.service';

@Component({
  selector: 'app-invoices',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
    CurrencyPipe,
    AppIconComponent,
    PaginationComponent,
    StatusBadgeComponent,
    TableSkeletonComponent
  ],
  template: `
    <div class="page-header">
      <div>
        <h1>{{ auth.userRole() === 'Customer' ? 'My Invoices' : 'Invoices' }}</h1>
        <p>{{ auth.userRole() === 'Customer' ? 'View invoices for your shipments.' : 'Create customer invoices, add line items, issue for payment, or cancel drafts.' }}</p>
      </div>
      <div class="header-actions">
        <button type="button" class="btn btn-secondary" (click)="load()" [disabled]="loading()">
          <app-icon name="refresh" [size]="15" /> Refresh
        </button>
        @if (auth.userRole() !== 'Customer') {
        <button type="button" class="btn btn-primary" (click)="openCreate()" [disabled]="creating()">
          <app-icon name="plus" [size]="15" />
          {{ creating() ? 'Creating...' : 'Create Draft Invoice' }}
        </button>
        }
      </div>
    </div>

    @if (errorMsg()) {
      <div class="alert alert-danger">{{ errorMsg() }}</div>
    }

    <div class="card">
      @if (loading()) {
        <app-table-skeleton [rows]="5" [columns]="5" />
      } @else if (invoices().length === 0) {
        <div class="empty-state">
          <div class="empty-icon"><app-icon name="file-text" [size]="22" /></div>
          <h3>No invoices yet</h3>
          <p>Create a draft invoice to add line items and process payments.</p>
        </div>
      } @else {
        <div class="table-wrap">
          <table class="data-table">
            <thead>
              <tr>
                <th>Invoice ID</th>
                <th>Total Amount</th>
                <th>Items</th>
                <th>Shipment</th>
                <th>Status</th>
                <th style="text-align:right">Actions</th>
              </tr>
            </thead>
            <tbody>
              @for (inv of invoices(); track extractId(inv.id)) {
                <tr>
                  <td>
                    <a [routerLink]="['/invoices', extractId(inv.id)]" class="mono">
                      {{ extractId(inv.id) }}
                    </a>
                  </td>
                  <td class="tabular"><strong>{{ inv.totalPrice | currency }}</strong></td>
                  <td class="tabular">{{ inv.itemCount }}</td>
                  <td class="mono">{{ inv.shipmentId ? inv.shipmentId.slice(0, 8) + '…' : '—' }}</td>
                  <td><app-status-badge [status]="statusName(inv.status)" /></td>
                  <td style="text-align:right">
                    <div style="display:inline-flex;gap:6px">
                      <a [routerLink]="['/invoices', extractId(inv.id)]" class="btn btn-sm btn-secondary">
                        {{ auth.userRole() === 'Customer' ? 'View' : 'Manage' }}
                      </a>
                      @if (auth.userRole() !== 'Customer') {
                      <a
                        [routerLink]="['/payments']"
                        [queryParams]="{ invoiceId: extractId(inv.id), amount: inv.totalPrice }"
                        class="btn btn-sm btn-primary"
                      >
                        Pay
                      </a>
                      } @else if (statusName(inv.status) === 'Issued') {
                        @if (stripeCheckoutAvailable()) {
                          <button type="button" class="btn btn-sm btn-primary" (click)="checkout(extractId(inv.id))">Pay securely</button>
                        }
                        <a [routerLink]="['/payments']" [queryParams]="{ invoiceId: extractId(inv.id) }" class="btn btn-sm btn-secondary">History</a>
                      } @else {
                        @if (statusName(inv.status) === 'Issued' && !stripeCheckoutAvailable()) {
                          <span class="muted">Checkout disabled</span>
                        }
                        <a [routerLink]="['/payments']" [queryParams]="{ invoiceId: extractId(inv.id) }" class="btn btn-sm btn-secondary">Payment history</a>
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

    @if (showCreate()) {
      <div class="modal-backdrop" (click)="showCreate.set(false)">
        <div class="modal-panel" (click)="$event.stopPropagation()">
          <div class="modal-header"><h3>Create invoice</h3></div>
          <form (ngSubmit)="createInvoice()">
            <div class="modal-body form-grid">
              <div class="form-field full">
                <label>Shipment</label>
                <select name="shipmentId" required [(ngModel)]="selectedShipmentId">
                  <option value="" disabled>Select a shipment</option>
                  @for (shipment of shipments(); track shipment.id) {
                    <option [value]="shipment.id">{{ shipment.trackingNumber }} — {{ shipment.destinationCity }}</option>
                  }
                </select>
              </div>
            </div>
            <div class="modal-footer">
              <button type="button" class="btn btn-secondary" (click)="showCreate.set(false)">Cancel</button>
              <button type="submit" class="btn btn-primary" [disabled]="creating() || !selectedShipmentId">Create draft</button>
            </div>
          </form>
        </div>
      </div>
    }
  `
})
export class InvoicesComponent implements OnInit {
  private readonly api = inject(InvoicesService);
  private readonly shipmentsApi = inject(ShipmentsService);
  readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  readonly loading = signal(false);
  readonly creating = signal(false);
  readonly errorMsg = signal('');
  readonly invoices = signal<InvoiceDto[]>([]);
  readonly shipments = signal<import('../../core/models/api.models').ShipmentListDto[]>([]);
  readonly showCreate = signal(false);
  selectedShipmentId = '';
  readonly page = signal(1);
  readonly totalPages = signal(0);
  readonly totalCount = signal(0);
  readonly pageSize = 20;
  readonly extractId = extractId;
  private readonly payments = inject(PaymentsService);
  readonly stripeCheckoutAvailable = signal(false);

  ngOnInit(): void {
    this.payments.getCapabilities().subscribe({
      next: (capabilities) => this.stripeCheckoutAvailable.set(capabilities.stripeCheckoutAvailable),
      error: () => this.stripeCheckoutAvailable.set(false)
    });
    this.load();
    if (this.auth.userRole() !== 'Customer') {
      this.shipmentsApi.getAll().subscribe({ next: (items) => this.shipments.set(items), error: () => {} });
    }
  }

  openCreate(): void {
    this.selectedShipmentId = '';
    this.showCreate.set(true);
  }

  load(): void {
    this.loading.set(true);
    this.errorMsg.set('');
    this.api.getPage(this.page(), this.pageSize).subscribe({
      next: (result) => {
        this.invoices.set(result.items);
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

  goToPage(page: number): void {
    this.page.set(page);
    this.load();
  }

  createInvoice(): void {
    if (!this.selectedShipmentId) return;
    this.creating.set(true);
    this.api.create(this.selectedShipmentId).subscribe({
      next: (idRaw) => {
        this.creating.set(false);
        this.showCreate.set(false);
        const id = extractId(idRaw);
        this.toast.success('Draft invoice created');
        if (id) {
          this.router.navigate(['/invoices', id]);
        } else {
          this.load();
        }
      },
      error: (err) => {
        this.creating.set(false);
        this.toast.error('Failed to create invoice', parseApiError(err));
      }
    });
  }

  statusName(status: InvoiceStatus | string): string {
    if (typeof status === 'string') return status;
    return InvoiceStatus[status] ?? String(status);
  }

  checkout(invoiceId: string): void {
    this.payments.startInvoiceCheckout(invoiceId).subscribe({
      next: ({ checkoutUrl }) => window.location.assign(checkoutUrl),
      error: (err) => this.toast.error('Checkout unavailable', parseApiError(err))
    });
  }
}
