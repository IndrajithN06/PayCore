import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  CreatePaymentRequest,
  PaymentDetail,
  PaymentList,
  PaymentListQuery,
  PaymentSummary,
} from './payment.models';

/** The only place that knows the payment URLs. */
@Injectable({ providedIn: 'root' })
export class PaymentsApi {
  private readonly http = inject(HttpClient);

  list(query: PaymentListQuery): Observable<PaymentList> {
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);
    if (query.status) {
      params = params.set('status', query.status);
    }

    return this.http.get<PaymentList>('/api/payments', { params });
  }

  /** Sending the same key and request again returns the first answer. */
  create(request: CreatePaymentRequest, idempotencyKey: string): Observable<PaymentSummary> {
    return this.http.post<PaymentSummary>('/api/payments', request, {
      headers: { 'Idempotency-Key': idempotencyKey },
    });
  }

  get(id: string): Observable<PaymentDetail> {
    return this.http.get<PaymentDetail>(`/api/payments/${encodeURIComponent(id)}`);
  }
}
