import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { map, Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  InvoiceDetailsDto,
  InvoiceDto,
  PagedResult,
  StronglyTypedId
} from '../../models/api.models';

@Injectable({ providedIn: 'root' })
export class InvoicesService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/invoices`;

  getPage(pageNumber = 1, pageSize = 20): Observable<PagedResult<InvoiceDto>> {
    const params = new HttpParams()
      .set('pageNumber', String(pageNumber))
      .set('pageSize', String(pageSize));
    return this.http.get<PagedResult<InvoiceDto>>(this.baseUrl, { params });
  }

  getAll(pageNumber = 1, pageSize = 20): Observable<InvoiceDto[]> {
    return this.getPage(pageNumber, pageSize).pipe(map((page) => page.items));
  }

  getById(invoiceId: string): Observable<InvoiceDetailsDto> {
    return this.http.get<InvoiceDetailsDto>(`${this.baseUrl}/${invoiceId}`);
  }

  create(shipmentId: string): Observable<StronglyTypedId> {
    return this.http.post<StronglyTypedId>(this.baseUrl, { shipmentId });
  }

  addItem(
    invoiceId: string,
    payload: { description: string; price: number; quantity: number }
  ): Observable<unknown> {
    return this.http.post(`${this.baseUrl}/${invoiceId}/add-item`, payload);
  }

  issue(invoiceId: string): Observable<unknown> {
    return this.http.post(`${this.baseUrl}/${invoiceId}/issue`, {});
  }

  cancel(invoiceId: string): Observable<unknown> {
    return this.http.post(`${this.baseUrl}/${invoiceId}/cancel`, {});
  }
}
