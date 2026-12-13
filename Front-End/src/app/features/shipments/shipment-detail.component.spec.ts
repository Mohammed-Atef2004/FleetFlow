import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { ShipmentDetailsDto } from '../../core/models/api.models';
import { AiService } from '../../core/services/api/ai.service';
import { ShipmentsService } from '../../core/services/api/shipments.service';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { ShipmentDetailComponent } from './shipment-detail.component';

function details(): ShipmentDetailsDto {
  return {
    id: 'shp-1',
    trackingNumber: 'TRK-001',
    status: 'InTransit',
    statusDescription: 'Arrived at Cairo Hub: Sorting complete.',
    senderId: 'SND-123',
    recipientName: 'Mona',
    recipientPhone: '0100000000',
    destinationCity: 'Alexandria',
    destinationAddress: '1 Corniche Road',
    carrierName: 'Nile Express',
    estimatedDeliveryDate: null,
    totalPackages: 1,
    totalWeightKg: 5,
    totalDeclaredValue: 750,
    createdAt: '2026-01-01T00:00:00Z',
    deliveredAt: null,
    packages: [
      {
        id: 'pkg-1',
        description: 'Laptop',
        weightKg: 5,
        declaredValue: 750,
        currency: 'USD',
        isFragile: true,
        requiresRefrigeration: false
      }
    ],
    routePoints: [
      {
        id: 'rp-1',
        location: 'Cairo Hub',
        description: 'Sorting complete',
        arrivedAt: '2026-01-01T10:00:00Z',
        type: 'Transit'
      },
      {
        id: 'rp-2',
        location: 'Giza Depot',
        description: 'Customs paperwork cleared',
        arrivedAt: '2026-01-01T12:00:00Z',
        type: 'CustomsClearance'
      }
    ]
  };
}

function routeRowCells(fixture: ReturnType<typeof TestBed.createComponent>): Element[] {
  const cards = Array.from<HTMLElement>(fixture.nativeElement.querySelectorAll('.card'));
  const routesCard = cards.find((card) => card.textContent?.includes('Route Checkpoints'));
  if (!routesCard) return [];
  return Array.from(routesCard.querySelectorAll('tbody tr'));
}

describe('ShipmentDetailComponent', () => {
  const getById = vi.fn();
  let role: 'Customer' | 'Dispatcher' = 'Dispatcher';

  beforeEach(async () => {
    getById.mockReset();
    getById.mockReturnValue(of(details()));
    role = 'Dispatcher';

    await TestBed.configureTestingModule({
      imports: [ShipmentDetailComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { paramMap: of(convertToParamMap({ id: 'shp-1' })) }
        },
        { provide: ShipmentsService, useValue: { getById } },
        { provide: AiService, useValue: { getShipmentEta: vi.fn() } },
        { provide: AuthService, useValue: { session: () => null, userRole: () => role } },
        {
          provide: ToastService,
          useValue: { success: vi.fn(), error: vi.fn(), info: vi.fn(), warning: vi.fn() }
        }
      ]
    }).compileComponents();
  });

  it('loads the shipment and renders every route checkpoint', () => {
    const fixture = TestBed.createComponent(ShipmentDetailComponent);
    fixture.detectChanges();
    fixture.detectChanges();

    expect(getById).toHaveBeenCalledWith('shp-1');

    const rows = routeRowCells(fixture);
    expect(rows.length).toBe(2);

    expect(rows[0].textContent).toContain('Cairo Hub');
    expect(rows[0].textContent).toContain('Transit');
    expect(rows[1].textContent).toContain('Giza Depot');
    expect(rows[1].textContent).toContain('Customs Clearance');
  });

  it('shows an empty state when there are no route checkpoints', () => {
    getById.mockReturnValue(of({ ...details(), routePoints: [] }));

    const fixture = TestBed.createComponent(ShipmentDetailComponent);
    fixture.detectChanges();
    fixture.detectChanges();

    expect(routeRowCells(fixture).length).toBe(0);
    expect(fixture.nativeElement.textContent).toContain('No route checkpoints recorded yet');
  });

  it('maps route point types to readable labels and falls back to the raw value', () => {
    const fixture = TestBed.createComponent(ShipmentDetailComponent);
    fixture.detectChanges();

    const component = fixture.componentInstance;
    expect(component.routePointLabel('OutForDelivery')).toBe('Out for Delivery');
    expect(component.routePointLabel('SortingFacility')).toBe('Sorting Facility');
    expect(component.routePointLabel('SomethingNew')).toBe('SomethingNew');
  });

  it('shows customers only customer shipment actions', () => {
    role = 'Customer';

    const fixture = TestBed.createComponent(ShipmentDetailComponent);
    fixture.detectChanges();

    const actions = fixture.nativeElement.querySelector('.header-actions').textContent;
    expect(actions).toContain('Update Address');
    expect(actions).toContain('Cancel Shipment');
    expect(actions).not.toContain('Assign Carrier');
    expect(actions).not.toContain('Dispatch');
    expect(actions).not.toContain('Mark Delivered');
  });
});
