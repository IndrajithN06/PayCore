import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { lastValueFrom, toArray } from 'rxjs';
import { ID, detail } from '../../testing';
import { toLoadState } from '../load-state';
import { DashboardApi } from './dashboard-api';
import { PaymentsApi } from './payments-api';

describe('API services', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('sends page and size, and status only when one is chosen', () => {
    const api = TestBed.inject(PaymentsApi);

    api.list({ status: null, page: 2, pageSize: 10 }).subscribe();
    api.list({ status: 'Captured', page: 1, pageSize: 20 }).subscribe();

    http.expectOne('/api/payments?page=2&pageSize=10').flush({});
    http.expectOne('/api/payments?page=1&pageSize=20&status=Captured').flush({});
  });

  it('gets one payment and the dashboard summary', () => {
    TestBed.inject(PaymentsApi).get(ID).subscribe();
    TestBed.inject(DashboardApi).summary().subscribe();

    http.expectOne(`/api/payments/${ID}`).flush(detail());
    http.expectOne('/api/dashboard/summary').flush({});
  });

  it.each([
    [404, 'not-found'],
    [500, 'error'],
    [400, 'error'],
  ])('turns HTTP %i into the %s state', async (status, kind) => {
    const states = lastValueFrom(toLoadState(TestBed.inject(PaymentsApi).get(ID)).pipe(toArray()));

    http.expectOne(`/api/payments/${ID}`).flush('', { status, statusText: 'x' });

    expect((await states).map((s) => s.kind)).toEqual(['loading', kind]);
  });

  it('asks the user to wait after too many requests', async () => {
    const states = lastValueFrom(toLoadState(TestBed.inject(PaymentsApi).get(ID)).pipe(toArray()));

    http.expectOne(`/api/payments/${ID}`).flush('', { status: 429, statusText: 'x' });

    expect((await states)[1]).toEqual({
      kind: 'error',
      message: expect.stringContaining('Wait a minute'),
    });
  });

  it('explains a network failure', async () => {
    const states = lastValueFrom(toLoadState(TestBed.inject(PaymentsApi).get(ID)).pipe(toArray()));

    http.expectOne(`/api/payments/${ID}`).error(new ProgressEvent('error'));

    expect((await states)[1]).toEqual({
      kind: 'error',
      message: expect.stringContaining('Could not get a response'),
    });
  });
});
