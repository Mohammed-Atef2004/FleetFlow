import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ClaimStatus, ClaimSummaryDto, ShipmentListDto } from '../../core/models/api.models';
import { ClaimsService } from '../../core/services/api/claims.service';
import { ShipmentsService } from '../../core/services/api/shipments.service';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AppIconComponent } from '../../shared/components/app-icon.component';
import { PaginationComponent } from '../../shared/components/pagination.component';
import { StatusBadgeComponent } from '../../shared/components/status-badge.component';
import { TableSkeletonComponent } from '../../shared/components/table-skeleton.component';
import { ModalDirective } from '../../shared/directives/modal.directive';

@Component({
  selector: 'app-claims-list',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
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
        <h1>{{ auth.userRole() === 'Customer' ? 'My Insurance Claims' : 'Insurance Claims' }}</h1>
        <p>{{ auth.userRole() === 'Customer' ? 'Submit a claim for one of your shipments and track its progress.' : 'Review pending submissions, approve or reject claims, and process payouts.' }}</p>
      </div>
      <div class="header-actions">
        <button type="button" class="btn btn-secondary" (click)="load()" [disabled]="loading()">
          <app-icon name="refresh" [size]="15" /> Refresh
        </button>
        <button type="button" class="btn btn-primary" (click)="openSubmit()">
          <app-icon name="plus" [size]="15" /> Submit Claim
        </button>
      </div>
    </div>

    @if (errorMsg()) {
      <div class="alert alert-danger">{{ errorMsg() }}</div>
    }

    <div class="card">
      <div class="toolbar">
        <div class="filter-pills">
          @if (auth.userRole() !== 'Customer') {
          <button
            type="button"
            class="filter-pill"
            [class.active]="mode() === 'pending'"
            (click)="selectPending()"
          >
            Pending Queue
          </button>
          }
          @for (st of statusOptions; track st.value) {
            <button
              type="button"
              class="filter-pill"
              [class.active]="mode() === 'status' && selectedStatus() === st.value"
              (click)="selectStatus(st.value)"
            >
              {{ st.label }}
            </button>
          }
        </div>
      </div>

      @if (loading()) {
        <app-table-skeleton [rows]="5" [columns]="6" />
      } @else if (claims().length === 0) {
        <div class="empty-state">
          <div class="empty-icon"><app-icon name="shield" [size]="22" /></div>
          <h3>No claims found</h3>
          <p>Submit an insurance claim or choose a different status tab.</p>
        </div>
      } @else {
        <div class="table-wrap">
          <table class="data-table">
            <thead>
              <tr>
                <th>Claim Number</th>
                <th>Shipment ID</th>
                <th>Claim Amount</th>
                <th>Status</th>
                <th>Submitted</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (c of claims(); track c.id) {
                <tr>
                  <td>
                    <a [routerLink]="['/claims', c.id]" class="mono"><strong>{{ c.claimNumber }}</strong></a>
                  </td>
                  <td class="mono">{{ c.shipmentId.slice(0, 8) }}...</td>
                  <td class="tabular">{{ c.claimAmount | currency: c.currency }}</td>
                  <td><app-status-badge [status]="c.status" /></td>
                  <td class="tabular">{{ c.submittedAt | date: 'mediumDate' }}</td>
                  <td style="text-align:right">
                    <a [routerLink]="['/claims', c.id]" class="btn btn-sm btn-secondary">{{ auth.userRole() === 'Customer' ? 'View' : 'Review' }}</a>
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

    @if (showSubmit()) {
      <div class="modal-backdrop" (click)="showSubmit.set(false)">
        <div
          class="modal-panel modal-lg"
          appModal
          appModalTitle="Submit Insurance Claim"
          (closed)="showSubmit.set(false)"
          (click)="$event.stopPropagation()"
        >
          <div class="modal-header">
            <h3>Submit Insurance Claim</h3>
            <button type="button" class="btn btn-ghost btn-sm" (click)="showSubmit.set(false)">
              <app-icon name="x" [size]="16" />
            </button>
          </div>
          <form (ngSubmit)="submitClaim()">
            <div class="modal-body form-grid">
              <div class="form-field">
                <label>Shipment</label>
                @if (shipments().length > 0) {
                  <select name="shipSelect" [(ngModel)]="claimForm.shipmentId">
                    <option value="" disabled>Select shipment...</option>
                    @for (s of shipments(); track s.id) {
                      <option [value]="s.id">{{ s.trackingNumber }} — {{ s.destinationCity }}</option>
                    }
                  </select>
                } @else {
                  <input name="shipId" required [(ngModel)]="claimForm.shipmentId" class="mono" placeholder="Shipment UUID" />
                }
              </div>
              @if (auth.userRole() !== 'Customer') {
              <div class="form-field">
                <label>Customer ID (UUID)</label>
                <input name="custId" required [(ngModel)]="claimForm.customerId" class="mono" />
              </div>
              }
              <div class="form-field">
                <label>Claim Amount</label>
                <input name="amount" type="number" step="0.01" min="0.01" required [(ngModel)]="claimForm.amount" />
              </div>
              <div class="form-field">
                <label>Currency</label>
                <input name="currency" required [(ngModel)]="claimForm.currency" />
              </div>
              <div class="form-field full">
                <label>Incident Description</label>
                <textarea name="desc" required [(ngModel)]="claimForm.description"></textarea>
              </div>
              <div class="form-field">
                <label>Document File Name (optional)</label>
                <input name="docName" [(ngModel)]="claimForm.documentFileName" placeholder="damage-photo.jpg" />
              </div>
              <div class="form-field">
                <label>Document URL (optional)</label>
                <input name="docUrl" [(ngModel)]="claimForm.documentFileUrl" placeholder="https://..." />
              </div>
            </div>
            <div class="modal-footer">
              <button type="button" class="btn btn-secondary" (click)="showSubmit.set(false)">Cancel</button>
              <button type="submit" class="btn btn-primary" [disabled]="submitting()">Submit Claim</button>
            </div>
          </form>
        </div>
      </div>
    }
  `
})
export class ClaimsListComponent implements OnInit {
  private readonly api = inject(ClaimsService);
  private readonly shipmentsApi = inject(ShipmentsService);
  readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  readonly loading = signal(false);
  readonly submitting = signal(false);
  readonly errorMsg = signal('');
  readonly claims = signal<ClaimSummaryDto[]>([]);
  readonly shipments = signal<ShipmentListDto[]>([]);
  readonly mode = signal<'pending' | 'status'>(this.auth.userRole() === 'Customer' ? 'status' : 'pending');
  readonly selectedStatus = signal<ClaimStatus>(ClaimStatus.Submitted);
  readonly showSubmit = signal(false);
  readonly page = signal(1);
  readonly totalPages = signal(0);
  readonly totalCount = signal(0);
  readonly pageSize = 20;

  readonly statusOptions = [
    { label: 'Submitted', value: ClaimStatus.Submitted },
    { label: 'Under Review', value: ClaimStatus.UnderReview },
    { label: 'Approved', value: ClaimStatus.Approved },
    { label: 'Rejected', value: ClaimStatus.Rejected },
    { label: 'Paid', value: ClaimStatus.PaymentProcessed },
    { label: 'Closed', value: ClaimStatus.Closed }
  ];

  claimForm = {
    shipmentId: '',
    customerId: '',
    amount: 250,
    currency: 'USD',
    description: '',
    documentFileName: '',
    documentFileUrl: '',
    documentContentType: 'application/pdf',
    documentFileSizeBytes: 0
  };

  ngOnInit(): void {
    this.load();
    this.shipmentsApi.getAll().subscribe({
      next: (s) => this.shipments.set(s),
      error: () => {}
    });
  }

  selectPending(): void {
    this.mode.set('pending');
    this.page.set(1);
    this.load();
  }

  selectStatus(st: ClaimStatus): void {
    this.mode.set('status');
    this.selectedStatus.set(st);
    this.page.set(1);
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.errorMsg.set('');
    const req$ =
      this.mode() === 'pending'
        ? this.api.getPendingPage(this.page(), this.pageSize)
        : this.api.getByStatusPage(this.selectedStatus(), this.page(), this.pageSize);

    req$.subscribe({
      next: (result) => {
        this.claims.set(result.items);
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

  openSubmit(): void {
    this.claimForm = {
      shipmentId: this.shipments()[0]?.id ?? '',
      customerId: this.auth.session()?.userId ?? '',
      amount: 250,
      currency: 'USD',
      description: '',
      documentFileName: '',
      documentFileUrl: '',
      documentContentType: 'application/pdf',
      documentFileSizeBytes: 0
    };
    this.showSubmit.set(true);
  }

  submitClaim(): void {
    const docName = this.claimForm.documentFileName.trim();
    const docUrl = this.claimForm.documentFileUrl.trim();
    if ((docName && !docUrl) || (!docName && docUrl)) {
      this.toast.warning(
        'Incomplete document',
        'Provide both a document file name and URL, or leave both blank.'
      );
      return;
    }

    this.submitting.set(true);
    this.api
      .submit({
        shipmentId: this.claimForm.shipmentId.trim(),
        customerId: this.claimForm.customerId.trim(),
        amount: Number(this.claimForm.amount),
        currency: this.claimForm.currency.trim(),
        description: this.claimForm.description,
        documentFileName: docName || null,
        documentFileUrl: docUrl || null,
        documentContentType: docName ? 'application/octet-stream' : null,
        documentFileSizeBytes: docName ? 1024 : null
      })
      .subscribe({
        next: (res) => {
          this.submitting.set(false);
          this.showSubmit.set(false);
          this.toast.success('Claim submitted');
          this.router.navigate(['/claims', res.id]);
        },
        error: (err) => {
          this.submitting.set(false);
          this.toast.error('Failed to submit claim', parseApiError(err));
        }
      });
  }
}
