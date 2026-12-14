import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { map, Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  PagedResult,
  PaymentDetailsDto,
  PaymentListItemDto,
  ProcessPaymentRequest
} from '../../models/api.models';

export interface PaymentCapabilities {
  stripeCheckoutAvailable: boolean;
  demoSimulatorAvailable: boolean;
}

@Injectable({ providedIn: 'root' })
export class PaymentsService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/payments`;

  getCapabilities(): Observable<PaymentCapabilities> {
    return this.http.get<PaymentCapabilities>(`${this.baseUrl}/capabilities`);
  }

  getHistoryPage(
    invoiceId?: string,
    status?: string,
    pageNumber = 1,
    pageSize = 20
  ): Observable<PagedResult<PaymentListItemDto>> {
    let params = new HttpParams()
      .set('pageNumber', String(pageNumber))
      .set('pageSize', String(pageSize));
    if (invoiceId) params = params.set('invoiceId', invoiceId);
    if (status) params = params.set('status', status);
    return this.http.get<PagedResult<PaymentListItemDto>>(`${this.baseUrl}/history`, {
      params
    });
  }

  getHistory(
    invoiceId?: string,
    status?: string,
    pageNumber = 1,
    pageSize = 20
  ): Observable<PaymentListItemDto[]> {
    return this.getHistoryPage(invoiceId, status, pageNumber, pageSize).pipe(
      map((page) => page.items)
    );
  }

  getById(id: string): Observable<PaymentDetailsDto> {
    return this.http.get<PaymentDetailsDto>(`${this.baseUrl}/${id}`);
  }

  process(payload: ProcessPaymentRequest): Observable<{ id: string }> {
    return this.http.post<{ id: string }>(`${this.baseUrl}/process`, payload);
  }

  startInvoiceCheckout(invoiceId: string): Observable<{ paymentId: string; checkoutUrl: string }> {
    return this.http.post<{ paymentId: string; checkoutUrl: string }>(
      `${this.baseUrl}/invoices/${invoiceId}/checkout`, {}
    );
  }

  refund(id: string): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/${id}/refund`, {});
  }
}
