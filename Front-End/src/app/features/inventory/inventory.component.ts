import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { InventoryItemDetailsDto, InventoryItemListDto, extractId } from '../../core/models/api.models';
import { InventoryService } from '../../core/services/api/inventory.service';
import { ToastService } from '../../core/services/toast.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AppIconComponent } from '../../shared/components/app-icon.component';
import { PaginationComponent } from '../../shared/components/pagination.component';
import { StatusBadgeComponent } from '../../shared/components/status-badge.component';
import { TableSkeletonComponent } from '../../shared/components/table-skeleton.component';
import { ModalDirective } from '../../shared/directives/modal.directive';

type ModalMode = null | 'create' | 'stock' | 'threshold' | 'info' | 'weight' | 'details';

@Component({
  selector: 'app-inventory',
  standalone: true,
  imports: [
    FormsModule,
    AppIconComponent,
    PaginationComponent,
    StatusBadgeComponent,
    TableSkeletonComponent,
    ModalDirective
  ],
  template: `
    <div class="page-header">
      <div>
        <h1>Inventory</h1>
        <p>Track SKU stock levels, reorder thresholds, weights, and product metadata.</p>
      </div>
      <div class="header-actions">
        <button type="button" class="btn btn-secondary" (click)="load()" [disabled]="loading()">
          <app-icon name="refresh" [size]="15" /> Refresh
        </button>
        <button type="button" class="btn btn-primary" (click)="openCreate()">
          <app-icon name="plus" [size]="15" /> Add Inventory Item
        </button>
      </div>
    </div>

    @if (errorMsg()) {
      <div class="alert alert-danger">{{ errorMsg() }}</div>
    }

    <div class="card">
      <div class="toolbar">
        <div class="filter-pills">
          <button
            type="button"
            class="filter-pill"
            [class.active]="activeOnly()"
            (click)="setActiveOnly(true)"
          >
            Active Only
          </button>
          <button
            type="button"
            class="filter-pill"
            [class.active]="!activeOnly()"
            (click)="setActiveOnly(false)"
          >
            Include Inactive
          </button>
        </div>
        <div class="search-box">
          <span class="search-icon"><app-icon name="search" [size]="15" /></span>
          <input
            type="text"
            placeholder="Search SKU or product name..."
            [value]="searchTerm()"
            (input)="searchTerm.set($any($event.target).value)"
          />
        </div>
      </div>

      @if (loading()) {
        <app-table-skeleton [rows]="6" [columns]="6" />
      } @else if (filtered().length === 0) {
        <div class="empty-state">
          <div class="empty-icon"><app-icon name="boxes" [size]="22" /></div>
          <h3>No inventory items found</h3>
          <p>Create an inventory SKU to track stock levels.</p>
        </div>
      } @else {
        <div class="table-wrap">
          <table class="data-table">
            <thead>
              <tr>
                <th>SKU</th>
                <th>Product Name</th>
                <th>Quantity</th>
                <th>Stock Health</th>
                <th>Status</th>
                <th style="text-align:right">Operations</th>
              </tr>
            </thead>
            <tbody>
              @for (item of filtered(); track item.id) {
                <tr>
                  <td class="mono"><strong>{{ item.sku }}</strong></td>
                  <td>{{ item.productName }}</td>
                  <td class="tabular"><strong>{{ item.quantity }}</strong></td>
                  <td>
                    @if (item.isOutOfStock) {
                      <app-status-badge status="OutOfStock" />
                    } @else if (item.needsReorder) {
                      <app-status-badge status="LowStock" />
                    } @else {
                      <span class="badge badge-success">Healthy</span>
                    }
                  </td>
                  <td><app-status-badge [status]="item.isActive ? 'Active' : 'Inactive'" /></td>
                  <td style="text-align:right">
                    <div class="row-actions">
                      <button type="button" class="btn btn-sm btn-secondary" (click)="openStock(item, 'add')">+ Stock</button>
                      <button type="button" class="btn btn-sm btn-secondary" (click)="openStock(item, 'remove')">- Stock</button>
                      <button type="button" class="btn btn-sm btn-secondary" (click)="openThreshold(item)">Threshold</button>
                      <button type="button" class="btn btn-sm btn-secondary" (click)="openInfo(item)">Info</button>
                      <button type="button" class="btn btn-sm btn-secondary" (click)="openWeight(item)">Weight</button>
                      <button type="button" class="btn btn-sm btn-secondary" (click)="openDetails(item)">Details</button>
                      @if (item.isActive) {
                        <button type="button" class="btn btn-sm btn-danger" (click)="deactivate(item.id)">Deactivate</button>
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

    @if (modal()) {
      <div class="modal-backdrop" (click)="modal.set(null)">
        <div
          class="modal-panel"
          appModal
          [appModalTitle]="modalTitle"
          (closed)="modal.set(null)"
          (click)="$event.stopPropagation()"
        >
          @switch (modal()) {
            @case ('create') {
              <div class="modal-header">
                <h3>Create Inventory Item</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="modal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="createItem()">
                <div class="modal-body form-grid">
                  <div class="form-field">
                    <label>SKU</label>
                    <input name="sku" required [(ngModel)]="createForm.sku" class="mono" placeholder="SKU-1001" />
                  </div>
                  <div class="form-field">
                    <label>Product Name</label>
                    <input name="name" required [(ngModel)]="createForm.name" />
                  </div>
                  <div class="form-field full">
                    <label>Description</label>
                    <textarea name="desc" [(ngModel)]="createForm.description"></textarea>
                  </div>
                  <div class="form-field">
                    <label>Initial Quantity</label>
                    <input name="initQty" type="number" min="0" required [(ngModel)]="createForm.initialQuantity" />
                  </div>
                  <div class="form-field">
                    <label>Reorder Threshold</label>
                    <input name="thresh" type="number" min="0" required [(ngModel)]="createForm.reorderThreshold" />
                  </div>
                  <div class="form-field">
                    <label>Weight Value</label>
                    <input name="wVal" type="number" step="0.01" required [(ngModel)]="createForm.weightValue" />
                  </div>
                  <div class="form-field">
                    <label>Weight Unit</label>
                    <select name="wUnit" [(ngModel)]="createForm.weightUnit">
                      <option value="Kg">Kg</option>
                      <option value="Gram">Gram</option>
                      <option value="Pound">Pound</option>
                    </select>
                  </div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="modal.set(null)">Cancel</button>
                  <button type="submit" class="btn btn-primary">Create Item</button>
                </div>
              </form>
            }

            @case ('stock') {
              <div class="modal-header">
                <h3>{{ stockOp === 'add' ? 'Add Stock Units' : 'Remove Stock Units' }}</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="modal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="submitStock()">
                <div class="modal-body">
                  <p style="margin-top:0">Item: <strong>{{ activeItem()?.productName }}</strong> ({{ activeItem()?.sku }})</p>
                  <div class="form-field">
                    <label>Units</label>
                    <input name="units" type="number" min="1" required [(ngModel)]="stockUnits" />
                  </div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="modal.set(null)">Cancel</button>
                  <button type="submit" class="btn btn-primary">
                    {{ stockOp === 'add' ? 'Add Stock' : 'Remove Stock' }}
                  </button>
                </div>
              </form>
            }

            @case ('threshold') {
              <div class="modal-header">
                <h3>Adjust Reorder Threshold</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="modal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="submitThreshold()">
                <div class="modal-body">
                  <div class="form-field">
                    <label>New Threshold</label>
                    <input name="newThreshold" type="number" min="0" required [(ngModel)]="thresholdVal" />
                  </div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="modal.set(null)">Cancel</button>
                  <button type="submit" class="btn btn-primary">Save Threshold</button>
                </div>
              </form>
            }

            @case ('info') {
              <div class="modal-header">
                <h3>Update Product Info</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="modal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="submitInfo()">
                <div class="modal-body form-grid">
                  <div class="form-field"><label>SKU</label><input name="uSku" required [(ngModel)]="infoForm.sku" class="mono" /></div>
                  <div class="form-field"><label>Name</label><input name="uName" required [(ngModel)]="infoForm.name" /></div>
                  <div class="form-field full"><label>Description</label><textarea name="uDesc" [(ngModel)]="infoForm.description"></textarea></div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="modal.set(null)">Cancel</button>
                  <button type="submit" class="btn btn-primary">Update Info</button>
                </div>
              </form>
            }

            @case ('weight') {
              <div class="modal-header">
                <h3>Update Weight</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="modal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <form (ngSubmit)="submitWeight()">
                <div class="modal-body form-grid">
                  <div class="form-field"><label>Weight Value</label><input name="uwVal" type="number" step="0.01" required [(ngModel)]="weightForm.weightValue" /></div>
                  <div class="form-field">
                    <label>Weight Unit</label>
                    <select name="uwUnit" [(ngModel)]="weightForm.weightUnit">
                      <option value="Kg">Kg</option>
                      <option value="Gram">Gram</option>
                      <option value="Pound">Pound</option>
                    </select>
                  </div>
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn btn-secondary" (click)="modal.set(null)">Cancel</button>
                  <button type="submit" class="btn btn-primary">Save Weight</button>
                </div>
              </form>
            }

            @case ('details') {
              <div class="modal-header">
                <h3>Inventory Item Details</h3>
                <button type="button" class="btn btn-ghost btn-sm" (click)="modal.set(null)">
                  <app-icon name="x" [size]="16" />
                </button>
              </div>
              <div class="modal-body">
                @if (detailError()) {
                  <div class="alert alert-warning">{{ detailError() }}</div>
                } @else if (itemDetails(); as d) {
                  <div class="detail-grid">
                    <div class="kv-item"><span class="kv-label">SKU</span><span class="kv-value mono">{{ d.sku }}</span></div>
                    <div class="kv-item"><span class="kv-label">Product</span><span class="kv-value">{{ d.productName }}</span></div>
                    <div class="kv-item"><span class="kv-label">Weight</span><span class="kv-value">{{ d.weightValue }} {{ d.weightUnit }}</span></div>
                    <div class="kv-item"><span class="kv-label">Reorder Threshold</span><span class="kv-value">{{ d.reorderThreshold }}</span></div>
                    <div class="kv-item"><span class="kv-label">Warehouse ID</span><span class="kv-value mono">{{ extractId(d.warehouseId) || 'Unassigned' }}</span></div>
                    <div class="kv-item"><span class="kv-label">Storage Location ID</span><span class="kv-value mono">{{ extractId(d.storageLocationId) || 'Unassigned' }}</span></div>
                    <div class="kv-item" style="grid-column:1/-1"><span class="kv-label">Description</span><span class="kv-value">{{ d.description || '—' }}</span></div>
                  </div>
                } @else {
                  <p>Loading details...</p>
                }
              </div>
              <div class="modal-footer">
                <button type="button" class="btn btn-secondary" (click)="modal.set(null)">Close</button>
              </div>
            }
          }
        </div>
      </div>
    }
  `,
  styles: [`
    .row-actions {
      display: inline-flex;
      gap: 6px;
      flex-wrap: wrap;
      justify-content: flex-end;
    }
  `]
})
export class InventoryComponent implements OnInit {
  private readonly api = inject(InventoryService);
  private readonly toast = inject(ToastService);

