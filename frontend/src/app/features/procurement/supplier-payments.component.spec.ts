import { TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { SupplierPaymentsComponent } from './supplier-payments.component';

describe('Supplier payments', () => {
  it('previews withholding, waits for verification, and protects an in-flight payment from repeat submission', async () => {
    const pending = new Subject<unknown>();
    const api = {
      get: vi.fn(() => of({ branches: [{ id: 'branch-1', name: 'Branch 1' }], suppliers: [{ partyId: 'supplier-1', name: 'Supplier 1' }] })),
      post: vi.fn((path: string) => path.endsWith('/preview')
        ? of({ tdsAmount: 30, netBankAmount: 1470, category: 'Fixture', authorizationReference: 'Test approval' }) : pending),
    };
    await TestBed.configureTestingModule({ imports: [SupplierPaymentsComponent], providers: [{ provide: ApiClient, useValue: api }] }).compileComponents();
    const fixture = TestBed.createComponent(SupplierPaymentsComponent);
    fixture.componentRef.setInput('canPost', true);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    const field = async (name: string, value: string) => {
      const control = root.querySelector<HTMLInputElement | HTMLSelectElement>(`[name="${name}"]`)!;
      control.value = value;
      control.dispatchEvent(new Event(control.tagName === 'SELECT' ? 'change' : 'input', { bubbles: true }));
      fixture.detectChanges();
      await fixture.whenStable();
    };
    await field('supplier', 'supplier-1');
    await field('branch', 'branch-1');
    await field('date', '2026-12-08');
    await field('reference', 'QA-bank-ref');
    await field('gross', '1500');
    expect(fixture.componentInstance['draft']).toMatchObject({
      supplierPartyId: 'supplier-1', branchId: 'branch-1', paymentDate: '2026-12-08', reference: 'QA-bank-ref', grossAmount: 1500,
    });
    fixture.detectChanges();
    const preview = [...root.querySelectorAll('button')].find(button => button.textContent?.trim() === 'Review withholding')!;
    expect(preview.disabled).toBe(false);
    preview.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.textContent).toContain('₹1,470.00');
    expect(root.querySelector<HTMLButtonElement>('button[type="submit"]')?.disabled).toBe(true);
    const simpleMode = root.querySelector<HTMLButtonElement>('app-guided-workflow button')!;
    simpleMode.click();
    fixture.detectChanges();
    expect(root.textContent).toContain('Verify the payment reference and net amount.');
    expect(root.querySelector<HTMLInputElement>('[name="reference"]')?.value).toBe('QA-bank-ref');
    expect(root.querySelector<HTMLButtonElement>('button[type="submit"]')?.disabled).toBe(true);
    simpleMode.click();
    fixture.detectChanges();

    await fixture.whenStable();
    root.querySelector<HTMLInputElement>('[name="confirmed"]')!.click();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(root.querySelector<HTMLInputElement>('[name="confirmed"]')?.checked).toBe(true);
    await field('reference', 'QA-bank-ref-verified');
    fixture.detectChanges();
    await fixture.whenStable();
    expect(root.querySelector<HTMLInputElement>('[name="confirmed"]')?.checked).toBe(false);
    expect(root.querySelector<HTMLButtonElement>('button[type="submit"]')?.disabled).toBe(true);
    root.querySelector<HTMLInputElement>('[name="confirmed"]')!.click();
    fixture.detectChanges();
    const form = root.querySelector('form')!;
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    expect(api.post).toHaveBeenCalledTimes(2);
    expect(api.post).toHaveBeenLastCalledWith('/m07/supplier-payments', expect.objectContaining({
      supplierPartyId: 'supplier-1', branchId: 'branch-1', grossAmount: 1500, expectedNetAmount: 1470,
      reference: 'QA-bank-ref-verified', confirmedPaid: true, allocations: [],
    }));
    pending.next({ number: 'SV-TEST-001' });
    pending.complete();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.textContent).toContain('Payment SV-TEST-001 recorded.');
  });
});
