import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  ClaimRiskAssessmentDto,
  ExtractedClaimDocumentDto,
  FleetAssistantAnswerDto,
  FuelAnomalyReportDto,
  InventoryDemandForecastDto,
  MaintenanceForecastDto,
  ShipmentEtaPredictionDto
} from '../../core/models/ai.models';
import { AiService } from '../../core/services/api/ai.service';
import { ToastService } from '../../core/services/toast.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AppIconComponent } from '../../shared/components/app-icon.component';

type AiTab = 'assistant' | 'maintenance' | 'fuel' | 'demand' | 'eta' | 'claim' | 'extract';

interface UploadedDocument {
  fileName: string;
  contentType: string;
  base64: string;
  sizeBytes: number;
}

@Component({
  selector: 'app-ai-operations',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, AppIconComponent],
  template: `
    <div class="page-header">
      <div>
        <div class="page-eyebrow"><app-icon name="shield" [size]="13" /> AI Operations</div>
        <h1>Fleet insights</h1>
        <p>
          Use explainable fleet rules for maintenance risk, fuel anomalies, stock demand, delivery ETA
          and claim risk. The optional AI provider turns these measured results into plain-language summaries.
        </p>
      </div>

      <div class="header-actions">
        <button type="button" class="btn btn-secondary" (click)="refreshActive()" [disabled]="busy()">
          <app-icon name="refresh" [size]="15" /> {{ busy() ? 'Working...' : 'Refresh' }}
        </button>
      </div>
    </div>

    @if (aiNarrativeAvailable() === false) {
      <div class="alert alert-info">
        <strong>Rule-based analysis is active.</strong> Forecasts and risk scores work without an AI account.
        The optional text assistant and summaries need an AI provider key; no AI calls are being made now.
      </div>
    } @else if (aiNarrativeAvailable() === true) {
      <div class="alert alert-success">
        <strong>AI summaries are connected.</strong> Scores and operational decisions still come from the
        system's rules; AI only explains them and cannot change shipments, claims, stock, or payments.
      </div>
    }

    <div class="tab-bar">
      @for (tab of tabs; track tab.id) {
        <button
          type="button"
          class="tab"
          [class.active]="activeTab() === tab.id"
          (click)="openTab(tab.id)"
        >
          <app-icon [name]="tab.icon" [size]="15" />
          {{ tab.label }}
        </button>
      }
    </div>

    @if (errorMsg()) {
      <div class="alert alert-danger">{{ errorMsg() }}</div>
    }

    @switch (activeTab()) {
      <!-- ───────────────────────── Assistant ───────────────────────── -->
      @case ('assistant') {
        <div class="card">
          <div class="card-header">
            <h2>Fleet Assistant</h2>
            <span class="ai-pill" [class.ai-on]="assistantAnswer()?.aiUsed">
              {{ assistantAnswer()?.aiUsed ? 'AI narrative' : 'Snapshot metrics' }}
            </span>
          </div>
          <div class="card-body">
            <form class="assistant-form" (ngSubmit)="askAssistant()">
              <textarea
                name="question"
                rows="2"
                placeholder="e.g. How many vehicles are in maintenance and which SKUs need reordering?"
                [ngModel]="assistantQuestion()"
                (ngModelChange)="assistantQuestion.set($event)"
              ></textarea>
              <button type="submit" class="btn btn-primary" [disabled]="busy() || !assistantQuestion().trim()">
                <app-icon name="search" [size]="15" /> Ask
              </button>
            </form>

            <div class="suggestion-row">
              @for (suggestion of suggestions; track suggestion) {
                <button type="button" class="filter-pill" (click)="useSuggestion(suggestion)">
                  {{ suggestion }}
                </button>
              }
            </div>

            @if (assistantAnswer(); as answer) {
              <div class="assistant-answer">
                <p>{{ answer.answer }}</p>
                <div class="metric-grid">
                  @for (metric of answer.metrics | keyvalue; track metric.key) {
                    <div class="metric-chip">
                      <span>{{ metricLabel(metric.key) }}</span>
                      <strong>{{ metric.value }}</strong>
                    </div>
                  }
                </div>
                <div class="muted small">
                  Sources: {{ answer.dataSources.join(', ') }} · Generated
                  {{ answer.generatedAt | date: 'short' }}
                </div>
              </div>
            } @else if (!busy()) {
              <div class="empty-state">
                <h3>Ask about the current fleet</h3>
                <p>The answer is built from a live read-only snapshot of vehicles, shipments, claims and inventory.</p>
              </div>
            }
          </div>
        </div>
      }

      <!-- ───────────────────────── Maintenance ───────────────────────── -->
      @case ('maintenance') {
        <div class="card">
          <div class="card-header">
            <h2>Predictive Maintenance</h2>
            @if (maintenance(); as report) {
              <span class="ai-pill" [class.ai-on]="report.aiUsed">
                {{ report.aiUsed ? 'AI narrative' : 'Deterministic' }}
              </span>
            }
          </div>

          @if (maintenance(); as report) {
            @if (report.summary || report.recommendation) {
              <div class="narrative">
                @if (report.summary) { <p>{{ report.summary }}</p> }
                @if (report.recommendation) {
                  <p class="muted"><strong>Recommendation:</strong> {{ report.recommendation }}</p>
                }
              </div>
            }
            @if (report.vehicles.length === 0) {
              <div class="empty-state"><p>No vehicles found.</p></div>
            } @else {
              <div class="table-wrap">
                <table class="data-table">
                  <thead>
                    <tr>
                      <th>Vehicle</th>
                      <th>Status</th>
                      <th>Odometer</th>
                      <th>Last Service</th>
                      <th>Next Service</th>
                      <th>Risk</th>
                      <th>Predicted Date</th>
                      <th>Recommendation</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (v of report.vehicles; track v.vehicleId) {
                      <tr>
                        <td>
                          <a [routerLink]="['/vehicles', v.vehicleId]" class="mono">{{ v.plateNumber }}</a>
                          <div class="muted small">{{ v.model }} ({{ v.year }})</div>
                        </td>
                        <td>{{ v.status }}</td>
                        <td class="tabular">{{ v.odometerReading != null ? (v.odometerReading | number: '1.0-0') + ' km' : '—' }}</td>
                        <td class="tabular">{{ v.lastCompletedMaintenanceAt ? (v.lastCompletedMaintenanceAt | date: 'mediumDate') : 'Never' }}</td>
                        <td class="tabular">{{ v.nextScheduledMaintenanceAt ? (v.nextScheduledMaintenanceAt | date: 'mediumDate') : '—' }}</td>
                        <td><span [ngClass]="'badge badge-' + riskVariant(v.riskLevel)">{{ v.riskLevel }} · {{ v.riskScore }}</span></td>
                        <td class="tabular">{{ v.predictedMaintenanceDate | date: 'mediumDate' }}</td>
                        <td class="reasons">{{ v.recommendation }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          } @else if (!busy()) {
            <div class="empty-state"><p>No forecast loaded.</p></div>
          }
        </div>
      }

      <!-- ───────────────────────── Fuel ───────────────────────── -->
      @case ('fuel') {
        <div class="card">
          <div class="card-header">
            <h2>Fuel Anomaly Detection</h2>
            @if (fuel(); as report) {
              <span class="ai-pill" [class.ai-on]="report.aiUsed">
                {{ report.aiUsed ? 'AI narrative' : 'Deterministic' }}
              </span>
            }
          </div>

          @if (fuel(); as report) {
            <div class="summary-strip" style="margin:16px 20px 0">
              <div class="summary-tile">
                <div><span class="tile-label">Anomalies</span><span class="tile-value">{{ report.anomalies.length }}</span></div>
              </div>
              <div class="summary-tile">
                <div><span class="tile-label">Vehicles Analyzed</span><span class="tile-value">{{ report.vehiclesAnalyzed }}</span></div>
              </div>
              <div class="summary-tile">
                <div><span class="tile-label">Insufficient History</span><span class="tile-value">{{ report.vehiclesWithInsufficientHistory }}</span></div>
              </div>
            </div>

            @if (report.summary || report.recommendation) {
              <div class="narrative">
                @if (report.summary) { <p>{{ report.summary }}</p> }
                @if (report.recommendation) {
                  <p class="muted"><strong>Recommendation:</strong> {{ report.recommendation }}</p>
                }
              </div>
            }

            @if (report.anomalies.length === 0) {
              <div class="empty-state"><p>No fuel consumption anomalies detected.</p></div>
            } @else {
              <div class="table-wrap">
                <table class="data-table">
                  <thead>
                    <tr>
                      <th>Vehicle</th>
                      <th>Reading At</th>
                      <th>L/100km</th>
                      <th>Baseline</th>
                      <th>Deviation</th>
                      <th>Severity</th>
                      <th>Signals</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (a of report.anomalies; track a.vehicleId + a.readingAt) {
                      <tr>
                        <td><a [routerLink]="['/vehicles', a.vehicleId]" class="mono">{{ a.plateNumber }}</a></td>
                        <td class="tabular">{{ a.readingAt | date: 'short' }}</td>
                        <td class="tabular">{{ a.litersPer100Km | number: '1.0-2' }}</td>
                        <td class="tabular">{{ a.baselineLitersPer100Km | number: '1.0-2' }}</td>
                        <td class="tabular">+{{ a.deviationPercent | number: '1.0-1' }}%</td>
                        <td><span [ngClass]="'badge badge-' + riskVariant(a.severity)">{{ a.severity }}</span></td>
                        <td class="reasons">
                          <ul>
                            @for (reason of a.reasons; track reason) { <li>{{ reason }}</li> }
                          </ul>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          } @else if (!busy()) {
            <div class="empty-state"><p>No fuel report loaded.</p></div>
          }
        </div>
      }

      <!-- ───────────────────────── Demand ───────────────────────── -->
      @case ('demand') {
        <div class="card">
          <div class="card-header">
            <h2>Inventory Demand Forecast</h2>
            @if (demand(); as report) {
              <span class="ai-pill" [class.ai-on]="report.aiUsed">
                {{ report.aiUsed ? 'AI narrative' : 'Deterministic' }}
              </span>
            }
          </div>

          @if (demand(); as report) {
            <div class="narrative">
              <p class="muted small">
                Lookback {{ report.lookbackDays }} days · Horizon {{ report.horizonDays }} days ·
                Generated {{ report.generatedAt | date: 'short' }}
              </p>
              @if (report.summary) { <p>{{ report.summary }}</p> }
              @if (report.recommendation) {
                <p class="muted"><strong>Recommendation:</strong> {{ report.recommendation }}</p>
              }
            </div>

            @if (report.items.length === 0) {
              <div class="empty-state"><p>No inventory items found.</p></div>
            } @else {
              <div class="table-wrap">
                <table class="data-table">
                  <thead>
                    <tr>
                      <th>SKU</th>
                      <th>Product</th>
                      <th>On Hand</th>
                      <th>Daily Demand</th>
                      <th>Forecast</th>
                      <th>Reorder Point</th>
                      <th>Suggested Order</th>
                      <th>Days to Stock-out</th>
                      <th>Risk</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (item of report.items; track item.inventoryItemId) {
                      <tr>
                        <td class="mono">{{ item.sku }}</td>
                        <td>{{ item.productName }}</td>
                        <td class="tabular">{{ item.currentQuantity }}</td>
                        <td class="tabular">{{ item.averageDailyDemand | number: '1.0-2' }}</td>
                        <td class="tabular">{{ item.forecastUnits }}</td>
                        <td class="tabular">{{ item.suggestedReorderPoint }}</td>
                        <td class="tabular"><strong>{{ item.recommendedOrderQuantity }}</strong></td>
                        <td class="tabular">{{ item.daysUntilStockOut != null ? item.daysUntilStockOut : '—' }}</td>
                        <td><span [ngClass]="'badge badge-' + riskVariant(item.riskLevel)">{{ item.riskLevel }}</span></td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          } @else if (!busy()) {
            <div class="empty-state"><p>No forecast loaded.</p></div>
          }
        </div>
      }

      <!-- ───────────────────────── ETA ───────────────────────── -->
      @case ('eta') {
        <div class="card">
          <div class="card-header"><h2>Shipment ETA Prediction</h2></div>
          <div class="card-body">
            <form class="lookup-form" (ngSubmit)="loadEta()">
              <input name="etaShipment" class="mono" placeholder="Shipment UUID" [ngModel]="etaShipmentId()" (ngModelChange)="etaShipmentId.set($event)" />
              <button type="submit" class="btn btn-primary" [disabled]="busy() || !etaShipmentId().trim()">
                Predict ETA
              </button>
            </form>

            @if (eta(); as prediction) {
              <div class="prediction">
                <div class="prediction-head">
                  <div>
                    <span class="muted small">Tracking</span>
                    <h3 class="mono">{{ prediction.trackingNumber }}</h3>
                  </div>
                  <span [ngClass]="'badge badge-' + riskVariant(prediction.delayRisk)">
                    {{ prediction.delayRisk }} delay risk
                  </span>
                </div>
                <div class="stats-grid" style="margin:16px 0">
                  <div class="stat-card">
                    <div class="stat-top"><span>Predicted Delivery</span></div>
                    <div class="stat-value" style="font-size:18px">
                      {{ prediction.predictedDeliveryDate ? (prediction.predictedDeliveryDate | date: 'mediumDate') : '—' }}
                    </div>
                    <div class="stat-sub">Status: {{ prediction.status }}</div>
                  </div>
                  <div class="stat-card">
                    <div class="stat-top"><span>Confidence</span></div>
                    <div class="stat-value">{{ prediction.confidenceScore }}%</div>
                    <div class="stat-sub">Destination: {{ prediction.destinationCity }}</div>
                  </div>
                  <div class="stat-card">
                    <div class="stat-top"><span>Carrier ETA</span></div>
                    <div class="stat-value" style="font-size:18px">
                      {{ prediction.estimatedDeliveryDate ? (prediction.estimatedDeliveryDate | date: 'mediumDate') : 'Not set' }}
                    </div>
                    <div class="stat-sub">Carrier: {{ prediction.carrierName || 'Unassigned' }}</div>
                  </div>
                </div>
                <p><strong>Recommendation:</strong> {{ prediction.recommendation }}</p>
                @if (prediction.summary) { <p class="muted">{{ prediction.summary }}</p> }
                <ul class="reasons-list">
                  @for (reason of prediction.reasons; track reason) { <li>{{ reason }}</li> }
                </ul>
              </div>
            } @else if (!busy()) {
              <div class="empty-state"><p>Enter a shipment UUID to predict its delivery date and delay risk.</p></div>
            }
          </div>
        </div>
      }

      <!-- ───────────────────────── Claim risk ───────────────────────── -->
      @case ('claim') {
        <div class="card">
          <div class="card-header"><h2>Claim Risk &amp; Fraud Scoring</h2></div>
          <div class="card-body">
            <form class="lookup-form" (ngSubmit)="loadClaimRisk()">
              <input name="riskClaim" class="mono" placeholder="Claim UUID" [ngModel]="riskClaimId()" (ngModelChange)="riskClaimId.set($event)" />
              <button type="submit" class="btn btn-primary" [disabled]="busy() || !riskClaimId().trim()">
                Assess Risk
              </button>
            </form>

            @if (claimRisk(); as risk) {
              <div class="prediction">
                <div class="prediction-head">
                  <div>
                    <span class="muted small">Claim</span>
                    <h3 class="mono">{{ risk.claimNumber }}</h3>
                  </div>
                  <span [ngClass]="'badge badge-' + riskVariant(risk.riskLevel)">
                    {{ risk.riskLevel }} · {{ risk.riskScore }}/100
                  </span>
                </div>
                <div class="stats-grid" style="margin:16px 0">
                  <div class="stat-card">
                    <div class="stat-top"><span>Claim Amount</span></div>
                    <div class="stat-value" style="font-size:18px">{{ risk.claimAmount | currency: risk.currency }}</div>
                    <div class="stat-sub">Status: {{ risk.status }}</div>
                  </div>
                  <div class="stat-card">
                    <div class="stat-top"><span>Claims (12 months)</span></div>
                    <div class="stat-value">{{ risk.customerClaimCountLastYear }}</div>
                    <div class="stat-sub">Average: {{ risk.customerAverageAmount | currency: risk.currency }}</div>
                  </div>
                  <div class="stat-card">
                    <div class="stat-top"><span>Same Shipment</span></div>
                    <div class="stat-value">{{ risk.claimsForSameShipment }}</div>
                    <div class="stat-sub">Document: {{ risk.hasSupportingDocument ? 'Attached' : 'Missing' }}</div>
                  </div>
                </div>
                <p><strong>Recommendation:</strong> {{ risk.recommendation }}</p>
                @if (risk.summary) { <p class="muted">{{ risk.summary }}</p> }
                <ul class="reasons-list">
                  @for (reason of risk.reasons; track reason) { <li>{{ reason }}</li> }
                </ul>
              </div>
            } @else if (!busy()) {
              <div class="empty-state"><p>Enter a claim UUID to score its risk and see the reasons.</p></div>
            }
          </div>
        </div>
      }

      <!-- ───────────────────────── Document extraction ───────────────────────── -->
      @case ('extract') {
        <div class="card">
          <div class="card-header">
            <h2>Claim Document Extraction</h2>
            <span class="ai-pill" [class.ai-on]="extracted()?.aiUsed">
              {{ extracted() ? 'Model output' : 'Text or image' }}
            </span>
          </div>
          <div class="card-body">
            <div class="form-grid">
              <div class="form-field full">
                <label>Document (text, CSV, JSON, PNG, JPEG or WebP · max 5 MB)</label>
                <input type="file" accept=".txt,.csv,.json,.png,.jpg,.jpeg,.webp" (change)="onFileSelected($event)" />
              </div>
              <div class="form-field">
                <label>Optional Claim UUID</label>
                <input name="extractClaim" class="mono" placeholder="Validate against an existing claim" [ngModel]="extractClaimId()" (ngModelChange)="extractClaimId.set($event)" />
              </div>
              <div class="form-field">
                <label>&nbsp;</label>
                <button
                  type="button"
                  class="btn btn-primary"
                  [disabled]="busy() || !document()"
                  (click)="extractDocument()"
                >
                  <app-icon name="file-text" [size]="15" /> Extract Fields
                </button>
              </div>
            </div>

            @if (document(); as doc) {
              <p class="muted small">
                Selected: <strong>{{ doc.fileName }}</strong> · {{ doc.contentType }} · {{ doc.sizeBytes | number }} bytes
              </p>
            }

            @if (extracted(); as result) {
              <div class="extract-result">
                <div class="detail-grid">
                  <div class="kv-item"><span class="kv-label">Claim Number</span><span class="kv-value mono">{{ result.claimNumber || '—' }}</span></div>
                  <div class="kv-item"><span class="kv-label">Shipment ID</span><span class="kv-value mono">{{ result.shipmentId || '—' }}</span></div>
                  <div class="kv-item"><span class="kv-label">Customer ID</span><span class="kv-value mono">{{ result.customerId || '—' }}</span></div>
                  <div class="kv-item"><span class="kv-label">Total Amount</span><span class="kv-value">{{ result.totalAmount != null ? (result.totalAmount | currency: (result.currency || 'USD')) : '—' }}</span></div>
                  <div class="kv-item"><span class="kv-label">Document Date</span><span class="kv-value">{{ result.documentDate ? (result.documentDate | date: 'mediumDate') : '—' }}</span></div>
                  <div class="kv-item"><span class="kv-label">Model</span><span class="kv-value mono">{{ result.model }}</span></div>
                  @if (result.description) {
                    <div class="kv-item" style="grid-column:1/-1">
                      <span class="kv-label">Description</span><span class="kv-value">{{ result.description }}</span>
                    </div>
                  }
                </div>

                @if (result.items.length > 0) {
                  <h3 class="section-title">Extracted Items</h3>
                  <div class="table-wrap">
                    <table class="data-table">
                      <thead><tr><th>Description</th><th>Quantity</th><th>Unit Value</th></tr></thead>
                      <tbody>
                        @for (item of result.items; track item.description) {
                          <tr>
                            <td>{{ item.description }}</td>
                            <td class="tabular">{{ item.quantity }}</td>
                            <td class="tabular">{{ item.unitValue != null ? (item.unitValue | number: '1.2-2') : '—' }}</td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }

                @if (result.warnings.length > 0) {
                  <div class="alert alert-warning" style="margin-top:16px">
                    <div>
                      <strong>Warnings</strong>
                      <ul class="reasons-list">
                        @for (warning of result.warnings; track warning) { <li>{{ warning }}</li> }
                      </ul>
                    </div>
                  </div>
                }
              </div>
            } @else if (!busy()) {
              <div class="empty-state"><p>Upload a claim document to extract structured fields.</p></div>
            }
          </div>
        </div>
      }
    }
  `,
  styles: [`
    .tab-bar {
      display: flex;
      gap: 6px;
      flex-wrap: wrap;
      margin-bottom: 18px;
    }

    .tab {
      display: inline-flex;
      align-items: center;
      gap: 7px;
      padding: 8px 14px;
      border-radius: 999px;
      border: 1px solid var(--border-color);
      background: var(--bg-surface);
      color: var(--text-secondary);
      font-family: inherit;
      font-size: 13px;
      font-weight: 500;
      cursor: pointer;
      transition: all 0.14s ease;
    }

    .tab:hover { border-color: var(--border-strong); color: var(--text-primary); }
    .tab.active { background: var(--primary); border-color: var(--primary); color: #fff; }

    .ai-pill {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 4px 11px;
      border-radius: 999px;
      background: var(--neutral-soft);
      color: var(--text-muted);
      font-size: 12px;
      font-weight: 600;
    }

    .ai-pill.ai-on { background: var(--primary-soft); color: var(--primary); }

    .assistant-form {
      display: flex;
      gap: 10px;
      align-items: flex-end;
    }

    .assistant-form textarea {
      flex: 1;
      padding: 10px 12px;
      border: 1px solid var(--border-strong);
      border-radius: var(--radius-sm);
      font-family: inherit;
      font-size: 13.5px;
      resize: vertical;
    }

    .suggestion-row {
      display: flex;
      gap: 6px;
      flex-wrap: wrap;
      margin: 12px 0 4px;
    }

    .assistant-answer {
      margin-top: 18px;
      padding: 16px;
      border-radius: var(--radius-md);
      background: var(--bg-subtle);
      border: 1px solid var(--border-color);
    }

    .assistant-answer p { margin: 0 0 14px; font-size: 14px; }

    .metric-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(140px, 1fr));
      gap: 8px;
      margin-bottom: 12px;
    }

    .metric-chip {
      display: flex;
      flex-direction: column;
      gap: 2px;
      padding: 9px 12px;
      border-radius: var(--radius-sm);
      background: var(--bg-surface);
      border: 1px solid var(--border-color);
    }

    .metric-chip span { font-size: 11px; color: var(--text-muted); text-transform: uppercase; letter-spacing: 0.04em; }
    .metric-chip strong { font-size: 18px; }

    .narrative {
      padding: 14px 20px;
      border-bottom: 1px solid var(--border-color);
      background: var(--bg-subtle);
    }

    .narrative p { margin: 0 0 6px; }

    .reasons { max-width: 320px; }
    .reasons ul, .reasons-list { margin: 0; padding-left: 16px; }
    .reasons li, .reasons-list li { font-size: 12.5px; color: var(--text-secondary); }

    .lookup-form {
      display: flex;
      gap: 10px;
      align-items: center;
      margin-bottom: 18px;
    }

    .lookup-form input {
      flex: 1;
      max-width: 460px;
      padding: 9px 12px;
      border: 1px solid var(--border-strong);
      border-radius: var(--radius-sm);
      font-size: 13.5px;
    }

    .prediction {
      border-top: 1px solid var(--border-color);
      padding-top: 18px;
    }

    .prediction-head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
      flex-wrap: wrap;
    }

    .prediction-head h3 { margin: 2px 0 0; font-size: 18px; }

    .muted { color: var(--text-muted); }
    .small { font-size: 12.5px; }

    .section-title {
      font-size: 12px;
      font-weight: 700;
      text-transform: uppercase;
      letter-spacing: 0.06em;
      color: var(--text-muted);
      margin: 20px 0 10px;
    }

    .extract-result { margin-top: 18px; }
  `]
})
export class AiOperationsComponent implements OnInit {
  private readonly api = inject(AiService);
  private readonly toast = inject(ToastService);

