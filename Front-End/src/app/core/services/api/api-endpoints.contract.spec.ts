import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import {
  ClaimStatus,
  DimensionUnit,
  DriverSuspensionReason,
  RoutePointType,
  ShipmentPriority,
  ShipmentStatus,
  ShiftStatus,
  UserRole,
  VehicleStatus,
  WeightUnit
} from '../../models/api.models';
import { AuthService } from '../auth.service';
import { AdminService } from './admin.service';
import { AiService } from './ai.service';
import { ClaimsService } from './claims.service';
import { DashboardService } from './dashboard.service';
import { DriversService } from './drivers.service';
import { InventoryService } from './inventory.service';
import { InvoicesService } from './invoices.service';
import { PaymentsService } from './payments.service';
import { ProfileService } from './profile.service';
import { ShiftsService } from './shifts.service';
import { ShipmentsService } from './shipments.service';
import { VehiclesService } from './vehicles.service';
import { WarehousesService } from './warehouses.service';

describe('Frontend-to-Backend API Endpoint Contracts', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'auth/login', children: [] }]),
        provideHttpClient(),
        provideHttpClientTesting()
      ]
    });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('AuthService hits /api/authentication/* endpoints with expected verbs and payloads', () => {
    const auth = TestBed.inject(AuthService);

    auth.register({
      email: 'u@test.com',
      username: 'utest',
      password: 'Password1!',
      firstName: 'Test',
      lastName: 'User'
    }).subscribe();
    const regReq = httpMock.expectOne('/api/authentication/register');
    expect(regReq.request.method).toBe('POST');
    regReq.flush({ isSuccess: true, isFailure: false, error: { code: '', message: '' }, value: 'u1' });

    auth.login({ email: 'u@test.com', password: 'Password1!' }).subscribe();
    const loginReq = httpMock.expectOne('/api/authentication/login');
    expect(loginReq.request.method).toBe('POST');
    loginReq.flush({ isSuccess: true, isFailure: false, error: { code: '', message: '' } });

    auth.verifyTwoFactorLogin({ userId: 'u1', totpCode: '123456' }).subscribe();
    const twoFaReq = httpMock.expectOne('/api/authentication/verify-2fa-login');
    expect(twoFaReq.request.method).toBe('POST');
    twoFaReq.flush({ isSuccess: true, isFailure: false, error: { code: '', message: '' } });

    auth.confirmEmail('u1', 'tok').subscribe();
    const ceReq = httpMock.expectOne('/api/authentication/confirm-email?userId=u1&token=tok');
    expect(ceReq.request.method).toBe('GET');
    ceReq.flush('OK');

    auth.confirmEmailChange('u1', 'n@test.com', 'tok').subscribe();
    const cecReq = httpMock.expectOne(
      '/api/authentication/confirm-email-change?userId=u1&newEmail=n@test.com&token=tok'
    );
    expect(cecReq.request.method).toBe('GET');
    cecReq.flush('OK');

    auth.forgotPassword({ email: 'u@test.com' }).subscribe();
    const fpReq = httpMock.expectOne('/api/authentication/forgot-password');
    expect(fpReq.request.method).toBe('POST');
    fpReq.flush('OK');

    auth.resetPassword({ userId: 'u1', token: 'tok', newPassword: 'NewPassword1!', twoFactorCode: null }).subscribe();
    const rpReq = httpMock.expectOne('/api/authentication/reset-password');
    expect(rpReq.request.method).toBe('POST');
    rpReq.flush('OK');

    auth.logout().subscribe();
    const logoutReq = httpMock.expectOne('/api/authentication/logout');
    expect(logoutReq.request.method).toBe('POST');
    logoutReq.flush({});
  });

  it('DashboardService and AdminService match backend routes', () => {
    const dashboard = TestBed.inject(DashboardService);
    const admin = TestBed.inject(AdminService);

    dashboard.getSummary().subscribe();
    const sumReq = httpMock.expectOne('/api/dashboard/summary');
    expect(sumReq.request.method).toBe('GET');
    sumReq.flush({});

    admin.getPage(2, 10, 'ali', 'Admin', 'Active').subscribe();
    const listReq = httpMock.expectOne(
      '/api/admin/users?pageNumber=2&pageSize=10&search=ali&role=Admin&status=Active'
    );
    expect(listReq.request.method).toBe('GET');
    listReq.flush({ items: [], pageNumber: 2, pageSize: 10, totalCount: 0, totalPages: 0, hasPreviousPage: true, hasNextPage: false });

    admin.changeRole('u1', UserRole.Dispatcher).subscribe();
    const roleReq = httpMock.expectOne('/api/admin/users/u1/role');
    expect(roleReq.request.method).toBe('PUT');
    expect(roleReq.request.body).toEqual({ newRole: UserRole.Dispatcher });
    roleReq.flush(null);

    admin.deactivateUser('u1', 'inactive').subscribe();
    const deactReq = httpMock.expectOne('/api/admin/users/u1/deactivate');
    expect(deactReq.request.method).toBe('POST');
    expect(deactReq.request.body).toEqual({ reason: 'inactive' });
    deactReq.flush(null);

    admin.reactivateUser('u1').subscribe();
    expect(httpMock.expectOne('/api/admin/users/u1/reactivate').request.method).toBe('POST');

    admin.unlockAccount('u1').subscribe();
    expect(httpMock.expectOne('/api/admin/users/u1/unlock').request.method).toBe('POST');

    admin.deleteUser('u1', 'cleanup').subscribe();
    const delReq = httpMock.expectOne('/api/admin/users/u1');
    expect(delReq.request.method).toBe('DELETE');
    expect(delReq.request.body).toEqual({ reason: 'cleanup' });
    delReq.flush(null);
  });

  it('ProfileService matches /api/profile and /api/security routes', () => {
    const profile = TestBed.inject(ProfileService);

    profile.getProfile().subscribe();
    expect(httpMock.expectOne('/api/profile').request.method).toBe('GET');

    profile.changeName('Ada', 'Lovelace').subscribe();
    const nameReq = httpMock.expectOne('/api/profile/change-name');
    expect(nameReq.request.method).toBe('PUT');
    expect(nameReq.request.body).toEqual({ firstName: 'Ada', lastName: 'Lovelace' });
    nameReq.flush(null);

    profile.changeEmail('new@test.com', 'Pass1!', '123456').subscribe();
    const emailReq = httpMock.expectOne('/api/profile/change-email');
    expect(emailReq.request.method).toBe('POST');
    emailReq.flush('OK');

    profile.changePassword('Pass1!', 'Pass2!', null).subscribe();
    expect(httpMock.expectOne('/api/profile/change-password').request.method).toBe('PUT');

    profile.setPhoneNumber('+201001234567', 'Pass1!', null).subscribe();
    expect(httpMock.expectOne('/api/profile/set-phone-number').request.method).toBe('PUT');

    profile.setup2FA().subscribe();
    expect(httpMock.expectOne('/api/security/setup-2fa').request.method).toBe('GET');

    profile.confirm2FASetup('123456', 'SECRET').subscribe();
    expect(httpMock.expectOne('/api/security/confirm-2fa-setup').request.method).toBe('POST');

    profile.disable2FA('Pass1!', '123456').subscribe();
    expect(httpMock.expectOne('/api/security/2fa/disable').request.method).toBe('POST');
  });

  it('ShipmentsService matches /api/shipments/* endpoints', () => {
    const shipments = TestBed.inject(ShipmentsService);

    shipments.getPage(ShipmentStatus.InTransit, 1, 20).subscribe();
    expect(httpMock.expectOne('/api/shipments?pageNumber=1&pageSize=20&status=3').request.method).toBe('GET');

    shipments.getById('s1').subscribe();
    expect(httpMock.expectOne('/api/shipments/s1').request.method).toBe('GET');

    shipments.getPackages('s1').subscribe();
    expect(httpMock.expectOne('/api/shipments/s1/packages').request.method).toBe('GET');

    shipments.create({
      senderId: 'snd-1',
      street: '1 Main',
      city: 'Cairo',
      state: 'C',
      zipCode: '11511',
      country: 'EG',
      trackingNumber: 'TRK-1',
      priority: ShipmentPriority.Express
    }).subscribe();
    expect(httpMock.expectOne('/api/shipments').request.method).toBe('POST');

    shipments.addPackage('s1', {
      description: 'Box',
      weightValue: 2,
      weightUnit: WeightUnit.Kg,
      length: 10,
      width: 10,
      height: 10,
      dimensionUnit: DimensionUnit.Cm,
      isFragile: false,
      requiresRefrigeration: false,
      declaredValue: 50,
      currency: 'USD'
    }).subscribe();
    expect(httpMock.expectOne('/api/shipments/s1/packages').request.method).toBe('POST');

    shipments.removePackage('s1', 'p1').subscribe();
    expect(httpMock.expectOne('/api/shipments/s1/packages/p1').request.method).toBe('DELETE');

    shipments.assignCarrier('s1', 'DHL', null).subscribe();
    expect(httpMock.expectOne('/api/shipments/s1/assign-carrier').request.method).toBe('POST');

    shipments.dispatch('s1').subscribe();
    expect(httpMock.expectOne('/api/shipments/s1/dispatch').request.method).toBe('POST');

    shipments.markDelivered('s1', '2026-12-10T10:00:00Z', 'Mona').subscribe();
    expect(httpMock.expectOne('/api/shipments/s1/deliver').request.method).toBe('POST');

    shipments.markDeliveryFailed('s1', 'Closed').subscribe();
    expect(httpMock.expectOne('/api/shipments/s1/delivery-failed').request.method).toBe('POST');

    shipments.cancel('s1', 'Cancelled by user', 'admin').subscribe();
    expect(httpMock.expectOne('/api/shipments/s1/cancel').request.method).toBe('POST');

    shipments.updateAddress('s1', { street: '2 St', city: 'Giza', state: 'G', zipCode: '12511', country: 'EG' }).subscribe();
    expect(httpMock.expectOne('/api/shipments/s1/address').request.method).toBe('PATCH');

    shipments.addRoutePoint('s1', {
      location: 'Hub',
      description: 'Arrived',
      arrivedAt: '2026-12-10T10:00:00Z',
      type: RoutePointType.Transit
    }).subscribe();
    expect(httpMock.expectOne('/api/shipments/s1/route-points').request.method).toBe('POST');
  });

  it('VehiclesService, DriversService, and ShiftsService match backend routes', () => {
    const vehicles = TestBed.inject(VehiclesService);
    const drivers = TestBed.inject(DriversService);
    const shifts = TestBed.inject(ShiftsService);

    vehicles.getPage(1, 20, 'Available').subscribe();
    expect(httpMock.expectOne('/api/vehicles?pageNumber=1&pageSize=20&status=Available').request.method).toBe('GET');

    vehicles.getById('v1').subscribe();
    expect(httpMock.expectOne('/api/vehicles/v1').request.method).toBe('GET');

    let registeredId = '';
    vehicles.register({ plateNumber: 'ABC-1', model: 'FH16', year: 2025, engineType: 'Diesel' }).subscribe((id) => (registeredId = id));
    const vReg = httpMock.expectOne('/api/vehicles');
    expect(vReg.request.method).toBe('POST');
    vReg.flush({ value: 'v-guid-1' });
    expect(registeredId).toBe('v-guid-1');

    vehicles.scheduleMaintenance('v1', { scheduledDate: '2026-12-20T09:00:00Z', description: 'Oil' }).subscribe();
    expect(httpMock.expectOne('/api/vehicles/v1/maintenance').request.method).toBe('POST');

    vehicles.rescheduleMaintenance('v1', 'sch1', '2026-12-21T09:00:00Z').subscribe();
    expect(httpMock.expectOne('/api/vehicles/v1/maintenance/sch1').request.method).toBe('PATCH');

    vehicles.completeMaintenance('v1', 'sch1', 'OK').subscribe();
    expect(httpMock.expectOne('/api/vehicles/v1/maintenance/sch1/complete').request.method).toBe('POST');

    vehicles.recordFuel('v1', 50, 1000).subscribe();
    expect(httpMock.expectOne('/api/vehicles/v1/fuel').request.method).toBe('POST');

    vehicles.updateStatus('v1', VehicleStatus.InUse).subscribe();
    const stReq = httpMock.expectOne('/api/vehicles/v1/status');
    expect(stReq.request.method).toBe('PATCH');
    expect(stReq.request.body).toEqual({ newStatus: VehicleStatus.InUse });
    stReq.flush(null);

    vehicles.retire('v1').subscribe();
    expect(httpMock.expectOne('/api/vehicles/v1/retire').request.method).toBe('POST');

    drivers.getPage(1, 20).subscribe();
    expect(httpMock.expectOne('/api/drivers?pageNumber=1&pageSize=20').request.method).toBe('GET');

    drivers.getById('d1').subscribe();
    expect(httpMock.expectOne('/api/drivers/d1').request.method).toBe('GET');

    drivers.hire({ fullName: 'Ali', licenseNumber: 'L1', expiryDate: '2028-01-01', category: 'Heavy' }).subscribe();
    expect(httpMock.expectOne('/api/drivers').request.method).toBe('POST');

    drivers.updateName('d1', 'Ali B').subscribe();
    expect(httpMock.expectOne('/api/drivers/d1/name').request.method).toBe('PUT');

    drivers.updateLicense('d1', { licenseNumber: 'L2', expiryDate: '2029-01-01', category: 'Heavy' }).subscribe();
    expect(httpMock.expectOne('/api/drivers/d1/license').request.method).toBe('PUT');

    drivers.suspend('d1', DriverSuspensionReason.AdminAction).subscribe();
    expect(httpMock.expectOne('/api/drivers/d1/suspend').request.method).toBe('POST');

    drivers.reactivate('d1').subscribe();
    expect(httpMock.expectOne('/api/drivers/d1/reactivate').request.method).toBe('POST');

    drivers.terminate('d1').subscribe();
    expect(httpMock.expectOne('/api/drivers/d1/terminate').request.method).toBe('POST');

    drivers.recordRating('d1', 4.5).subscribe();
    expect(httpMock.expectOne('/api/drivers/d1/ratings').request.method).toBe('POST');

    drivers.assignShift('d1', '2026-12-12T08:00:00Z', '2026-12-12T16:00:00Z').subscribe();
    expect(httpMock.expectOne('/api/drivers/d1/shifts').request.method).toBe('POST');

    drivers.clearShift('d1').subscribe();
    expect(httpMock.expectOne('/api/drivers/d1/shift').request.method).toBe('DELETE');

    shifts.getPage('d1', ShiftStatus.Active, 1, 20).subscribe();
    expect(httpMock.expectOne('/api/shifts?pageNumber=1&pageSize=20&driverId=d1&status=1').request.method).toBe('GET');

    shifts.getById('sh1').subscribe();
    expect(httpMock.expectOne('/api/shifts/sh1').request.method).toBe('GET');

    shifts.create({ driverId: 'd1', start: '2026-12-12T08:00:00Z', end: '2026-12-12T16:00:00Z' }).subscribe();
    expect(httpMock.expectOne('/api/shifts').request.method).toBe('POST');

    shifts.start('sh1').subscribe();
    expect(httpMock.expectOne('/api/shifts/sh1/start').request.method).toBe('POST');

    shifts.complete('sh1').subscribe();
    expect(httpMock.expectOne('/api/shifts/sh1/complete').request.method).toBe('POST');

    shifts.abort('sh1').subscribe();
    expect(httpMock.expectOne('/api/shifts/sh1/abort').request.method).toBe('POST');

    shifts.cancel('sh1').subscribe();
    expect(httpMock.expectOne('/api/shifts/sh1/cancel').request.method).toBe('POST');

    shifts.reschedule('sh1', '2026-12-13T08:00:00Z', '2026-12-13T16:00:00Z').subscribe();
    expect(httpMock.expectOne('/api/shifts/sh1').request.method).toBe('PUT');
  });

  it('WarehousesService, InventoryService, InvoicesService, PaymentsService, ClaimsService, and AiService match backend routes', () => {
    const warehouses = TestBed.inject(WarehousesService);
    const inventory = TestBed.inject(InventoryService);
    const invoices = TestBed.inject(InvoicesService);
    const payments = TestBed.inject(PaymentsService);
    const claims = TestBed.inject(ClaimsService);
    const ai = TestBed.inject(AiService);

    ai.getStatus().subscribe();
    expect(httpMock.expectOne('/api/ai/status').request.method).toBe('GET');

    warehouses.getPage(true, 1, 20).subscribe();
    expect(httpMock.expectOne('/api/warehouses?activeOnly=true&pageNumber=1&pageSize=20').request.method).toBe('GET');

    warehouses.getById('w1').subscribe();
    expect(httpMock.expectOne('/api/warehouses/w1').request.method).toBe('GET');

    warehouses.create({ name: 'Hub', street: 'St', city: 'Cairo', country: 'EG', zipCode: '11511' }).subscribe();
    expect(httpMock.expectOne('/api/warehouses').request.method).toBe('POST');

    warehouses.addStorageLocation('w1', { name: 'A1', maxSlots: 10 }).subscribe();
    expect(httpMock.expectOne('/api/warehouses/w1/storage-locations').request.method).toBe('POST');

    warehouses.removeStorageLocation('w1', 'l1').subscribe();
    expect(httpMock.expectOne('/api/warehouses/w1/storage-locations/l1').request.method).toBe('DELETE');

    warehouses.assignItem('w1', 'l1', 'i1').subscribe();
    expect(httpMock.expectOne('/api/warehouses/w1/storage-locations/l1/items/i1').request.method).toBe('POST');

    warehouses.unassignItem('w1', 'l1', 'i1').subscribe();
    expect(httpMock.expectOne('/api/warehouses/w1/storage-locations/l1/items/i1').request.method).toBe('DELETE');

    warehouses.updateAddress('w1', { street: 'St2', city: 'Giza', country: 'EG', zipCode: '12511' }).subscribe();
    expect(httpMock.expectOne('/api/warehouses/w1/address').request.method).toBe('PUT');

    warehouses.deactivate('w1').subscribe();
    expect(httpMock.expectOne('/api/warehouses/w1').request.method).toBe('DELETE');

    inventory.getPage(true, 1, 20).subscribe();
    expect(httpMock.expectOne('/api/inventory?activeOnly=true&pageNumber=1&pageSize=20').request.method).toBe('GET');

    inventory.getById('i1').subscribe();
    expect(httpMock.expectOne('/api/inventory/i1').request.method).toBe('GET');

    inventory.create({ sku: 'SKU1', name: 'Item', initialQuantity: 10, reorderThreshold: 2, weightValue: 1, weightUnit: 'Kg' }).subscribe();
    expect(httpMock.expectOne('/api/inventory').request.method).toBe('POST');

    inventory.addStock('i1', 5).subscribe();
    expect(httpMock.expectOne('/api/inventory/i1/stock/add').request.method).toBe('POST');

    inventory.removeStock('i1', 2).subscribe();
    expect(httpMock.expectOne('/api/inventory/i1/stock/remove').request.method).toBe('POST');

    inventory.adjustReorderThreshold('i1', 4).subscribe();
    expect(httpMock.expectOne('/api/inventory/i1/reorder-threshold').request.method).toBe('PATCH');

    inventory.updateProductInfo('i1', { sku: 'SKU2', name: 'Item2', description: null }).subscribe();
    expect(httpMock.expectOne('/api/inventory/i1/product-info').request.method).toBe('PUT');

    inventory.updateWeight('i1', 2.5, 'Kg').subscribe();
    expect(httpMock.expectOne('/api/inventory/i1/weight').request.method).toBe('PATCH');

    inventory.deactivate('i1').subscribe();
    expect(httpMock.expectOne('/api/inventory/i1').request.method).toBe('DELETE');

    invoices.getPage(1, 20).subscribe();
    expect(httpMock.expectOne('/api/invoices?pageNumber=1&pageSize=20').request.method).toBe('GET');

    invoices.getById('inv1').subscribe();
    expect(httpMock.expectOne('/api/invoices/inv1').request.method).toBe('GET');

    invoices.create('shipment-1').subscribe();
    expect(httpMock.expectOne('/api/invoices').request.method).toBe('POST');

    invoices.addItem('inv1', { description: 'Fee', price: 100, quantity: 1 }).subscribe();
    expect(httpMock.expectOne('/api/invoices/inv1/add-item').request.method).toBe('POST');

    invoices.issue('inv1').subscribe();
    expect(httpMock.expectOne('/api/invoices/inv1/issue').request.method).toBe('POST');

    invoices.cancel('inv1').subscribe();
    expect(httpMock.expectOne('/api/invoices/inv1/cancel').request.method).toBe('POST');

    payments.getHistoryPage('inv1', 'Processed', 1, 20).subscribe();
    expect(httpMock.expectOne('/api/payments/history?pageNumber=1&pageSize=20&invoiceId=inv1&status=Processed').request.method).toBe('GET');

    payments.getCapabilities().subscribe();
    expect(httpMock.expectOne('/api/payments/capabilities').request.method).toBe('GET');

    payments.getById('pay1').subscribe();
    expect(httpMock.expectOne('/api/payments/pay1').request.method).toBe('GET');

    payments.process({ invoiceId: 'inv1', amount: 100, paymentMethodType: 'Cash' }).subscribe();
    expect(httpMock.expectOne('/api/payments/process').request.method).toBe('POST');

    payments.startInvoiceCheckout('inv1').subscribe();
    expect(httpMock.expectOne('/api/payments/invoices/inv1/checkout').request.method).toBe('POST');

    payments.refund('pay1').subscribe();
    expect(httpMock.expectOne('/api/payments/pay1/refund').request.method).toBe('PUT');

    claims.getPendingPage(1, 20).subscribe();
    expect(httpMock.expectOne('/api/claims/pending?pageNumber=1&pageSize=20').request.method).toBe('GET');

    claims.getByStatusPage(ClaimStatus.Approved, 1, 20).subscribe();
    expect(httpMock.expectOne('/api/claims?status=3&pageNumber=1&pageSize=20').request.method).toBe('GET');

    claims.getById('c1').subscribe();
    expect(httpMock.expectOne('/api/claims/c1').request.method).toBe('GET');

    claims.submit({ shipmentId: 's1', customerId: 'u1', amount: 100, currency: 'USD', description: 'Damaged' }).subscribe();
    expect(httpMock.expectOne('/api/claims/submit').request.method).toBe('POST');

    claims.startReview('c1').subscribe();
    expect(httpMock.expectOne('/api/claims/c1/start-review').request.method).toBe('PUT');

    claims.approve('c1', 90, 'USD').subscribe();
    expect(httpMock.expectOne('/api/claims/c1/approve').request.method).toBe('PUT');

    claims.reject('c1', 'Not covered').subscribe();
    expect(httpMock.expectOne('/api/claims/c1/reject').request.method).toBe('PUT');

    claims.processPayment('c1').subscribe();
    expect(httpMock.expectOne('/api/claims/c1/process-payment').request.method).toBe('PUT');

    ai.getMaintenanceForecast('v1').subscribe();
    expect(httpMock.expectOne('/api/ai/maintenance-forecast?vehicleId=v1').request.method).toBe('GET');

    ai.getFuelAnomalies('v1', 60).subscribe();
    expect(httpMock.expectOne('/api/ai/fuel-anomalies?lookbackDays=60&vehicleId=v1').request.method).toBe('GET');

    ai.getDemandForecast('i1', 60, 15).subscribe();
    expect(httpMock.expectOne('/api/ai/inventory/demand-forecast?lookbackDays=60&horizonDays=15&inventoryItemId=i1').request.method).toBe('GET');

    ai.getShipmentEta('s1').subscribe();
    expect(httpMock.expectOne('/api/ai/shipments/s1/eta').request.method).toBe('GET');

    ai.getClaimRisk('c1').subscribe();
    expect(httpMock.expectOne('/api/ai/claims/c1/risk').request.method).toBe('GET');

    ai.extractClaimDocument({ fileName: 'doc.txt', contentType: 'text/plain', contentBase64: 'QQ==' }).subscribe();
    expect(httpMock.expectOne('/api/ai/claims/extract-document').request.method).toBe('POST');

    ai.askAssistant('Fleet status?').subscribe();
    expect(httpMock.expectOne('/api/ai/assistant').request.method).toBe('POST');
  });
});
