import { CommonModule, CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ClaimDto } from '../../core/models/api.models';
import { ClaimRiskAssessmentDto } from '../../core/models/ai.models';
import { ClaimsService } from '../../core/services/api/claims.service';
import { AiService } from '../../core/services/api/ai.service';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AppIconComponent } from '../../shared/components/app-icon.component';
import { StatusBadgeComponent } from '../../shared/components/status-badge.component';
import { ModalDirective } from '../../shared/directives/modal.directive';

@Component({
  selector: 'app-claim-detail',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterLink,
    DatePipe,
    CurrencyPipe,
    AppIconComponent,
    StatusBadgeComponent,
    ModalDirective
  ],
  template: `
    <div class="page-header">
      <div>
        <a routerLink="/claims" class="back-link">
          <app-icon name="arrow-left" [size]="15" /> Back to Claims
        </a>
        @if (claim(); as c) {
          <div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap">
            <h1 class="mono">{{ c.claimNumber }}</h1>
            <app-status-badge [status]="c.status" />
          </div>
          <p class="mono">Claim ID: {{ c.id }}</p>
        } @else {
          <h1>{{ auth.userRole() === 'Customer' ? 'Claim Details' : 'Claim Review' }}</h1>
        }
      </div>

      @if (claim(); as c) {
        @if (auth.userRole() !== 'Customer') {
        <div class="header-actions">
          @if (c.status === 'Submitted') {
            <button type="button" class="btn btn-primary" (click)="startReview()">Start Review</button>
          }
          @if (c.status === 'UnderReview' || c.status === 'Submitted') {
            <button type="button" class="btn btn-success" (click)="openApprove(c)">Approve</button>
            <button type="button" class="btn btn-danger" (click)="showReject.set(true)">Reject</button>
          }
          @if (c.status === 'Approved') {
            <button type="button" class="btn btn-primary" (click)="processPayment()">Process Payout</button>
          }
        </div>
        }
      }
    </div>

    @if (errorMsg()) {
      <div class="alert alert-danger">{{ errorMsg() }}</div>
    }

    @if (claim(); as c) {
      <div class="stats-grid">
        <div class="stat-card">
          <div class="stat-top"><span>Claimed Amount</span></div>
          <div class="stat-value">{{ c.claimAmount | currency: c.claimCurrency }}</div>
          <div class="stat-sub">Submitted {{ c.submittedAt | date: 'mediumDate' }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-top"><span>Approved Amount</span></div>
          <div class="stat-value">
            {{ c.approvedAmount != null ? (c.approvedAmount | currency: c.approvedCurrency || c.claimCurrency) : '—' }}
          </div>
          <div class="stat-sub">Reviewed: {{ c.reviewedAt ? (c.reviewedAt | date: 'short') : 'Pending' }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-top"><span>Payout Status</span></div>
          <div class="stat-value"><app-status-badge [status]="c.status" /></div>
          <div class="stat-sub">Processed: {{ c.processedAt ? (c.processedAt | date: 'short') : '—' }}</div>
        </div>
      </div>

      @if (auth.userRole() !== 'Customer') {
      <div class="card" style="margin-bottom:20px">
        <div class="card-header">
          <h2>AI Risk Assessment</h2>
          <button type="button" class="btn btn-sm btn-secondary" (click)="loadRisk()" [disabled]="riskLoading()">
            <app-icon name="refresh" [size]="14" />
            {{ riskLoading() ? 'Assessing...' : 'Assess Risk' }}
          </button>
        </div>
        <div class="card-body">
          @if (risk(); as r) {
            <div class="stats-grid" style="margin-bottom:16px">
              <div class="stat-card">
                <div class="stat-top"><span>Risk Score</span></div>
                <div class="stat-value">{{ r.riskScore }}<span style="font-size:15px;color:var(--text-muted)">/100</span></div>
                <div class="stat-sub">
                  <span [ngClass]="'badge badge-' + riskVariant(r.riskLevel)">{{ r.riskLevel }}</span>
                </div>
              </div>
              <div class="stat-card">
                <div class="stat-top"><span>Claims (12 months)</span></div>
                <div class="stat-value">{{ r.customerClaimCountLastYear }}</div>
                <div class="stat-sub">Customer average: {{ r.customerAverageAmount | currency: r.currency }}</div>
              </div>
              <div class="stat-card">
                <div class="stat-top"><span>Same Shipment</span></div>
                <div class="stat-value">{{ r.claimsForSameShipment }}</div>
                <div class="stat-sub">Document: {{ r.hasSupportingDocument ? 'Attached' : 'Missing' }}</div>
              </div>
            </div>
            <p style="margin:0 0 8px"><strong>Recommendation:</strong> {{ r.recommendation }}</p>
            @if (r.summary) {
              <p style="margin:0 0 10px;color:var(--text-muted)">{{ r.summary }}</p>
            }
            <ul style="margin:0;padding-left:18px">
              @for (reason of r.reasons; track reason) {
                <li style="font-size:13px;color:var(--text-secondary)">{{ reason }}</li>
              }
            </ul>
          } @else {
            <p style="margin:0;color:var(--text-muted)">
              Score this claim for fraud/risk signals and an explainable recommendation.
            </p>
          }
        </div>
      </div>
      }

      <div class="card" style="margin-bottom:20px">
        <div class="card-header"><h2>Claim Details</h2></div>
        <div class="card-body detail-grid">
          <div class="kv-item">
            <span class="kv-label">Shipment</span>
            <span class="kv-value">
              <a [routerLink]="['/shipments', c.shipmentId]" class="mono">{{ c.shipmentId }}</a>
            </span>
          </div>
          @if (auth.userRole() !== 'Customer') {
            <div class="kv-item">
              <span class="kv-label">Customer ID</span>
              <span class="kv-value mono">{{ c.customerId }}</span>
            </div>
          }
          <div class="kv-item" style="grid-column:1/-1">
            <span class="kv-label">Description</span>
            <span class="kv-value">{{ c.description }}</span>
          </div>
          @if (c.rejectionReason) {
            <div class="kv-item" style="grid-column:1/-1">
              <span class="kv-label">Rejection Reason</span>
              <span class="kv-value" style="color:var(--danger)">{{ c.rejectionReason }}</span>
            </div>
          }
          @if (c.document) {
            <div class="kv-item" style="grid-column:1/-1">
              <span class="kv-label">Supporting Document</span>
              <span class="kv-value">
                <a [href]="c.document.fileUrl" target="_blank" rel="noopener">{{ c.document.fileName }}</a>
                ({{ c.document.contentType }}, {{ c.document.fileSizeBytes }} bytes)
              </span>
            </div>
          }
        </div>
      </div>

      @if (c.items.length > 0) {
        <div class="card">
          <div class="card-header"><h2>Claim Items ({{ c.items.length }})</h2></div>
          <div class="table-wrap">
            <table class="data-table">
              <thead>
                <tr>
                  <th>Description</th>
                  <th>Unit Value</th>
                  <th>Qty</th>
                  <th>Total Value</th>
                </tr>
              </thead>
              <tbody>
                @for (item of c.items; track item.id) {
                  <tr>
                    <td>{{ item.description }}</td>
                    <td class="tabular">{{ item.unitValue | currency: item.currency }}</td>
                    <td class="tabular">{{ item.quantity }}</td>
                    <td class="tabular"><strong>{{ item.totalValue | currency: item.currency }}</strong></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </div>
      }
    }

    @if (showApprove()) {
      <div class="modal-backdrop" (click)="showApprove.set(false)">
        <div
          class="modal-panel"
          appModal
          appModalTitle="Approve Claim"
          (closed)="showApprove.set(false)"
          (click)="$event.stopPropagation()"
        >
          <div class="modal-header">
            <h3>Approve Claim</h3>
            <button type="button" class="btn btn-ghost btn-sm" (click)="showApprove.set(false)">
              <app-icon name="x" [size]="16" />
            </button>
          </div>
          <form (ngSubmit)="approve()">
            <div class="modal-body form-grid">
              <div class="form-field">
                <label>Approved Amount</label>
                <input name="appAmt" type="number" step="0.01" required [(ngModel)]="approveForm.approvedAmount" />
              </div>
              <div class="form-field">
                <label>Currency</label>
                <input name="appCurr" required [(ngModel)]="approveForm.currency" />
              </div>
            </div>
            <div class="modal-footer">
              <button type="button" class="btn btn-secondary" (click)="showApprove.set(false)">Cancel</button>
              <button type="submit" class="btn btn-success">Approve Claim</button>
            </div>
          </form>
        </div>
      </div>
    }

    @if (showReject()) {
      <div class="modal-backdrop" (click)="showReject.set(false)">
        <div
          class="modal-panel"
          appModal
          appModalTitle="Reject Claim"
          (closed)="showReject.set(false)"
          (click)="$event.stopPropagation()"
        >
          <div class="modal-header">
            <h3>Reject Claim</h3>
            <button type="button" class="btn btn-ghost btn-sm" (click)="showReject.set(false)">
              <app-icon name="x" [size]="16" />
            </button>
          </div>
          <form (ngSubmit)="reject()">
            <div class="modal-body">
              <div class="form-field">
                <label>Rejection Reason</label>
                <textarea name="rejReason" required [(ngModel)]="rejectReason"></textarea>
              </div>
            </div>
            <div class="modal-footer">
              <button type="button" class="btn btn-secondary" (click)="showReject.set(false)">Cancel</button>
              <button type="submit" class="btn btn-danger">Reject Claim</button>
            </div>
          </form>
        </div>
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
export class ClaimDetailComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(ClaimsService);
  private readonly aiApi = inject(AiService);
  private readonly toast = inject(ToastService);

  readonly claim = signal<ClaimDto | null>(null);
  readonly errorMsg = signal('');
  readonly showApprove = signal(false);
  readonly showReject = signal(false);
  readonly risk = signal<ClaimRiskAssessmentDto | null>(null);
  readonly riskLoading = signal(false);

  claimId = '';
  approveForm = { approvedAmount: 0, currency: 'USD' };
  rejectReason = '';

  ngOnInit(): void {
    this.route.paramMap.subscribe((p) => {
      this.claimId = p.get('id') ?? '';
      if (this.claimId) this.load();
    });
  }

  load(): void {
    this.errorMsg.set('');
    this.api.getById(this.claimId).subscribe({
      next: (c) => this.claim.set(c),
      error: (err) => this.errorMsg.set(parseApiError(err))
    });
  }

  loadRisk(): void {
    this.riskLoading.set(true);
    this.aiApi.getClaimRisk(this.claimId).subscribe({
      next: (assessment) => {
        this.risk.set(assessment);
        this.riskLoading.set(false);
      },
      error: (err) => {
        this.riskLoading.set(false);
        this.toast.error('Risk assessment failed', parseApiError(err));
      }
    });
  }

  riskVariant(level: string): string {
    switch (level) {
      case 'Critical':
        return 'danger';
      case 'High':
        return 'warning';
      case 'Medium':
        return 'info';
      default:
        return 'success';
    }
  }

  startReview(): void {
    this.api.startReview(this.claimId).subscribe({
      next: () => {
        this.toast.info('Claim review started');
        this.load();
      },
      error: (err) => this.toast.error('Failed', parseApiError(err))
    });
  }

  openApprove(c: ClaimDto): void {
    this.approveForm = { approvedAmount: c.claimAmount, currency: c.claimCurrency };
    this.showApprove.set(true);
  }

  approve(): void {
    this.api
      .approve(this.claimId, Number(this.approveForm.approvedAmount), this.approveForm.currency)
      .subscribe({
        next: () => {
          this.showApprove.set(false);
          this.toast.success('Claim approved');
          this.load();
        },
        error: (err) => this.toast.error('Approval failed', parseApiError(err))
      });
  }

  reject(): void {
    this.api.reject(this.claimId, this.rejectReason).subscribe({
      next: () => {
        this.showReject.set(false);
        this.toast.warning('Claim rejected');
        this.load();
      },
      error: (err) => this.toast.error('Rejection failed', parseApiError(err))
    });
  }

  processPayment(): void {
    this.api.processPayment(this.claimId).subscribe({
      next: () => {
        this.toast.success('Claim payout processed');
        this.load();
      },
      error: (err) => this.toast.error('Payout failed', parseApiError(err))
    });
  }
}