  readonly tabs: { id: AiTab; label: string; icon: string }[] = [
    { id: 'assistant', label: 'Assistant', icon: 'search' },
    { id: 'maintenance', label: 'Maintenance', icon: 'truck' },
    { id: 'fuel', label: 'Fuel Anomalies', icon: 'alert' },
    { id: 'demand', label: 'Demand', icon: 'boxes' },
    { id: 'eta', label: 'ETA', icon: 'package' },
    { id: 'claim', label: 'Claim Risk', icon: 'shield' },
    { id: 'extract', label: 'Extract Document', icon: 'file-text' }
  ];

  readonly suggestions = [
    'How many vehicles are in maintenance?',
    'Which SKUs need reordering?',
    'How many shipments are in transit?',
    'How many claims are pending review?'
  ];

  readonly activeTab = signal<AiTab>('assistant');
  readonly busy = signal(false);
  readonly errorMsg = signal('');
  readonly aiNarrativeAvailable = signal<boolean | null>(null);

  readonly assistantQuestion = signal('');
  readonly assistantAnswer = signal<FleetAssistantAnswerDto | null>(null);

  readonly maintenance = signal<MaintenanceForecastDto | null>(null);
  readonly fuel = signal<FuelAnomalyReportDto | null>(null);
  readonly demand = signal<InventoryDemandForecastDto | null>(null);

