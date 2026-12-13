import { CommonModule, CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  DimensionUnit,
  RoutePointType,
  ShipmentDetailsDto,
  WeightUnit
} from '../../core/models/api.models';
import { ShipmentsService } from '../../core/services/api/shipments.service';
import { AiService } from '../../core/services/api/ai.service';
import { ShipmentEtaPredictionDto } from '../../core/models/ai.models';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AppIconComponent } from '../../shared/components/app-icon.component';
import { StatusBadgeComponent } from '../../shared/components/status-badge.component';
import { ModalDirective } from '../../shared/directives/modal.directive';

type ModalType =
  | null
  | 'package'
  | 'carrier'
  | 'address'
  | 'routePoint'
  | 'deliver'
  | 'fail'
  | 'cancel';

@Component({
  selector: 'app-shipment-detail',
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
        <a routerLink="/shipments" class="back-link">
          <app-icon name="arrow-left" [size]="15" /> Back to Shipments
        </a>
        @if (shipment(); as s) {
          <div class="title-row">
            <h1 class="mono">{{ s.trackingNumber }}</h1>
            <app-status-badge [status]="s.status" />
          </div>
          <p>{{ s.statusDescription }} · ID: <span class="mono">{{ s.id }}</span></p>
        } @else {
          <h1>Shipment Details</h1>
        }
      </div>

      @if (shipment()) {
        <div class="header-actions">
          @if (auth.userRole() === 'Customer') {
            <button type="button" class="btn btn-secondary" (click)="openModal('address')">Update Address</button>
            <button type="button" class="btn btn-danger" (click)="openModal('cancel')">Cancel Shipment</button>
          } @else {
          <button type="button" class="btn btn-secondary" (click)="openModal('address')">Update Address</button>
          <button type="button" class="btn btn-secondary" (click)="openModal('carrier')">Assign Carrier</button>
          <button type="button" class="btn btn-primary" (click)="dispatch()">Dispatch</button>
          <button type="button" class="btn btn-secondary" (click)="openModal('routePoint')">+ Route Point</button>
          <button type="button" class="btn btn-success" (click)="openModal('deliver')">Mark Delivered</button>
          <button type="button" class="btn btn-warning" (click)="openModal('fail')">Delivery Failed</button>
          <button type="button" class="btn btn-danger" (click)="openModal('cancel')">Cancel</button>
          }
        </div>
      }
    </div>

    @if (errorMsg()) {
      <div class="alert alert-danger">{{ errorMsg() }}</div>
    }

    @if (loading()) {
      <div class="card card-body">Loading shipment details...</div>
    } @else if (shipment(); as s) {
      <div class="stats-grid">
        <div class="stat-card">
          <div class="stat-top"><span>Total Packages</span></div>
          <div class="stat-value">{{ s.totalPackages }}</div>
          <div class="stat-sub">Total weight: {{ s.totalWeightKg }} kg</div>
        </div>
        <div class="stat-card">
          <div class="stat-top"><span>Declared Value</span></div>
          <div class="stat-value">{{ s.totalDeclaredValue | currency }}</div>
          <div class="stat-sub">Carrier: {{ s.carrierName || 'Not assigned' }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-top"><span>Destination</span></div>
          <div class="stat-value" style="font-size: 18px">{{ s.destinationCity }}</div>
          <div class="stat-sub">{{ s.destinationAddress }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-top"><span>Timeline</span></div>
          <div class="stat-value" style="font-size: 16px">{{ s.createdAt | date: 'mediumDate' }}</div>
          <div class="stat-sub">
            @if (s.deliveredAt) {
              Delivered: {{ s.deliveredAt | date: 'short' }}
            } @else if (s.estimatedDeliveryDate) {
              ETA: {{ s.estimatedDeliveryDate | date: 'mediumDate' }}
            } @else {
              No ETA set
            }
          </div>
        </div>
      </div>

      @if (auth.userRole() !== 'Customer') {
      <div class="card" style="margin-bottom: 20px;">
        <div class="card-header">
          <h2>AI Delivery Prediction</h2>
          <button type="button" class="btn btn-sm btn-secondary" (click)="loadEta()" [disabled]="etaLoading()">
            <app-icon name="refresh" [size]="14" />
            {{ etaLoading() ? 'Predicting...' : 'Predict ETA' }}
          </button>
        </div>
        <div class="card-body">
          @if (etaPrediction(); as p) {
            <div class="detail-grid">
              <div class="kv-item">
                <span class="kv-label">Predicted Delivery</span>
                <span class="kv-value">{{ p.predictedDeliveryDate ? (p.predictedDeliveryDate | date: 'mediumDate') : '—' }}</span>
              </div>
              <div class="kv-item">
                <span class="kv-label">Confidence</span>
                <span class="kv-value">{{ p.confidenceScore }}%</span>
              </div>
              <div class="kv-item">
                <span class="kv-label">Delay Risk</span>
                <span class="kv-value"><span [ngClass]="'badge badge-' + riskVariant(p.delayRisk)">{{ p.delayRisk }}</span></span>
              </div>
              <div class="kv-item">
                <span class="kv-label">Carrier ETA</span>
                <span class="kv-value">{{ p.estimatedDeliveryDate ? (p.estimatedDeliveryDate | date: 'mediumDate') : 'Not set' }}</span>
              </div>
              <div class="kv-item" style="grid-column:1/-1">
                <span class="kv-label">Recommendation</span>
                <span class="kv-value">{{ p.recommendation }}</span>
              </div>
              @if (p.summary) {
                <div class="kv-item" style="grid-column:1/-1">
                  <span class="kv-label">AI Summary</span>
                  <span class="kv-value">{{ p.summary }}</span>
                </div>
              }
            </div>
          } @else {
            <p style="margin:0;color:var(--text-muted)">
              Predict the delivery date and delay risk from the carrier ETA, route points and current status.
            </p>
          }
        </div>
      </div>
      }

      <div class="card" style="margin-bottom: 20px;">
        <div class="card-header">
          <h2>Sender &amp; Recipient</h2>
        </div>
        <div class="card-body detail-grid">
          @if (auth.userRole() !== 'Customer') {
            <div class="kv-item">
              <span class="kv-label">Sender ID</span>
              <span class="kv-value mono">{{ s.senderId }}</span>
            </div>
          }
          <div class="kv-item">
            <span class="kv-label">Recipient Name</span>
            <span class="kv-value">{{ s.recipientName || '—' }}</span>
          </div>
          <div class="kv-item">
            <span class="kv-label">Recipient Phone</span>
            <span class="kv-value mono">{{ s.recipientPhone || '—' }}</span>
          </div>
          <div class="kv-item">
            <span class="kv-label">Full Address</span>
            <span class="kv-value">{{ s.destinationAddress }}</span>
          </div>
          @if (s.pickupAddress) {
            <div class="kv-item">
              <span class="kv-label">Pickup Address</span>
              <span class="kv-value">{{ s.pickupAddress }}</span>
            </div>
          }
        </div>
      </div>

      <div class="card">
        <div class="card-header">
          <h2>Packages ({{ s.packages.length }})</h2>
          @if (canEditShipment(s)) {
            <button type="button" class="btn btn-sm btn-primary" (click)="openModal('package')">
              <app-icon name="plus" [size]="14" /> Add Package
            </button>
          }
        </div>
        @if (s.packages.length === 0) {
          <div class="empty-state">
            <p>No packages added yet. Add a package before dispatching.</p>
          </div>
        } @else {
          <div class="table-wrap">
            <table class="data-table">
              <thead>
                <tr>
                  <th>Description</th>
                  <th>Weight (kg)</th>
                  <th>Declared Value</th>
                  <th>Handling</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                @for (p of s.packages; track p.id) {
                  <tr>
                    <td>{{ p.description }}</td>
                    <td class="tabular">{{ p.weightKg }} kg</td>
                    <td class="tabular">{{ p.declaredValue | currency: p.currency }}</td>
                    <td>
                      @if (p.isFragile) {
                        <span class="badge badge-warning" style="margin-right:6px">Fragile</span>
                      }
                      @if (p.requiresRefrigeration) {
                        <span class="badge badge-info">Refrigerated</span>
                      }
                      @if (!p.isFragile && !p.requiresRefrigeration) {
                        <span class="badge badge-neutral">Standard</span>
                      }
                    </td>
                    <td style="text-align:right">
                      @if (canEditShipment(s)) {
                      <button type="button" class="btn btn-sm btn-danger" (click)="removePackage(p.id)">
                        Remove
                      </button>
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>

      <div class="card" style="margin-top: 20px;">
        <div class="card-header">
          <h2>Route Checkpoints ({{ s.routePoints.length }})</h2>
          @if (auth.userRole() !== 'Customer') {
            <button type="button" class="btn btn-sm btn-primary" (click)="openModal('routePoint')">
              <app-icon name="plus" [size]="14" /> Add Route Point
            </button>
          }
        </div>
        @if (s.routePoints.length === 0) {
          <div class="empty-state">
            <p>No route checkpoints recorded yet.</p>
          </div>
        } @else {
          <div class="table-wrap">
            <table class="data-table">
              <thead>
                <tr>
                  <th>Arrived At</th>
                  <th>Location</th>
                  <th>Type</th>
                  <th>Description</th>
                </tr>
              </thead>
              <tbody>
                @for (rp of s.routePoints; track rp.id) {
                  <tr>
                    <td class="tabular">{{ rp.arrivedAt | date: 'short' }}</td>
                    <td>{{ rp.location }}</td>
                    <td><span class="badge badge-info">{{ routePointLabel(rp.type) }}</span></td>
                    <td>{{ rp.description }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    }

    @if (activeModal()) {
      <div class="modal-backdrop" (click)="activeModal.set(null)">
        <div
          class="modal-panel"
          appModal
          [appModalTitle]="modalTitle"
          (closed)="activeModal.set(null)"
          (click)="$event.stopPropagation()"
        >
          @switch (activeModal()) {
            @case ('package') {
              <div class="modal-header">
                <h3>Add Package</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="activeModal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="submitPackage()">
                <div class="modal-body form-grid">
                  <div class="form-field full">
                    <label>Description</label>
                    <input name="desc" required [(ngModel)]="pkgForm.description" />
                  </div>
                  <div class="form-field">
                    <label>Weight Value</label>
                    <input name="wVal" type="number" step="0.01" required [(ngModel)]="pkgForm.weightValue" />
                  </div>
                  <div class="form-field">
                    <label>Weight Unit</label>
                    <select name="wUnit" [(ngModel)]="pkgForm.weightUnit">
                      <option [ngValue]="0">Kg</option>
                      <option [ngValue]="1">Gram</option>
                      <option [ngValue]="2">Pound</option>
                    </select>
                  </div>
                  <div class="form-field">
                    <label>Length / Width / Height</label>
                    <div style="display:grid;grid-template-columns:repeat(3,1fr);gap:6px">
                      <input name="len" type="number" [(ngModel)]="pkgForm.length" placeholder="L" />
                      <input name="wid" type="number" [(ngModel)]="pkgForm.width" placeholder="W" />
                      <input name="hei" type="number" [(ngModel)]="pkgForm.height" placeholder="H" />
                    </div>
                  </div>
                  <div class="form-field">
                    <label>Dimension Unit</label>
                    <select name="dUnit" [(ngModel)]="pkgForm.dimensionUnit">
                      <option [ngValue]="0">Cm</option>
                      <option [ngValue]="1">Inch</option>
                    </select>
                  </div>
                  <div class="form-field">
                    <label>Declared Value</label>
                    <input name="decVal" type="number" step="0.01" [(ngModel)]="pkgForm.declaredValue" />
                  </div>
                  <div class="form-field">
                    <label>Currency</label>
                    <input name="curr" [(ngModel)]="pkgForm.currency" />
                  </div>
                  <div class="form-field full">
                    <label>Category</label>
                    <input name="cat" [(ngModel)]="pkgForm.category" placeholder="Electronics, Pharma..." />
                  </div>
                  <div class="form-field">
                    <label class="checkbox-row">
                      <input type="checkbox" name="frag" [(ngModel)]="pkgForm.isFragile" />
                      Fragile
                    </label>
                  </div>
                  <div class="form-field">
                    <label class="checkbox-row">
                      <input type="checkbox" name="refrig" [(ngModel)]="pkgForm.requiresRefrigeration" />
                      Requires Refrigeration
                    </label>
                  </div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="activeModal.set(null)">Cancel</button>
                  <button type="submit" class="btn btn-primary" [disabled]="submitting()">Add Package</button>
                </div>
              </form>
            }

            @case ('carrier') {
              <div class="modal-header">
                <h3>Assign Carrier</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="activeModal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="submitCarrier()">
                <div class="modal-body form-grid">
                  <div class="form-field full">
                    <label>Carrier Name</label>
                    <input name="carrier" required [(ngModel)]="carrierForm.carrierName" placeholder="FedEx / DHL / Aramex" />
                  </div>
                  <div class="form-field full">
                    <label>Estimated Delivery Date</label>
                    <input name="eta" type="datetime-local" [(ngModel)]="carrierForm.estimatedDeliveryDate" />
                  </div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="activeModal.set(null)">Cancel</button>
                  <button type="submit" class="btn btn-primary" [disabled]="submitting()">Assign</button>
                </div>
              </form>
            }

            @case ('address') {
              <div class="modal-header">
                <h3>Update Delivery Address</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="activeModal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="submitAddress()">
                <div class="modal-body form-grid">
                  <div class="form-field full"><label>Street</label><input name="st" required [(ngModel)]="addrForm.street" /></div>
                  <div class="form-field"><label>City</label><input name="ct" required [(ngModel)]="addrForm.city" /></div>
                  <div class="form-field"><label>State</label><input name="sa" required [(ngModel)]="addrForm.state" /></div>
                  <div class="form-field"><label>Zip Code</label><input name="zp" required [(ngModel)]="addrForm.zipCode" /></div>
                  <div class="form-field"><label>Country</label><input name="cn" required [(ngModel)]="addrForm.country" /></div>
                  <div class="form-field full"><label>Apartment / Unit</label><input name="au" [(ngModel)]="addrForm.apartmentUnit" /></div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="activeModal.set(null)">Cancel</button>
                  <button type="submit" class="btn btn-primary" [disabled]="submitting()">Save Address</button>
                </div>
              </form>
            }

            @case ('routePoint') {
              <div class="modal-header">
                <h3>Add Route Point</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="activeModal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="submitRoutePoint()">
                <div class="modal-body form-grid">
                  <div class="form-field full"><label>Location</label><input name="loc" required [(ngModel)]="rpForm.location" /></div>
                  <div class="form-field">
                    <label>Point Type</label>
                    <select name="rpType" [(ngModel)]="rpForm.type">
                      <option [ngValue]="0">Origin</option>
                      <option [ngValue]="1">Transit</option>
                      <option [ngValue]="2">Customs Clearance</option>
                      <option [ngValue]="3">Sorting Facility</option>
                      <option [ngValue]="4">Out For Delivery</option>
                      <option [ngValue]="5">Destination</option>
                    </select>
                  </div>
                  <div class="form-field">
                    <label>Arrived At</label>
                    <input name="arr" type="datetime-local" required [(ngModel)]="rpForm.arrivedAt" />
                  </div>
                  <div class="form-field full"><label>Description</label><textarea name="rpd" required [(ngModel)]="rpForm.description"></textarea></div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="activeModal.set(null)">Cancel</button>
                  <button type="submit" class="btn btn-primary" [disabled]="submitting()">Record Checkpoint</button>
                </div>
              </form>
            }

            @case ('deliver') {
              <div class="modal-header">
                <h3>Mark Shipment Delivered</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="activeModal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="submitDeliver()">
                <div class="modal-body form-grid">
                  <div class="form-field full"><label>Delivered At</label><input name="delAt" type="datetime-local" required [(ngModel)]="deliverForm.deliveredAt" /></div>
                  <div class="form-field full"><label>Received By</label><input name="recBy" [(ngModel)]="deliverForm.receivedBy" /></div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="activeModal.set(null)">Cancel</button>
                  <button type="submit" class="btn btn-success" [disabled]="submitting()">Confirm Delivery</button>
                </div>
              </form>
            }

            @case ('fail') {
              <div class="modal-header">
                <h3>Mark Delivery Failed</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="activeModal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="submitFail()">
                <div class="modal-body form-grid">
                  <div class="form-field full"><label>Failure Reason</label><textarea name="failR" required [(ngModel)]="failReason"></textarea></div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="activeModal.set(null)">Cancel</button>
                  <button type="submit" class="btn btn-warning" [disabled]="submitting()">Mark Failed</button>
                </div>
              </form>
            }

            @case ('cancel') {
              <div class="modal-header">
                <h3>Cancel Shipment</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="activeModal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="submitCancel()">
                <div class="modal-body form-grid">
                  @if (auth.userRole() !== 'Customer') {
                    <div class="form-field full"><label>Cancelled By</label><input name="canBy" required [(ngModel)]="cancelForm.cancelledBy" /></div>
                  }
                  <div class="form-field full"><label>Reason</label><textarea name="canR" required [(ngModel)]="cancelForm.reason"></textarea></div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="activeModal.set(null)">Back</button>
                  <button type="submit" class="btn btn-danger" [disabled]="submitting()">Cancel Shipment</button>
                </div>
              </form>
            }
          }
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
    .title-row {
      display: flex;
      align-items: center;
      gap: 10px;
      flex-wrap: wrap;
    }
  `]
})
export class ShipmentDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(ShipmentsService);
  private readonly aiApi = inject(AiService);
  readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly loading = signal(true);
  readonly submitting = signal(false);
  readonly errorMsg = signal('');
  readonly shipment = signal<ShipmentDetailsDto | null>(null);
  readonly activeModal = signal<ModalType>(null);

  get modalTitle(): string {
    switch (this.activeModal()) {
      case 'package':
        return 'Add Package';
      case 'carrier':
        return 'Assign Carrier';
      case 'address':
        return 'Update Delivery Address';
      case 'routePoint':
        return 'Add Route Point';
      case 'deliver':
        return 'Mark Shipment Delivered';
      case 'fail':
        return 'Mark Delivery Failed';
      case 'cancel':
        return 'Cancel Shipment';
      default:
        return 'Shipment';
    }
  }
  readonly etaPrediction = signal<ShipmentEtaPredictionDto | null>(null);
  readonly etaLoading = signal(false);

  shipmentId = '';

  pkgForm = {
    description: '',
    weightValue: 2.5,
    weightUnit: WeightUnit.Kg,
    length: 30,
    width: 20,
    height: 15,
    dimensionUnit: DimensionUnit.Cm,
    category: 'General',
    isFragile: false,
    requiresRefrigeration: false,
    declaredValue: 100,
    currency: 'USD'
  };

  carrierForm = { carrierName: '', estimatedDeliveryDate: '' };
  addrForm = { street: '', city: '', state: '', zipCode: '', country: '', apartmentUnit: '' };
  rpForm = {
    location: '',
    description: '',
    arrivedAt: new Date().toISOString().slice(0, 16),
    type: RoutePointType.Transit
  };
  deliverForm = { deliveredAt: new Date().toISOString().slice(0, 16), receivedBy: '' };
  failReason = '';
  cancelForm = { reason: '', cancelledBy: '' };

  ngOnInit(): void {
    this.route.paramMap.subscribe((p) => {
      this.shipmentId = p.get('id') ?? '';
      if (this.shipmentId) this.load();
    });
  }

  load(): void {
    this.loading.set(true);
    this.errorMsg.set('');
    this.api.getById(this.shipmentId).subscribe({
      next: (data) => {
        this.shipment.set(data);
        this.loading.set(false);
      },
      error: (err) => {
        this.loading.set(false);
        this.errorMsg.set(parseApiError(err));
      }
    });
  }

  canEditShipment(shipment: ShipmentDetailsDto): boolean {
    return shipment.status === 'Created' || shipment.status === 'ReadyForPickup';
  }

  openModal(modal: ModalType): void {
    if (modal === 'cancel') {
      this.cancelForm.cancelledBy = this.auth.session()?.username || 'operator';
    }
    this.activeModal.set(modal);
  }

  loadEta(): void {
    this.etaLoading.set(true);
    this.aiApi.getShipmentEta(this.shipmentId).subscribe({
      next: (prediction) => {
        this.etaPrediction.set(prediction);
        this.etaLoading.set(false);
      },
      error: (err) => {
        this.etaLoading.set(false);
        this.toast.error('ETA prediction failed', parseApiError(err));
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

  dispatch(): void {
    this.api.dispatch(this.shipmentId).subscribe({
      next: () => {
        this.toast.success('Dispatched', 'Shipment is now in transit.');
        this.load();
      },
      error: (err) => this.toast.error('Dispatch failed', parseApiError(err))
    });
  }

  submitPackage(): void {
    this.submitting.set(true);
    this.api.addPackage(this.shipmentId, this.pkgForm).subscribe({
      next: () => {
        this.submitting.set(false);
        this.activeModal.set(null);
        this.toast.success('Package added');
        this.load();
      },
      error: (err) => {
        this.submitting.set(false);
        this.toast.error('Failed to add package', parseApiError(err));
      }
    });
  }

  removePackage(packageId: string): void {
    this.api.removePackage(this.shipmentId, packageId).subscribe({
      next: () => {
        this.toast.success('Package removed');
        this.load();
      },
      error: (err) => this.toast.error('Failed to remove package', parseApiError(err))
    });
  }

  submitCarrier(): void {
    this.submitting.set(true);
    const eta = this.carrierForm.estimatedDeliveryDate
      ? new Date(this.carrierForm.estimatedDeliveryDate).toISOString()
      : null;
    this.api.assignCarrier(this.shipmentId, this.carrierForm.carrierName, eta).subscribe({
      next: () => {
        this.submitting.set(false);
        this.activeModal.set(null);
        this.toast.success('Carrier assigned');
        this.load();
      },
      error: (err) => {
        this.submitting.set(false);
        this.toast.error('Failed to assign carrier', parseApiError(err));
      }
    });
  }

  submitAddress(): void {
    this.submitting.set(true);
    this.api.updateAddress(this.shipmentId, this.addrForm).subscribe({
      next: () => {
        this.submitting.set(false);
        this.activeModal.set(null);
        this.toast.success('Delivery address updated');
        this.load();
      },
      error: (err) => {
        this.submitting.set(false);
        this.toast.error('Failed to update address', parseApiError(err));
      }
    });
  }

  submitRoutePoint(): void {
    this.submitting.set(true);
    this.api
      .addRoutePoint(this.shipmentId, {
        ...this.rpForm,
        arrivedAt: new Date(this.rpForm.arrivedAt).toISOString()
      })
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.activeModal.set(null);
          this.toast.success('Route checkpoint recorded');
          this.load();
        },
        error: (err) => {
          this.submitting.set(false);
          this.toast.error('Failed to add route point', parseApiError(err));
        }
      });
  }

  submitDeliver(): void {
    this.submitting.set(true);
    this.api
      .markDelivered(
        this.shipmentId,
        new Date(this.deliverForm.deliveredAt).toISOString(),
        this.deliverForm.receivedBy
      )
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.activeModal.set(null);
          this.toast.success('Marked delivered');
          this.load();
        },
        error: (err) => {
          this.submitting.set(false);
          this.toast.error('Action failed', parseApiError(err));
        }
      });
  }

  submitFail(): void {
    this.submitting.set(true);
    this.api.markDeliveryFailed(this.shipmentId, this.failReason).subscribe({
      next: () => {
        this.submitting.set(false);
        this.activeModal.set(null);
        this.toast.warning('Delivery marked as failed');
        this.load();
      },
      error: (err) => {
        this.submitting.set(false);
        this.toast.error('Action failed', parseApiError(err));
      }
    });
  }

  submitCancel(): void {
    this.submitting.set(true);
    this.api.cancel(this.shipmentId, this.cancelForm.reason, this.cancelForm.cancelledBy).subscribe({
      next: () => {
        this.submitting.set(false);
        this.activeModal.set(null);
        this.toast.info('Shipment cancelled');
        this.load();
      },
      error: (err) => {
        this.submitting.set(false);
        this.toast.error('Cancellation failed', parseApiError(err));
      }
    });
  }

  routePointLabel(type: string): string {
    const labels: Record<string, string> = {
      Origin: 'Origin',
      Transit: 'Transit',
      CustomsClearance: 'Customs Clearance',
      SortingFacility: 'Sorting Facility',
      OutForDelivery: 'Out for Delivery',
      Destination: 'Destination'
    };
    return labels[type] ?? type;
  }
}
