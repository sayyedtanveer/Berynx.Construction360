import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { M11Page } from './m11.page';

describe('M11Page', () => {
  it('reuses the frozen refund intent and request key after an unconfirmed response', async () => {
    await TestBed.configureTestingModule({
      imports: [M11Page],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    const fixture = TestBed.createComponent(M11Page);
    const http = TestBed.inject(HttpTestingController);
    const row = { receiptId: 'receipt-1', number: 'RC-1', receiptDate: '2026-05-10',
      status: 'Posted', version: 3, advanceAmount: 70, advanceRefundedAmount: 10 };
    fixture.detectChanges();
    http.expectOne('/api/v1/m11/receipts').flush([row]);

    const page = fixture.componentInstance;
    const dom = fixture.nativeElement as HTMLElement;
    page.refundAdvance(row);
    Object.assign(page.refundDraft!, { amount: 30, refundMethod: 'Cash', reason: '  Customer request  ' });
    fixture.detectChanges();
    page.submitRefund();
    page.submitRefund();
    const path = '/api/v1/m11/receipts/receipt-1/refund-advance';
    const initial = http.expectOne(path);
    expect(initial.request.body).toEqual({
      amount: 30, refundMethod: 'Cash', reason: 'Customer request', refundDate: page.refundBusinessDate,
      idempotencyKey: expect.any(String), version: 3,
    });
    initial.error(new ProgressEvent('error'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(dom.querySelector('dialog')?.textContent).toContain('Retry same refund');
    expect(dom.querySelector<HTMLInputElement>('[name="refundAmount"]')?.disabled).toBe(true);
    page.submitRefund();
    const retry = http.expectOne(path);
    expect(retry.request.body).toEqual(initial.request.body);
    retry.flush({ voucherNumber: 'PV-1', idempotent: true });
    http.expectOne('/api/v1/m11/receipts').flush([]);
    fixture.detectChanges();
    expect(dom.querySelector('dialog')).toBeNull();
    expect(page.notice()).toContain('Refund was already posted as voucher PV-1');
    http.verify();
  });

  it('retains the submitted terms while approval is pending and displays the resulting voucher', async () => {
    const api = { get: vi.fn(() => of({items: []})), post: vi.fn()
      .mockReturnValueOnce(of({approvalId: 'approval-1'}))
      .mockReturnValueOnce(of({writeOffVoucherId: 'voucher-1'})) };
    await TestBed.configureTestingModule({imports: [M11Page],
      providers: [provideRouter([]), {provide: ApiClient, useValue: api}]}).compileComponents();
    const page = TestBed.createComponent(M11Page).componentInstance;
    page.openSettlement({receiptId: 'receipt-1', branchId: 'branch-1', customerPartyId: 'customer-1', version: 3}, 'write-off');
    Object.assign(page.settlement!, {invoiceId: 'invoice-1', amount: 5, reason: 'Approved loss'});
    page.submitSettlement();
    expect(page.notice()).toContain('approval-1');
    page.submitSettlement();
    expect(api.post.mock.calls[0]).toEqual(api.post.mock.calls[1]);
    expect(page.settlement).toBeNull();
    expect(page.notice()).toContain('voucher-1');
  });

  it('shows receipt drafts and the M12 posting boundary', async () => {
    const rows = [{ receiptId: 'r-1', version: 3, receiptDate: '2026-05-10', status: 'Draft', customerPartyId: 'c-1', paymentMethod: 'Bank transfer', amount: 40, allocatedAmount: 30, advanceAmount: 10 }];
    const api = { get: vi.fn(() => of(rows)), post: vi.fn(() => of({ number: 'RC-1' })) };
    await TestBed.configureTestingModule({
      imports: [M11Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M11Page);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(api.get).toHaveBeenCalledWith('/m11/receipts');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('post to Accounting');
    expect((fixture.nativeElement as HTMLElement).querySelector('a[href="/m11/receipts/r-1"]')?.textContent).toContain('Receipt draft');
    const postButton = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button')).find(button => button.textContent?.trim() === 'Post');
    expect(postButton).toBeTruthy();
    postButton?.click();
    await fixture.whenStable();
    expect(api.post).toHaveBeenCalledWith('/m11/receipts/r-1/post', { version: 3, reason: 'Posted after receipt evidence review' });
  });

  it('loads tenant-scoped customer and branch choices and requests invoices for the selected branch', async () => {
    const api = {
      get: vi.fn((path: string) => of(path === '/m11/receipts'
        ? []
        : path === '/m11/receipt-options'
          ? {
              customers: [{ partyId: 'customer-1', legalName: 'North Build', tradeName: 'North Build', gstin: '27ABCDE1234F1Z5' }],
              branches: [{ id: 'branch-1', name: 'Pune', gstin: '27ABCDE1234F1Z5' }],
            }
          : { items: [] })),
      post: vi.fn(() => of({})),
    };
    await TestBed.configureTestingModule({
      imports: [M11Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M11Page);
    fixture.detectChanges();
    await fixture.whenStable();

    const page = fixture.componentInstance;
    page.openDraft();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(api.get).toHaveBeenCalledWith('/m11/receipt-options');
    expect(page.customers()[0].partyId).toBe('customer-1');
    expect(page.branches()[0].id).toBe('branch-1');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('North Build');
    page.form.customerPartyId = 'customer-1';
    page.loadOpenInvoices();
    expect(api.get).toHaveBeenLastCalledWith('/m11/customers/customer-1/open-invoices?branchId=branch-1');
  });

  it('submits a receipt draft using the M11 request contract and reloads the receipt list', async () => {
    await TestBed.configureTestingModule({
      imports: [M11Page],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(M11Page);
    fixture.detectChanges();
    http.expectOne('/api/v1/m11/receipts').flush([]);

    const page = fixture.componentInstance;
    page.openDraft();
    http.expectOne('/api/v1/m11/receipt-options').flush({
      customers: [{ partyId: 'customer-1', legalName: 'North Build', tradeName: 'North Build' }],
      branches: [{ id: 'branch-1', name: 'Pune' }],
    });
    page.form = {
      customerPartyId: 'customer-1',
      branchId: 'branch-1',
      receiptDate: '2026-05-14',
      paymentMethod: 'Bank transfer',
      referenceNumber: 'UTR-123',
      amount: 100,
      tdsAmount: 5,
      bankCharges: 1,
      notes: 'May receipt',
    };
    page.allocations = { 'invoice-1': 60 };
    page.saveDraft();

    const create = http.expectOne('/api/v1/m11/receipts/drafts');
    expect(create.request.method).toBe('POST');
    expect(create.request.body).toEqual({
      customerPartyId: 'customer-1',
      branchId: 'branch-1',
      receiptDate: '2026-05-14',
      paymentMethod: 'Bank transfer',
      referenceNumber: 'UTR-123',
      amount: 100,
      tdsAmount: 5,
      bankCharges: 1,
      notes: 'May receipt',
      allocations: [{ invoiceId: 'invoice-1', amount: 60 }],
      idempotencyKey: page.idempotencyKey,
    });
    create.flush({ receiptId: 'receipt-1', advanceAmount: 40 });
    http.expectOne('/api/v1/m11/receipts').flush([
      { receiptId: 'receipt-1', status: 'Draft', amount: 100 },
    ]);

    expect(page.items()).toEqual([{ receiptId: 'receipt-1', status: 'Draft', amount: 100 }]);
    expect(page.notice()).toContain('Advance 40');
    http.verify();
  });

  it('supports receipt cancellation, cheque lifecycle, credit/debit notes, and customer statements', async () => {
    await TestBed.configureTestingModule({
      imports: [M11Page],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(M11Page);
    fixture.detectChanges();
    http.expectOne('/api/v1/m11/receipts').flush([]);

    const page = fixture.componentInstance;
    vi.spyOn(window, 'prompt').mockReturnValue('Entered in error');
    page.cancelReceipt({ receiptId: 'r-1', version: 2 });
    const cancelReq = http.expectOne('/api/v1/m11/receipts/r-1/cancel');
    expect(cancelReq.request.method).toBe('POST');
    cancelReq.flush({ status: 'Cancelled' });
    http.expectOne('/api/v1/m11/receipts').flush([]);

    page.chequeAction({ receiptId: 'r-2', version: 1 }, 'Deposit');
    const depReq = http.expectOne('/api/v1/m11/receipts/r-2/cheque-action');
    expect(depReq.request.body.action).toBe('Deposit');
    depReq.flush({ chequeStatus: 'Deposited' });
    http.expectOne('/api/v1/m11/receipts').flush([]);

    page.openNoteDrawer();
    http.expectOne('/api/v1/m11/receipt-options').flush({ customers: [], branches: [] });
    page.noteForm = {
      noteType: 'CreditNote', customerPartyId: 'c-1', branchId: 'b-1', invoiceId: 'inv-1',
      noteDate: '2026-06-15', reasonCategory: 'RateDifference', reason: 'Price correction',
      taxableAmount: 100, taxPercent: 18, taxTreatmentOverride: 'CGST+SGST',
    };
    page.saveNoteDraft();
    const noteCreate = http.expectOne('/api/v1/m11/notes/drafts');
    expect(noteCreate.request.method).toBe('POST');
    noteCreate.flush({ noteId: 'n-1' });
    http.expectOne('/api/v1/m11/notes').flush([{ noteId: 'n-1', status: 'Draft' }]);

    page.loadStatementOptions();
    http.expectOne('/api/v1/m11/customer-statement-options').flush({
      customers: [{ partyId: 'c-1', name: 'Customer' }],
      branches: [{ id: 'branch-1', name: 'Pune' }],
    });
    page.stmtFilter = { customerPartyId: 'c-1', branchId: 'branch-1', from: '2026-04-01', to: '2026-06-30' };
    page.loadStatement();
    page.loadStatement();
    const stmtReq = http.expectOne('/api/v1/m11/customers/c-1/statement?branchId=branch-1&from=2026-04-01&to=2026-06-30');
    stmtReq.flush({ customerId: 'c-1', openingBalance: 200, totalDebit: 100, totalCredit: 40,
      closingBalance: 260, entries: [], ageingAsOf: '2026-12-10', ageing: [] });
    expect(page.statement()?.openingBalance).toBe(200);
    expect(page.statement()?.closingBalance).toBe(260);
    http.verify();
  });
});
