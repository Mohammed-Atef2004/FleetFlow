import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {
  ShipmentListDto,
  ShipmentPriority,
  ShipmentStatus
} from '../../core/models/api.models';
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
  selector: 'app-shipments-list',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
    DatePipe,
    AppIconComponent,
    PaginationComponent,
    StatusBadgeComponent,
    TableSkeletonComponent,
    ModalDirective
  ],
  template: `
    <div class="page-header">
      <div>
        <h1>Shipments</h1>
        <p>{{ auth.userRole() === 'Customer' ? 'Create and track your shipments.' : 'Create, dispatch, track packages, and manage delivery lifecycles.' }}</p>
      </div>
      <div class="header-actions">
        <button type="button" class="btn btn-secondary" (click)="load()" [disabled]="loading()">
          <app-icon name="refresh" [size]="15" />
          Refresh
        </button>
        <button type="button" class="btn btn-primary" (click)="openCreateModal()">
          <app-icon name="plus" [size]="15" />
          New Shipment
        </button>
      </div>
    </div>

    @if (errorMsg()) {
      <div class="alert alert-danger">{{ errorMsg() }}</div>
    }

    <div class="card">
      <div class="toolbar">
        <div class="filter-pills">
          @for (opt of statusFilters; track opt.label) {
            <button
              type="button"
              class="filter-pill"
              [class.active]="selectedStatus() === opt.value"
              (click)="selectStatus(opt.value)"
            >
              {{ opt.label }}
            </button>
          }
        </div>
        <div class="search-box">
          <span class="search-icon"><app-icon name="search" [size]="15" /></span>
          <input
            type="text"
            placeholder="Search tracking #, city, carrier..."
            [value]="searchTerm()"
            (input)="searchTerm.set($any($event.target).value)"
          />
        </div>
      </div>

      @if (loading()) {
        <app-table-skeleton [rows]="6" [columns]="7" />
      } @else if (filteredShipments().length === 0) {
        <div class="empty-state">
          <div class="empty-icon"><app-icon name="package" [size]="22" /></div>
          <h3>No shipments found</h3>
          <p>Create a new shipment or adjust your status filter.</p>
        </div>
      } @else {
        <div class="table-wrap">
          <table class="data-table">
            <thead>
              <tr>
                <th>Tracking Number</th>
                <th>Status</th>
                <th>Destination City</th>
                <th>Carrier</th>
                <th>Packages</th>
                <th>Created</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (item of filteredShipments(); track item.id) {
                <tr>
                  <td>
                    <a [routerLink]="['/shipments', item.id]" class="mono">{{ item.trackingNumber }}</a>
                  </td>
                  <td><app-status-badge [status]="item.status" /></td>
                  <td>{{ item.destinationCity }}</td>
                  <td>{{ item.carrierName || '—' }}</td>
                  <td class="tabular">{{ item.totalPackages }}</td>
                  <td class="tabular">{{ item.createdAt | date: 'mediumDate' }}</td>
                  <td style="text-align:right">
                    <a [routerLink]="['/shipments', item.id]" class="btn btn-sm btn-secondary">Details</a>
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
        <div
          class="modal-panel modal-lg"
          appModal
          appModalTitle="Create New Shipment"
          (closed)="showCreate.set(false)"
          (click)="$event.stopPropagation()"
        >
          <div class="modal-header">
            <h3>Create New Shipment</h3>
            <button type="button" class="btn btn-ghost btn-sm" (click)="showCreate.set(false)">
              <app-icon name="x" [size]="16" />
            </button>
          </div>
          <form (ngSubmit)="createShipment()">
            <div class="modal-body">
              <div class="form-grid">
                @if (auth.userRole() !== 'Customer') {
                <div class="form-field">
                  <label>Priority</label>
                  <select name="priority" [(ngModel)]="form.priority">
                    <option [ngValue]="0">Economy</option>
                    <option [ngValue]="1">Standard</option>
                    <option [ngValue]="2">Express</option>
                    <option [ngValue]="3">Overnight</option>
                  </select>
                </div>
                <div class="form-field full">
                  <label>Sender ID</label>
                  <input name="senderId" required [(ngModel)]="form.senderId" class="mono" />
                </div>
                }
                <div class="form-field">
                  <label>Recipient Name</label>
                  <input name="recipientName" [(ngModel)]="form.recipientName" />
                </div>
                <div class="form-field">
                  <label>Recipient Phone</label>
                  <input name="recipientPhone" [(ngModel)]="form.recipientPhone" />
                </div>
                @if (auth.userRole() === 'Customer') {
                  <div class="form-field full"><strong>Pickup address</strong></div>
                  <div class="form-field full">
                    <label>Pickup Street</label>
                    <input name="pickupStreet" required [(ngModel)]="form.pickupStreet" />
                  </div>
                  <div class="form-field full">
                    <label>Apartment / Unit (optional)</label>
                    <input name="pickupApartmentUnit" [(ngModel)]="form.pickupApartmentUnit" />
                  </div>
                  <div class="form-field">
                    <label>Pickup City</label>
                    <input name="pickupCity" required [(ngModel)]="form.pickupCity" />
                  </div>
                  <div class="form-field">
                    <label>Pickup State / Province</label>
                    <input name="pickupState" required [(ngModel)]="form.pickupState" />
                  </div>
                  <div class="form-field">
                    <label>Pickup Zip Code</label>
                    <input name="pickupZipCode" required [(ngModel)]="form.pickupZipCode" />
                  </div>
                  <div class="form-field">
                    <label>Pickup Country</label>
                    <input name="pickupCountry" required [(ngModel)]="form.pickupCountry" />
                  </div>
                }
                <div class="form-field full"><strong>Delivery address</strong></div>
                <div class="form-field full">
                  <label>Street Address</label>
                  <input name="street" required [(ngModel)]="form.street" />
                </div>
                <div class="form-field">
                  <label>City</label>
                  <input name="city" required [(ngModel)]="form.city" />
                </div>
                <div class="form-field">
                  <label>State / Province</label>
                  <input name="state" required [(ngModel)]="form.state" />
                </div>
                <div class="form-field">
                  <label>Zip Code</label>
                  <input name="zipCode" required [(ngModel)]="form.zipCode" />
                </div>
                <div class="form-field">
                  <label>Country</label>
                  <input name="country" required [(ngModel)]="form.country" />
                </div>
                <div class="form-field">
                  <label>Apartment / Unit</label>
                  <input name="apartmentUnit" [(ngModel)]="form.apartmentUnit" />
                </div>
                <div class="form-field full">
                  <label>Special Instructions</label>
                  <textarea name="specialInstructions" [(ngModel)]="form.specialInstructions"></textarea>
                </div>
              </div>
            </div>
            <div class="modal-footer">
              <button type="button" class="btn btn-secondary" (click)="showCreate.set(false)">Cancel</button>
              <button type="submit" class="btn btn-primary" [disabled]="submitting()">
                {{ submitting() ? 'Creating...' : 'Create Shipment' }}
              </button>
            </div>
          </form>
        </div>
      </div>
    }
  `
})
export class ShipmentsListComponent implements OnInit {
  private readonly api = inject(ShipmentsService);
  readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  readonly loading = signal(false);
  readonly submitting = signal(false);
  readonly errorMsg = signal('');
  readonly shipments = signal<ShipmentListDto[]>([]);
  readonly selectedStatus = signal<ShipmentStatus | ''>('');
  readonly searchTerm = signal('');
  readonly showCreate = signal(false);
  readonly page = signal(1);
  readonly totalPages = signal(0);
  readonly totalCount = signal(0);
  readonly pageSize = 20;

