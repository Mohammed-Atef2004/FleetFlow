export interface ApiError {
  code: string;
  message: string;
}

export interface ApiResult<T = void> {
  isSuccess: boolean;
  isFailure: boolean;
  error: ApiError;
  value?: T;
}

// Shape returned by every paginated list endpoint. Services unwrap
// `items` so components keep receiving a plain array; the metadata is
// available to callers that want to render paging controls.
export interface PagedResult<T> {
  items: T[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export type StronglyTypedId = string | { id?: string; value?: string } | null | undefined;

export function extractId(raw: StronglyTypedId): string {
  if (!raw) return '';
  if (typeof raw === 'string') return raw;
  return raw.id ?? raw.value ?? '';
}

// ==========================================
// Enums (matching Backend Domain Enums)
// ==========================================

export enum UserRole {
  Customer = 0,
  Dispatcher = 1,
  Admin = 2,
  SuperAdmin = 3
}

export enum DriverStatus {
  Active = 1,
  Suspended = 3,
  Terminated = 4
}

export enum DriverSuspensionReason {
  LowRating = 0,
  Fraud = 1,
  LicenseExpired = 2,
  AdminAction = 3,
  Misconduct = 4
}

export enum VehicleStatus {
  Available = 1,
  InMaintenance = 3,
  Retired = 6,
  InUse = 7
}

export enum ShiftStatus {
  Planned = 0,
  Active = 1,
  Completed = 2,
  Cancelled = 3,
  Aborted = 4
}

export enum ShipmentStatus {
  Draft = 0,
  Created = 1,
  ReadyForPickup = 2,
  InTransit = 3,
  AtCustoms = 4,
  OutForDelivery = 5,
  Delivered = 6,
  Failed = 7,
  Cancelled = 8,
  Returned = 9
}

export enum ShipmentPriority {
  Economy = 0,
  Standard = 1,
  Express = 2,
  Overnight = 3
}

export enum WeightUnit {
  Kg = 0,
  Gram = 1,
  Pound = 2
}

export enum DimensionUnit {
  Cm = 0,
  Inch = 1
}

export enum RoutePointType {
  Origin = 0,
  Transit = 1,
  CustomsClearance = 2,
  SortingFacility = 3,
  OutForDelivery = 4,
  Destination = 5
}

export enum InvoiceStatus {
  Draft = 0,
  Issued = 1,
  Paid = 2,
  Cancelled = 3
}

export enum PaymentStatus {
  Pending = 0,
  Processed = 1,
  Failed = 2,
  Refunded = 3
}

export enum ClaimStatus {
  Submitted = 1,
  UnderReview = 2,
  Approved = 3,
  Rejected = 4,
  PaymentProcessed = 5,
  Closed = 6
}

// ==========================================
// Auth, Profile, Security & Users
// ==========================================

export interface RegisterRequest {
  email: string;
  username: string;
  password: string;
  firstName: string;
  lastName: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface LoginResponse {
  token: string | null;
  refreshToken: string | null;
  userId: string;
  requiresTwoFactor: boolean;
}

export interface VerifyTwoFactorLoginRequest {
  userId: string;
  totpCode: string;
}

export interface VerifyTwoFactorLoginResponse {
  token: string;
  refreshToken: string;
  userId: string;
}

export interface RefreshTokenRequest {
  refreshToken: string;
}

export interface RefreshTokenResponse {
  token: string;
  refreshToken: string;
  userId: string;
}

export interface ForgotPasswordRequest {
  email: string;
}

export interface ResetPasswordRequest {
  userId: string;
  token: string;
  newPassword: string;
  twoFactorCode?: string | null;
}

export interface UserProfile {
  id: string;
  username: string;
  email: string;
  firstname: string;
  lastname: string;
  phoneNumber?: string | null;
  role: string;
  isActive: boolean;
  isEmailConfirmed: boolean;
  lastLogin?: string | null;
}

export interface AdminUserDto {
  id: string;
  email: string;
  username: string;
  fullName: string;
  role: string;
  isActive: boolean;
  isEmailConfirmed: boolean;
  isDeleted: boolean;
  registeredAt: string;
  lastLoginAt?: string | null;
}

export interface Setup2FAResponse {
  secret: string;
  qrCodeUri: string;
}

export interface AuthenticatedSession {
  userId: string;
  identityId: string;
  email: string;
  username: string;
  role: string;
  exp: number;
}

// ==========================================
// Drivers
// ==========================================

export interface DriverDto {
  id: string;
  fullName: string;
  status: string;
  rating: number;
  ratingCount: number;
  licenseNumber: string;
  licenseExpiryDate: string;
  licenseCategory: string;
  currentShiftId?: string | null;
}

export interface HireDriverRequest {
  fullName: string;
  licenseNumber: string;
  expiryDate: string;
  category: string;
}

// ==========================================
// Vehicles
// ==========================================

export interface VehicleDetailsDto {
  id: string;
  plateNumber: string;
  status: string;
  model: string;
  year: number;
  lastMaintenanceDate?: string | null;
  maintenanceSchedules: MaintenanceScheduleDto[];
}

export interface MaintenanceScheduleDto {
  id: string;
  description: string;
  scheduledDate: string;
  isCompleted: boolean;
  completedAt?: string | null;
  remarks?: string | null;
}

export interface VehicleListItemDto {
  id: string;
  plateNumber: string;
  status: string;
  model: string;
  year: number;
  engineType: string;
}

export interface RegisterVehicleRequest {
  plateNumber: string;
  model: string;
  year: number;
  engineType: string;
}

export interface TrackedVehicle {
  id: string;
  plateNumber?: string;
  model?: string;
  year?: number;
  status?: string;
  maintenanceScheduleIds?: string[];
  addedAt: string;
}

// ==========================================
// Shifts
// ==========================================

export interface ShiftDto {
  id: string;
  driverId: string;
  start: string;
  end: string;
  status: string;
  startedAtUtc?: string | null;
  endedAtUtc?: string | null;
}

export interface CreateShiftRequest {
  driverId: string;
  start: string;
  end: string;
}

// ==========================================
// Shipments
// ==========================================

export interface ShipmentListDto {
  id: string;
  trackingNumber: string;
  status: string;
  destinationCity: string;
  carrierName?: string | null;
  totalPackages: number;
  createdAt: string;
}

export interface PackageDto {
  id: string;
  description: string;
  weightKg: number;
  declaredValue: number;
  currency: string;
  isFragile: boolean;
  requiresRefrigeration: boolean;
}

export interface ShipmentDetailsDto {
  id: string;
  trackingNumber: string;
  status: string;
  statusDescription: string;
  senderId: string;
  recipientName?: string | null;
  recipientPhone?: string | null;
  destinationCity: string;
  destinationAddress: string;
  pickupAddress?: string | null;
  carrierName?: string | null;
  estimatedDeliveryDate?: string | null;
  totalPackages: number;
  totalWeightKg: number;
  totalDeclaredValue: number;
  createdAt: string;
  deliveredAt?: string | null;
  packages: PackageDto[];
  routePoints: RoutePointDto[];
}

export interface RoutePointDto {
  id: string;
  location: string;
  description: string;
  arrivedAt: string;
  type: string;
}

export interface CreateShipmentRequest {
  senderId: string;
  street: string;
  city: string;
  state: string;
  zipCode: string;
  country: string;
  apartmentUnit?: string | null;
  trackingNumber: string;
  priority: ShipmentPriority;
  recipientName?: string | null;
  recipientPhone?: string | null;
  specialInstructions?: string | null;
  pickupStreet?: string | null;
  pickupCity?: string | null;
  pickupState?: string | null;
  pickupZipCode?: string | null;
  pickupCountry?: string | null;
  pickupApartmentUnit?: string | null;
}

export interface AddPackageRequest {
  description: string;
  weightValue: number;
  weightUnit: WeightUnit;
  length: number;
  width: number;
  height: number;
  dimensionUnit: DimensionUnit;
  category?: string | null;
  isFragile: boolean;
  requiresRefrigeration: boolean;
  declaredValue: number;
  currency: string;
}

// ==========================================
// Warehouses & Inventory
// ==========================================

export interface WarehouseListItem {
  id: StronglyTypedId;
  name: string;
  isActive: boolean;
  city: string;
  country: string;
  totalLocations: number;
}

export interface StorageLocationDto {
  id: StronglyTypedId;
  name: string;
  isActive: boolean;
  maxSlots: number;
  usedSlots: number;
  availableSlots: number;
  assignedItemIds: string[];
}

export interface WarehouseDetails {
  id: StronglyTypedId;
  name: string;
  isActive: boolean;
  street: string;
  city: string;
  country: string;
  zipCode: string;
  storageLocations: StorageLocationDto[];
}

export interface InventoryItemListDto {
  id: string;
  sku: string;
  productName: string;
  quantity: number;
  needsReorder: boolean;
  isOutOfStock: boolean;
  isActive: boolean;
}

export interface InventoryItemDetailsDto {
  id: string;
  isActive: boolean;
  sku: string;
  productName: string;
  description?: string | null;
  reorderThreshold: number;
  needsReorder: boolean;
  isOutOfStock: boolean;
  weightValue: number;
  weightUnit: string;
  warehouseId?: StronglyTypedId;
  storageLocationId?: StronglyTypedId;
}

// ==========================================
// Invoices & Payments
// ==========================================

export interface InvoiceDto {
  id: StronglyTypedId;
  status: InvoiceStatus | string;
  totalPrice: number;
  itemCount: number;
  shipmentId?: string | null;
}

export interface InvoiceItemDto {
  description: string;
  price: number;
  quantity: number;
  lineTotal: number;
}

export interface InvoiceDetailsDto {
  id: StronglyTypedId;
  status: InvoiceStatus | string;
  totalPrice: number;
  shipmentId?: string | null;
  items: InvoiceItemDto[];
}

export interface PaymentDetailsDto {
  id: string;
  invoiceId: string;
  amount: number;
  status: string;
  paymentMethodType: string;
  provider?: string | null;
  last4Digits?: string | null;
  transactionReference?: string | null;
  processedAt?: string | null;
  failureReason?: string | null;
}

export interface PaymentListItemDto {
  id: string;
  invoiceId: string;
  amount: number;
  status: string;
  paymentMethodType: string;
  processedAt?: string | null;
}

export interface ProcessPaymentRequest {
  invoiceId: string;
  amount: number;
  paymentMethodType: 'CreditCard' | 'BankTransfer' | 'Cash';
  provider?: string | null;
  last4Digits?: string | null;
}

// ==========================================
// Insurance Claims
// ==========================================

export interface ClaimDocumentDto {
  fileName: string;
  fileUrl: string;
  contentType: string;
  fileSizeBytes: number;
  uploadedAt: string;
}

export interface ClaimItemDto {
  id: string;
  description: string;
  unitValue: number;
  currency: string;
  quantity: number;
  totalValue: number;
}

export interface ClaimDto {
  id: string;
  claimNumber: string;
  shipmentId: string;
  customerId: string;
  status: string;
  claimAmount: number;
  claimCurrency: string;
  approvedAmount?: number | null;
  approvedCurrency?: string | null;
  description: string;
  rejectionReason?: string | null;
  submittedAt: string;
  reviewedAt?: string | null;
  processedAt?: string | null;
  document?: ClaimDocumentDto | null;
  items: ClaimItemDto[];
}

export interface ClaimSummaryDto {
  id: string;
  claimNumber: string;
  shipmentId: string;
  customerId: string;
  status: string;
  claimAmount: number;
  currency: string;
  submittedAt: string;
}

export interface SubmitClaimRequest {
  shipmentId: string;
  customerId: string;
  amount: number;
  currency: string;
  description: string;
  documentFileName?: string | null;
  documentFileUrl?: string | null;
  documentContentType?: string | null;
  documentFileSizeBytes?: number | null;
}

// ==========================================
// Dashboard
// ==========================================

export interface DashboardSummaryDto {
  totalShipments: number;
  inTransitShipments: number;
  deliveredShipments: number;
  totalDrivers: number;
  activeDrivers: number;
  activeShifts: number;
  trackedVehicles: number;
  totalWarehouses: number;
  totalInventoryItems: number;
  lowStockItems: number;
  totalInvoices: number;
  pendingClaims: number;
  totalPaidAmount: number;
}
