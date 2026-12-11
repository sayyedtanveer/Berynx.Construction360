import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { M06Page } from './m06.page';

describe('M06Page', () => {
  it('loads persisted orders and labels unavailable downstream modules without fabricating data', async () => {
    const api = {
      get: vi.fn((path: string) => {
        if (path.startsWith('/m06/orders?')) {
          return of({ rows: [{
            salesOrderId: 'order-1', number: 'SO-TEST-1', status: 'Confirmed',
            customerNameSnapshot: 'Test customer', orderDate: '2026-04-10', total: 1250,
          }], total: 1 });
        }
        if (path === '/m06/orders/order-1') {
          return of({
            salesOrderId: 'order-1', number: 'SO-TEST-1', status: 'Confirmed',
            customerNameSnapshot: 'Test customer', orderDate: '2026-04-10',
            fulfilment: {
              orderedQuantity: 5, scheduledQuantity: 0, deliveredQuantity: null,
              invoicedQuantity: null, paidAmount: null,
              downstreamState: 'Pending modules M08, M10 and M11',
            },
            lines: [], schedules: [], amendments: [], activities: [], documents: [],
            purchaseOrders: { state: 'unavailable' }, dispatches: { state: 'unavailable' },
          });
        }
        if (path.startsWith('/m05/quotations')) return of({ rows: [] });
        return of([]);
      }),
      post: vi.fn(() => of({})),
      getText: vi.fn(() => of('')),
    };
    await TestBed.configureTestingModule({
      imports: [M06Page],
      providers: [{ provide: ApiClient, useValue: api }],
    }).compileComponents();

    const fixture = TestBed.createComponent(M06Page);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(api.get).toHaveBeenCalledWith(expect.stringContaining('/m06/orders?'));
    expect(api.get).toHaveBeenCalledWith('/m03/parties?role=Customer');
    expect(api.get).toHaveBeenCalledWith('/m03/products?includeInactive=false');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('SO-TEST-1');
    expect((fixture.nativeElement as HTMLElement).textContent).not.toContain('Order 360');

    fixture.componentInstance.openDetail({ salesOrderId: 'order-1' });
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('—Delivered');
    expect(text).toContain('No downstream PO, dispatch, challan, invoice or receipt is persisted');
  });

  it('opens the enabled Order 360 view and retains the current order list', async () => {
    const api = {
      get: vi.fn((path: string) => {
        if (path === '/m06/order-overview/availability') return of({ enabled: true });
        if (path.startsWith('/m06/orders?')) return of({
          rows: [{ salesOrderId: 'order-1', number: 'SO-TEST-1', status: 'Confirmed' }], total: 1,
        });
        if (path === '/m06/orders/order-1/overview') return of({
          sections: [
            { kind: 'challans', state: 'notStarted', records: [] },
            { kind: 'approvals', state: 'available', records: [
              { id: 'approval-1', label: 'Approval request', at: '2026-12-10', status: 'Approved', parentId: null },
            ] },
            { kind: 'receipts', state: 'available', records: [
              { id: 'receipt-1', label: 'RC-001', at: '2026-12-10', status: 'Posted', parentId: null },
            ] },
            { kind: 'notes', state: 'available', records: [
              { id: 'note-1', label: 'CN-001', at: '2026-12-10', status: 'Cancelled', parentId: null },
            ] },
            { kind: 'vouchers', state: 'available', records: [
              { id: 'voucher-1', label: 'JV-001', at: '2026-12-10', status: 'Posted', parentId: null },
            ] },
            { kind: 'goodsReceipts', state: 'available', records: [
              { id: 'grn-1', label: 'GRN-001', at: '2026-12-10', status: 'Posted', parentId: 'po-1' },
            ] },
            { kind: 'disputes', state: 'available', records: [
              { id: 'dispute-1', label: 'Quality concern', at: '2026-12-10', status: 'Open', parentId: null },
            ] },
            { kind: 'schedules', state: 'available', records: [
              { id: 'schedule-1', label: 'Delivery schedule', at: '2026-12-10', status: 'Planned', parentId: null },
            ] },
          ],
          quantities: [{ lineId: 'line-1', product: 'Steel', unit: 'MT',
            ordered: 100, accepted: 94.5, eligibleToInvoice: 94.5, postedInvoiceQuantity: null }],
          estimatedMarginPercent: null,
          delivery: {
            lines: [{ lineId: 'line-1', product: 'Steel', unit: 'MT', ordered: 100, planned: 96,
              loaded: 96, dispatched: 96, arrived: 96, reportedDelivered: 94.5, verifiedAccepted: 94.5,
              returned: 1.5, challaned: 94.5, invoiced: null, notDispatched: 4,
              dispatchedNotAccepted: 1.5, aboveOrdered: 0 }],
            trips: [], hasMoreTrips: false,
          },
        });
        if (path.startsWith('/m05/quotations')) return of({ rows: [] });
        return of([]);
      }),
    };
    await TestBed.configureTestingModule({
      imports: [M06Page],
      providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M06Page);
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    const open = Array.from(page.querySelectorAll('button')).find(button => button.textContent === 'Order 360')!;
    open.click();
    fixture.detectChanges();
    await fixture.whenStable();

    const overview = page.querySelector('app-order-overview')!;
    expect(api.get).toHaveBeenCalledWith('/m06/orders/order-1/overview');
    expect(overview.querySelector('table')?.textContent).toContain('94.5');
    expect(overview.querySelector('table')?.textContent).toContain('Unavailable');
    expect(overview.textContent).toContain('Not started');
    expect(overview.querySelector('a[href="/m02/approvals/approval-1"]')?.textContent).toContain('Approval request');
    expect(overview.querySelector('a[href="/m11/receipts/receipt-1"]')?.textContent).toContain('RC-001');
    expect(overview.querySelector('a[href="/m11/notes/note-1"]')?.textContent).toContain('CN-001');
    expect(overview.querySelector('a[href="/m12/accounting/vouchers/voucher-1"]')?.textContent).toContain('JV-001');
    expect(overview.querySelector('a[href="/m07/procurement/goods-receipts/grn-1"]')?.textContent).toContain('GRN-001');
    expect(overview.querySelector('a[href="/m19/quality/disputes/dispute-1"]')?.textContent).toContain('Dispute activity');
    expect(overview.querySelector('a[href="/m06/orders?record=order-1&schedule=schedule-1"]')?.textContent).toContain('Delivery schedule');
    expect(overview.textContent).not.toContain('Stored margin');
    const reconciliation = overview.querySelector('app-delivery-reconciliation');
    expect(reconciliation?.textContent).toContain('Dispatched without verified acceptance');
    expect(reconciliation?.textContent).toContain('1.5');
    page.querySelector<HTMLButtonElement>('button[aria-label="Close Order 360"]')!.click();
    fixture.detectChanges();
    expect(page.querySelector('app-order-overview')).toBeNull();
    expect(page.textContent).toContain('SO-TEST-1');
    expect(api.get.mock.calls.filter(([path]) => path.startsWith('/m06/orders?'))).toHaveLength(1);
  });

  it('opens the authorized order and selects only the linked delivery schedule', async () => {
    const order = '76000000-0000-0000-0000-000000000001';
    const schedule = '76000000-0000-0000-0000-000000000002';
    const api = {
      get: vi.fn((path: string) => {
        if (path === `/m06/orders/${order}`) return of({
          salesOrderId: order, number: 'SO-TEST-2', status: 'Confirmed', lines: [],
          schedules: [{ scheduleId: schedule, status: 'Cancelled', quantity: 5, operationalNotes: 'Selected delivery' },
            { scheduleId: 'other', status: 'Planned', quantity: 10, operationalNotes: 'Other delivery' }],
        });
        if (path.startsWith('/m06/orders?') || path.startsWith('/m05/quotations')) return of({ rows: [] });
        return of([]);
      }),
    };
    await TestBed.configureTestingModule({
      imports: [M06Page],
      providers: [provideRouter([]), { provide: ApiClient, useValue: api },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap({ record: order, schedule }) } } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M06Page);
    fixture.detectChanges();
    await fixture.whenStable();
    const record = (fixture.nativeElement as HTMLElement).querySelector('dialog[aria-label="Sales order details"]')
      ?? (fixture.nativeElement as HTMLElement).querySelector('dialog');
    expect(api.get).toHaveBeenCalledWith(`/m06/orders/${order}`);
    expect(record?.querySelector('[aria-current=true]')?.textContent).toContain('Cancelled');
    expect(record?.textContent).not.toContain('Other delivery');
    [...(record?.querySelectorAll('button') ?? [])].find(button => button.textContent?.includes('Show all schedules'))?.click();
    fixture.detectChanges();
    expect(record?.textContent).toContain('Other delivery');
  });
});
