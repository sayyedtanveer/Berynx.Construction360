import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { GoodsReceiptRecordPage } from './goods-receipt-record.page';

describe('Goods receipt record', () => {
  it('opens the exact receipt and retains its direct-site evidence and recorded status', async () => {
    await TestBed.configureTestingModule({
      imports: [GoodsReceiptRecordPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ goodsReceiptId: 'grn-1' }) } } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(GoodsReceiptRecordPage);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/v1/m07/goods-receipts/grn-1').flush({ receipt: {
      number: 'GRN-001', receiptDate: '2026-12-10', status: 'Posted', purchaseOrderId: 'po-1',
      directSiteTripId: 'trip-1', supplierDeliveryReference: 'Supplier-DC-01',
    } });
    http.expectOne('/api/v1/m02/context').flush({ permissions: [] });
    fixture.detectChanges();
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    expect(page.textContent).toContain('GRN-001');
    expect(page.textContent).toContain('Posted');
    expect(page.textContent).toContain('Direct to site');
    expect(page.textContent).toContain('Supplier-DC-01');
    expect(page.querySelector('a')).toBeNull();
    http.verify();
  });
});
