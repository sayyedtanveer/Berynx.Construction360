import { TestBed } from '@angular/core/testing';
import { NgForm } from '@angular/forms';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { SupplierInvoiceComponent } from './supplier-invoice.component';

describe('SupplierInvoiceComponent', () => {
  it('shows matching only for permitted users and posts exact decimal inputs from selected lines', async () => {
    const api = {
      get: vi.fn(() => of([
        { goodsReceiptLineId: 'available', receiptNumber: 'GRN-1', productNameSnapshot: 'Steel',
          unitCode: 'MT', orderedQuantity: 4, receivedQuantity: 3, acceptedQuantity: 2,
          availableQuantity: 2, rate: 1250.125, gstPercent: 18 },
        { goodsReceiptLineId: 'consumed', availableQuantity: 0 },
      ])),
      post: vi.fn(() => of({ status: 'Pending approval', number: 'Draft' })),
    };
    await TestBed.configureTestingModule({
      imports: [SupplierInvoiceComponent], providers: [{ provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(SupplierInvoiceComponent);
    fixture.componentRef.setInput('purchaseOrderId', 'poi');
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.textContent).not.toContain('Match supplier invoice');
    fixture.componentRef.setInput('canPost', true);
    fixture.detectChanges();
    expect(host.textContent).toContain('Match supplier invoice');

    const component = fixture.componentInstance;
    component.loadMatches();
    const rows = component.entries()!;
    expect(rows.map(x => x.source.goodsReceiptLineId)).toEqual(['available']);
    component.submit({ invalid: false } as NgForm, rows);
    expect(api.post).not.toHaveBeenCalled();
    Object.assign(rows[0], { selected: true, quantity: '1.125', rate: '1250.1250', itcEligible: false });
    component.documentNumber = 'BILL-8';
    component.total = '1659.53';
    component.forwardChargeConfirmed = true;
    component.submit({ invalid: false } as NgForm, rows);

    expect(api.post).toHaveBeenCalledWith('/m07/purchase-orders/poi/supplier-invoices', expect.objectContaining({
      supplierInvoiceNumber: 'BILL-8', documentTotal: '1659.53', forwardChargeConfirmed: true,
      lines: [expect.objectContaining({ goodsReceiptLineId: 'available', quantity: '1.125', rate: '1250.1250', itcEligible: false })],
    }));
    expect(component.message()).toContain('Waiting for M02 variance approval');
  });
});