  readonly etaShipmentId = signal('');
  readonly eta = signal<ShipmentEtaPredictionDto | null>(null);

  readonly riskClaimId = signal('');
  readonly claimRisk = signal<ClaimRiskAssessmentDto | null>(null);

  readonly document = signal<UploadedDocument | null>(null);
  readonly extractClaimId = signal('');
  readonly extracted = signal<ExtractedClaimDocumentDto | null>(null);

  ngOnInit(): void {
    this.api.getStatus().subscribe({
      next: (status) => this.aiNarrativeAvailable.set(status.optionalAiNarrativeAvailable),
      error: () => this.aiNarrativeAvailable.set(false)
    });
    this.loadMaintenance();
  }

  openTab(tab: AiTab): void {
    this.activeTab.set(tab);
    this.errorMsg.set('');

    if (tab === 'maintenance' && !this.maintenance()) this.loadMaintenance();
    if (tab === 'fuel' && !this.fuel()) this.loadFuel();
    if (tab === 'demand' && !this.demand()) this.loadDemand();
  }

  refreshActive(): void {
    switch (this.activeTab()) {
      case 'assistant':
        if (this.assistantQuestion().trim()) this.askAssistant();
        break;
      case 'maintenance':
        this.loadMaintenance();
        break;
      case 'fuel':
        this.loadFuel();
        break;
      case 'demand':
        this.loadDemand();
        break;
      case 'eta':
        if (this.etaShipmentId().trim()) this.loadEta();
        break;
      case 'claim':
        if (this.riskClaimId().trim()) this.loadClaimRisk();
        break;
      case 'extract':
        if (this.document()) this.extractDocument();
        break;
    }
  }

