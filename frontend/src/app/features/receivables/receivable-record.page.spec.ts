import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { ReceivableRecordPage } from './receivable-record.page';

describe('Receivables document', () => {
  async function open(params: Record<string, string>) {
    const paramMap = new BehaviorSubject(convertToParamMap(params));
    await TestBed.configureTestingModule({
      imports: [ReceivableRecordPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { paramMap } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(ReceivableRecordPage);
    fixture.detectChanges();
    return { fixture, page: fixture.nativeElement as HTMLElement, paramMap, http: TestBed.inject(HttpTestingController) };
  }

  it('opens the exact receipt and removes the previous financial details when navigation is denied', async () => {
    const { fixture, page, paramMap, http } = await open({ receiptId: 'r-1' });
    http.expectOne('/api/v1/m11/receipts/r-1').flush({
      number: 'RC-001', receiptDate: '2026-12-10', status: 'Cancelled', paymentMethod: 'Bank transfer',
      chequeStatus: null, amount: 500, allocatedAmount: 450, advanceAmount: 50, advanceRefundedAmount: 5,
      cancellationReason: 'Duplicate receipt',
    });
    fixture.detectChanges();
    expect(page.querySelector('h2')?.textContent).toContain('RC-001');
    expect(page.querySelector('.chip')?.textContent).toContain('Cancelled');
    expect(page.textContent).toContain('Duplicate receipt');
    expect(page.textContent).toContain('Advance refunded');

    paramMap.next(convertToParamMap({ receiptId: 'r-2' }));
    fixture.detectChanges();
    expect(page.textContent).not.toContain('RC-001');
    http.expectOne('/api/v1/m11/receipts/r-2').flush(null, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    expect(page.querySelector('[role="alert"]')?.textContent).toContain('This record is unavailable.');
    expect(page.querySelector('dl')).toBeNull();
    http.verify();
  });

  it('loads only the requested note, retries an unavailable service, and shows recorded taxes and status', async () => {
    const { fixture, page, http } = await open({ noteId: 'n-1' });
    http.expectOne('/api/v1/m11/notes/n-1').flush(null, { status: 503, statusText: 'Service Unavailable' });
    fixture.detectChanges();
    page.querySelector('button')!.click();
    http.expectOne('/api/v1/m11/notes/n-1').flush({
      noteType: 'CreditNote', number: 'CN-001', noteDate: '2026-12-10', status: 'Posted', reason: 'Price correction',
      taxableAmount: 100, cgstAmount: 0, sgstAmount: 0, igstAmount: 18, roundOffAmount: 0, totalAmount: 118,
      cancellationReason: null,
    });
    fixture.detectChanges();
    expect(page.querySelector('h1')?.textContent).toContain('Credit note');
    expect(page.querySelector('.chip')?.textContent).toContain('Posted');
    expect(page.textContent).toContain('IGST');
    expect(page.textContent).toContain('Price correction');
    expect(page.querySelector('[role="alert"]')).toBeNull();
    http.verify();
  });
});
