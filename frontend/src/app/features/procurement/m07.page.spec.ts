import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { M07Page } from './m07.page';

describe('M07Page pagination', () => {
  it('opens the payable report only with both existing purchase and cost grants', async () => {
    let permissions = ['m07.purchase_orders.view'];
    const api = { get: vi.fn((path: string) => {
      if (path === '/m02/context') return of({ permissions });
      if (path.startsWith('/m07/purchase-orders?')) return of({ rows: [], total: 0, pageSize: 25 });
      if (path.startsWith('/m07/payables?')) return of({ rows: [], total: 0, page: 1, pageSize: 25, asOf: '2026-12-10' });
      return of([]);
    }) };
    await TestBed.configureTestingModule({
      imports: [M07Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const limited = TestBed.createComponent(M07Page);
    limited.detectChanges();
    expect(limited.nativeElement.textContent).not.toContain('Supplier payables');
    limited.destroy();

    permissions = [...permissions, 'global.view_cost'];
    const permitted = TestBed.createComponent(M07Page);
    permitted.detectChanges();
    const element = permitted.nativeElement as HTMLElement;
    Array.from(element.querySelectorAll('button')).find(button => button.textContent?.trim() === 'Supplier payables')!.click();
    permitted.detectChanges();
    expect(api.get).toHaveBeenCalledWith('/m07/payables?page=1');
    expect(element.textContent).toContain('No open supplier bills match these filters.');
  });

  it('reloads valid pages, resets filters, and stops at the known page boundaries', async () => {
    const listRequests: string[] = [];
    const api = {
      get: vi.fn((path: string) => {
        if (path.startsWith('/m07/purchase-orders?')) {
          listRequests.push(path);
          return of({ rows: [], total: 50, pageSize: 25 });
        }
        return of([]);
      }),
    };
    await TestBed.configureTestingModule({
      imports: [M07Page],
      providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();

    const fixture = TestBed.createComponent(M07Page);
    fixture.detectChanges();
    await fixture.whenStable();
    const page = fixture.componentInstance;
    const initialRequests = listRequests.length;

    page.nextPage();
    expect(page.page).toBe(2);
    expect(listRequests[listRequests.length - 1]).toContain('page=2');

    const lastPageRequests = listRequests.length;
    page.nextPage();
    expect(page.page).toBe(2);
    expect(listRequests).toHaveLength(lastPageRequests);

    page.previousPage();
    expect(page.page).toBe(1);
    expect(listRequests[listRequests.length - 1]).toContain('page=1');

    const firstPageRequests = listRequests.length;
    page.previousPage();
    expect(page.page).toBe(1);
    expect(listRequests).toHaveLength(firstPageRequests);

    page.page = 2;
    page.statusFilter = 'Approved';
    page.applyFilters();
    expect(page.page).toBe(1);
    expect(listRequests[listRequests.length - 1]).toContain('status=Approved');
    expect(listRequests.length).toBeGreaterThan(initialRequests);
  });
});

describe('M07 goods receipt retry', () => {
  it('uses the same receipt submission after posting fails', async () => {
    const order = { purchaseOrderId: 'po-1', number: 'PO-1', lines: [
      { purchaseOrderLineId: 'line-1', orderedQuantity: 2, receivedQuantity: 0, unitCode: 'MT' },
    ] };
    const draftPath = '/m07/purchase-orders/po-1/goods-receipts';
    const postPath = '/m07/goods-receipts/grn-1/post';
    const api = {
      get: vi.fn((path: string) => of(path === '/m07/purchase-orders/po-1' ? order :
        path.startsWith('/m07/purchase-orders?') ? { rows: [], total: 0 } : [])),
      post: vi.fn()
        .mockReturnValueOnce(of({ goodsReceiptId: 'grn-1', status: 'Draft', version: 1 }))
        .mockReturnValueOnce(throwError(() => new Error('Post interrupted')))
        .mockReturnValueOnce(of({ goodsReceiptId: 'grn-1', status: 'Posted', version: 2, duplicate: true })),
    };
    await TestBed.configureTestingModule({
      imports: [M07Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const page = TestBed.createComponent(M07Page).componentInstance;
    page.openReceipt(order);
    page.createReceipt();
    expect(page.receiptDraftSaved()).toBe(true);
    expect(api.post).toHaveBeenNthCalledWith(2, postPath, { version: 1 });
    const submission = api.post.mock.calls[0][1]['idempotencyKey'];
    expect(submission).toBeTruthy();
    page.createReceipt();
    expect(api.post).toHaveBeenNthCalledWith(3, draftPath, expect.objectContaining({ idempotencyKey: submission }));
    expect(api.post).toHaveBeenCalledTimes(3);
    expect(page.notice()).toContain('Goods receipt posted');
  });
});