  useSuggestion(question: string): void {
    this.assistantQuestion.set(question);
    this.askAssistant();
  }

  askAssistant(): void {
    const question = this.assistantQuestion().trim();
    if (!question) return;

    this.busy.set(true);
    this.errorMsg.set('');
    this.api.askAssistant(question).subscribe({
      next: (answer) => {
        this.assistantAnswer.set(answer);
        this.busy.set(false);
      },
      error: (err) => {
        this.busy.set(false);
        this.errorMsg.set(parseApiError(err));
      }
    });
  }

  loadMaintenance(): void {
    this.busy.set(true);
    this.errorMsg.set('');
    this.api.getMaintenanceForecast().subscribe({
      next: (report) => {
        this.maintenance.set(report);
        this.busy.set(false);
      },
      error: (err) => {
        this.busy.set(false);
        this.errorMsg.set(parseApiError(err));
      }
    });
  }

  loadFuel(): void {
    this.busy.set(true);
    this.errorMsg.set('');
    this.api.getFuelAnomalies().subscribe({
      next: (report) => {
        this.fuel.set(report);
        this.busy.set(false);
      },
      error: (err) => {
        this.busy.set(false);
        this.errorMsg.set(parseApiError(err));
      }
    });
  }

  loadDemand(): void {
    this.busy.set(true);
    this.errorMsg.set('');
    this.api.getDemandForecast().subscribe({
      next: (report) => {
        this.demand.set(report);
        this.busy.set(false);
      },
      error: (err) => {
        this.busy.set(false);
        this.errorMsg.set(parseApiError(err));
      }
    });
  }