  readonly loading = signal(false);
  readonly errorMsg = signal('');
  readonly items = signal<InventoryItemListDto[]>([]);
  readonly activeOnly = signal(true);
  readonly searchTerm = signal('');
  readonly page = signal(1);
  readonly totalPages = signal(0);
  readonly totalCount = signal(0);
  readonly pageSize = 20;
  readonly modal = signal<ModalMode>(null);
  readonly activeItem = signal<InventoryItemListDto | null>(null);
  readonly itemDetails = signal<InventoryItemDetailsDto | null>(null);
  readonly detailError = signal('');

  readonly extractId = extractId;

  get modalTitle(): string {
    switch (this.modal()) {
      case 'create':
        return 'Create Inventory Item';
      case 'stock':
        return this.stockOp === 'add' ? 'Add Stock Units' : 'Remove Stock Units';
      case 'threshold':
        return 'Adjust Reorder Threshold';
      case 'info':
        return 'Update Product Info';
      case 'weight':
        return 'Update Weight';
      case 'details':
        return 'Inventory Item Details';
      default:
        return 'Inventory';
    }
  }

  readonly filtered = computed(() => {
    const q = this.searchTerm().trim().toLowerCase();
    if (!q) return this.items();
    return this.items().filter(
      (i) => i.sku.toLowerCase().includes(q) || i.productName.toLowerCase().includes(q)
    );
  });

