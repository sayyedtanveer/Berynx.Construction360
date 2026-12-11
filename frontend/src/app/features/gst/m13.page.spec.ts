import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { M13Page } from './m13.page';

describe('M13Page', () => {
  it('loads workspace based on the selected month', async () => {
    const api = { get: vi.fn(() => of({
      invoices: [], lines: [], exceptions: [], readinessPercent: 100,
      postedInvoiceCharges: [{ description: 'Delivery', sacCode: '9965', taxPercent: 18, voucherId: 'voucher-2',
        reversalOfVoucherId: 'old', taxableAmount: -25, igstAmount: -4.5 }],
      outwardMovements: [{ kind: 'CreditNote', documentId: 'credit-1', documentNumber: 'CN-01',
        invoiceId: 'inv-1', invoiceNumber: 'INV-01', voucherId: 'voucher-1', voucherNumber: 'JV-01', voucherDate: '2026-12-01',
        taxable: -100, cgst: -9, sgst: -9, outputTax: -18 }, { kind: 'Invoice', documentId: 'inv-2', documentNumber: 'INV-02',
        voucherId: 'voucher-2', voucherNumber: 'JV-02', reversalOfVoucherId: 'old', voucherDate: '2026-12-02', taxable: -200, igst: -36, outputTax: -36 }],
      itc: { eligible: -18, ineligible: 0, sources: [
        { supplierInvoiceNumber: 'SUP-01', isReversal: true, bookedEligibleTax: -18, bookedIneligibleTax: 0 },
      ] },
    })), post: vi.fn(() => of({})) };
    await TestBed.configureTestingModule({
      imports: [M13Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M13Page);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(api.get).toHaveBeenCalledWith(expect.stringMatching('/m13/workspace\\?periodStart=\\d{4}-\\d{2}-01'), expect.anything());
    const text = (fixture.nativeElement as HTMLElement).textContent;
    expect(text).toContain('Confirm return figures and file in the GST portal');
    expect(text).toContain('Pending reconciliation');
    expect(text).toContain('SUP-01');
    expect(text).toContain('Reversal');
    expect(text).toContain('-₹18.00');
    expect(text).toContain('Credit note · CN-01');
    expect(text).toContain('Invoice reversal · INV-02');
    expect(text).toContain('-₹36.00');
    expect(text).toContain('CGST -₹9.00');
    expect(text).toContain('SAC 9965');
    expect(text).toContain('IGST -₹4.50');
    expect((fixture.nativeElement as HTMLElement).querySelector('a[href="/m11/notes/credit-1"]')).not.toBeNull();
    expect((fixture.nativeElement as HTMLElement).querySelector('a[href="/m12/accounting/vouchers/voucher-2"]')?.textContent)
      .toContain('JV-02');
  });

  it('clears pending period context and keeps the booked export bound to the displayed month', async () => {
    const old = new Subject<unknown>();
    const current = { invoices: [], lines: [], exceptions: [
      { invoiceId: 'invoice-1', code: 'Missing HSN', severity: 'Error' },
    ], itc: { canExport: true, sources: [] } };
    const api = {
      get: vi.fn().mockReturnValueOnce(old).mockReturnValue(of(current)),
      getBlob: vi.fn(() => throwError(() => ({ status: 409 }))),
    };
    await TestBed.configureTestingModule({
      imports: [M13Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M13Page);
    fixture.detectChanges();
    fixture.componentInstance.month = '2026-11';
    fixture.componentInstance.changePeriod();
    old.next({ invoices: [{ number: 'STALE' }] });
    fixture.detectChanges();
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    expect(page.textContent).not.toContain('STALE');
    expect(page.querySelector('a[href="/m10/invoices?record=invoice-1"]')?.textContent).toContain('Open invoice');
    const exportButton = [...page.querySelectorAll('button')].find(button => button.textContent?.includes('Download booked register CSV'))!;
    exportButton.click();
    fixture.detectChanges();
    expect(api.getBlob).toHaveBeenCalledOnce();
    expect(api.getBlob).toHaveBeenCalledWith('/m13/purchase-tax/export.csv?periodStart=2026-11-01', expect.anything());
    expect(page.textContent).toContain('10,000 rows');
  });
});
