import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  AskFleetAssistantRequest,
  ClaimRiskAssessmentDto,
  ExtractClaimDocumentRequest,
  ExtractedClaimDocumentDto,
  FleetAssistantAnswerDto,
  FuelAnomalyReportDto,
  InventoryDemandForecastDto,
  MaintenanceForecastDto,
  ShipmentEtaPredictionDto
} from '../../models/ai.models';

export interface AiCapabilityStatus {
  baselineAnalyticsAvailable: boolean;
  optionalAiNarrativeAvailable: boolean;
}

@Injectable({ providedIn: 'root' })
export class AiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/ai`;

  getStatus(): Observable<AiCapabilityStatus> {
    return this.http.get<AiCapabilityStatus>(`${this.baseUrl}/status`);
  }

  getMaintenanceForecast(vehicleId?: string | null): Observable<MaintenanceForecastDto> {
    let params = new HttpParams();
    if (vehicleId) params = params.set('vehicleId', vehicleId);
    return this.http.get<MaintenanceForecastDto>(`${this.baseUrl}/maintenance-forecast`, { params });
  }

  getFuelAnomalies(vehicleId?: string | null, lookbackDays = 90): Observable<FuelAnomalyReportDto> {
    let params = new HttpParams().set('lookbackDays', String(lookbackDays));
    if (vehicleId) params = params.set('vehicleId', vehicleId);
    return this.http.get<FuelAnomalyReportDto>(`${this.baseUrl}/fuel-anomalies`, { params });
  }

  getDemandForecast(
    inventoryItemId?: string | null,
    lookbackDays = 90,
    horizonDays = 30
  ): Observable<InventoryDemandForecastDto> {
    let params = new HttpParams()
      .set('lookbackDays', String(lookbackDays))
      .set('horizonDays', String(horizonDays));
    if (inventoryItemId) params = params.set('inventoryItemId', inventoryItemId);
    return this.http.get<InventoryDemandForecastDto>(`${this.baseUrl}/inventory/demand-forecast`, {
      params
    });
  }

  getShipmentEta(shipmentId: string): Observable<ShipmentEtaPredictionDto> {
    return this.http.get<ShipmentEtaPredictionDto>(`${this.baseUrl}/shipments/${shipmentId}/eta`);
  }

  getClaimRisk(claimId: string): Observable<ClaimRiskAssessmentDto> {
    return this.http.get<ClaimRiskAssessmentDto>(`${this.baseUrl}/claims/${claimId}/risk`);
  }

  extractClaimDocument(payload: ExtractClaimDocumentRequest): Observable<ExtractedClaimDocumentDto> {
    return this.http.post<ExtractedClaimDocumentDto>(
      `${this.baseUrl}/claims/extract-document`,
      payload
    );
  }

  askAssistant(question: string): Observable<FleetAssistantAnswerDto> {
    const payload: AskFleetAssistantRequest = { question };
    return this.http.post<FleetAssistantAnswerDto>(`${this.baseUrl}/assistant`, payload);
  }
}