  createForm = {
    sku: '',
    name: '',
    description: '',
    initialQuantity: 50,
    reorderThreshold: 10,
    weightValue: 1,
    weightUnit: 'Kg'
  };
  stockOp: 'add' | 'remove' = 'add';
  stockUnits = 10;
  thresholdVal = 10;
  infoForm = { sku: '', name: '', description: '' };
  weightForm = { weightValue: 1, weightUnit: 'Kg' };

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.errorMsg.set('');
    this.api.getPage(this.activeOnly(), this.page(), this.pageSize).subscribe({
      next: (result) => {
        this.items.set(result.items);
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

  setActiveOnly(activeOnly: boolean): void {
    this.activeOnly.set(activeOnly);
    this.page.set(1);
    this.load();
  }

  goToPage(page: number): void {
    this.page.set(page);
    this.load();
  }

  openCreate(): void {
    this.createForm = {
      sku: '',
      name: '',
      description: '',
      initialQuantity: 50,
      reorderThreshold: 10,
      weightValue: 1,
      weightUnit: 'Kg'
    };
    this.modal.set('create');
  }

  createItem(): void {
    this.api.create(this.createForm).subscribe({
      next: () => {
        this.modal.set(null);
        this.toast.success('Inventory item created');
        this.load();
      },
      error: (err) => this.toast.error('Failed', parseApiError(err))
    });
  }

  openStock(item: InventoryItemListDto, op: 'add' | 'remove'): void {
    this.activeItem.set(item);
    this.stockOp = op;
    this.stockUnits = 10;
    this.modal.set('stock');
  }

  submitStock(): void {
    const id = this.activeItem()?.id;
    if (!id) return;
    const req$ =
      this.stockOp === 'add'
        ? this.api.addStock(id, Number(this.stockUnits))
        : this.api.removeStock(id, Number(this.stockUnits));
    req$.subscribe({
      next: () => {
        this.modal.set(null);
        this.toast.success('Stock updated');
        this.load();
      },
      error: (err) => this.toast.error('Stock update failed', parseApiError(err))
    });
  }

  openThreshold(item: InventoryItemListDto): void {
    this.activeItem.set(item);
    this.thresholdVal = 10;
    this.modal.set('threshold');
  }

  submitThreshold(): void {
    const id = this.activeItem()?.id;
    if (!id) return;
    this.api.adjustReorderThreshold(id, Number(this.thresholdVal)).subscribe({
      next: () => {
        this.modal.set(null);
        this.toast.success('Threshold updated');
        this.load();
      },
      error: (err) => this.toast.error('Failed', parseApiError(err))
    });
  }

  openInfo(item: InventoryItemListDto): void {
    this.activeItem.set(item);
    this.infoForm = { sku: item.sku, name: item.productName, description: '' };
    this.modal.set('info');
  }

  submitInfo(): void {
    const id = this.activeItem()?.id;
    if (!id) return;
    this.api.updateProductInfo(id, this.infoForm).subscribe({
      next: () => {
        this.modal.set(null);
        this.toast.success('Product info updated');
        this.load();
      },
      error: (err) => this.toast.error('Failed', parseApiError(err))
    });
  }

  openWeight(item: InventoryItemListDto): void {
    this.activeItem.set(item);
    this.weightForm = { weightValue: 1, weightUnit: 'Kg' };
    this.modal.set('weight');
  }

  submitWeight(): void {
    const id = this.activeItem()?.id;
    if (!id) return;
    this.api
      .updateWeight(id, Number(this.weightForm.weightValue), this.weightForm.weightUnit)
      .subscribe({
        next: () => {
          this.modal.set(null);
          this.toast.success('Weight updated');
          this.load();
        },
        error: (err) => this.toast.error('Failed', parseApiError(err))
      });
  }

  openDetails(item: InventoryItemListDto): void {
    this.activeItem.set(item);
    this.itemDetails.set(null);
    this.detailError.set('');
    this.modal.set('details');
    this.api.getById(item.id).subscribe({
      next: (d) => this.itemDetails.set(d),
      error: (err) => this.detailError.set(parseApiError(err))
    });
  }

  deactivate(id: string): void {
    if (!confirm('Deactivate this inventory item?')) return;
    this.api.deactivate(id).subscribe({
      next: () => {
        this.toast.info('Item deactivated');
        this.load();
      },
      error: (err) => this.toast.error('Failed', parseApiError(err))
    });
  }
}