  readonly statusFilters: { label: string; value: ShipmentStatus | '' }[] = [
    { label: 'All', value: '' },
    { label: 'Draft', value: ShipmentStatus.Draft },
    { label: 'Created', value: ShipmentStatus.Created },
    { label: 'Ready', value: ShipmentStatus.ReadyForPickup },
    { label: 'In Transit', value: ShipmentStatus.InTransit },
    { label: 'Out for Delivery', value: ShipmentStatus.OutForDelivery },
    { label: 'Delivered', value: ShipmentStatus.Delivered },
    { label: 'Failed', value: ShipmentStatus.Failed },
    { label: 'Cancelled', value: ShipmentStatus.Cancelled }
  ];

  readonly filteredShipments = computed(() => {
    const q = this.searchTerm().trim().toLowerCase();
    if (!q) return this.shipments();
    return this.shipments().filter(
      (s) =>
        s.trackingNumber.toLowerCase().includes(q) ||
        s.destinationCity.toLowerCase().includes(q) ||
        (s.carrierName ?? '').toLowerCase().includes(q)
    );
  });

  form = this.blankForm();

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.errorMsg.set('');
    this.api.getPage(this.selectedStatus(), this.page(), this.pageSize).subscribe({
      next: (result) => {
        this.shipments.set(result.items);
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

  selectStatus(status: ShipmentStatus | ''): void {
    this.selectedStatus.set(status);
    this.page.set(1);
    this.load();
  }

  goToPage(page: number): void {
    this.page.set(page);
    this.load();
  }

  openCreateModal(): void {
    this.form = this.blankForm();
    this.showCreate.set(true);
  }

  createShipment(): void {
    this.submitting.set(true);
    this.api.create(this.form).subscribe({
      next: (id) => {
        this.submitting.set(false);
        this.showCreate.set(false);
        this.toast.success('Shipment created', 'Your shipment is ready to manage.');
        this.router.navigate(['/shipments', id]);
      },
      error: (err) => {
        this.submitting.set(false);
        this.toast.error('Failed to create shipment', parseApiError(err));
      }
    });
  }

  private blankForm() {
    return {
      senderId: this.auth.session()?.userId || 'sender-001',
      street: '',
      city: '',
      state: '',
      zipCode: '',
      country: 'Egypt',
      apartmentUnit: '',
      trackingNumber: '',
      priority: ShipmentPriority.Standard,
      recipientName: '',
      recipientPhone: '',
      specialInstructions: '',
      pickupStreet: '',
      pickupCity: '',
      pickupState: '',
      pickupZipCode: '',
      pickupCountry: 'Egypt',
      pickupApartmentUnit: ''
    };
  }
}