  loadEta(): void {
    const id = this.etaShipmentId().trim();
    if (!id) return;

    this.busy.set(true);
    this.errorMsg.set('');
    this.api.getShipmentEta(id).subscribe({
      next: (prediction) => {
        this.eta.set(prediction);
        this.busy.set(false);
      },
      error: (err) => {
        this.eta.set(null);
        this.busy.set(false);
        this.errorMsg.set(parseApiError(err));
      }
    });
  }

  loadClaimRisk(): void {
    const id = this.riskClaimId().trim();
    if (!id) return;

    this.busy.set(true);
    this.errorMsg.set('');
    this.api.getClaimRisk(id).subscribe({
      next: (risk) => {
        this.claimRisk.set(risk);
        this.busy.set(false);
      },
      error: (err) => {
        this.claimRisk.set(null);
        this.busy.set(false);
        this.errorMsg.set(parseApiError(err));
      }
    });
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;

    if (file.size > 5 * 1024 * 1024) {
      this.toast.error('Document too large', 'The maximum size is 5 MB.');
      input.value = '';
      return;
    }

    const reader = new FileReader();
    reader.onload = () => {
      const result = String(reader.result ?? '');
      const base64 = result.includes(',') ? result.split(',', 2)[1] : result;

      this.document.set({
        fileName: file.name,
        contentType: file.type || 'application/octet-stream',
        base64,
        sizeBytes: file.size
      });
      this.extracted.set(null);
    };
    reader.onerror = () => this.toast.error('Could not read the file');
    reader.readAsDataURL(file);
  }

  extractDocument(): void {
    const doc = this.document();
    if (!doc) return;

    this.busy.set(true);
    this.errorMsg.set('');
    this.api
      .extractClaimDocument({
        fileName: doc.fileName,
        contentType: doc.contentType,
        contentBase64: doc.base64,
        claimId: this.extractClaimId().trim() || null
      })
      .subscribe({
        next: (result) => {
          this.extracted.set(result);
          this.busy.set(false);
        },
        error: (err) => {
          this.busy.set(false);
          this.errorMsg.set(parseApiError(err));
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

  metricLabel(key: string): string {
    const labels: Record<string, string> = {
      vehiclesTotal: 'Vehicles',
      vehiclesAvailable: 'Available',
      vehiclesInUse: 'In Use',
      vehiclesInMaintenance: 'In Maintenance',
      shipmentsTotal: 'Shipments',
      shipmentsInTransit: 'In Transit',
      claimsPending: 'Claims Pending',
      inventoryActive: 'Active SKUs',
      inventoryNeedingReorder: 'Need Reorder'
    };
    return labels[key] ?? key;
  }
}
