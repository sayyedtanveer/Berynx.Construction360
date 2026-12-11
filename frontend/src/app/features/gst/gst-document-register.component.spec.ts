import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { GstDocumentRegisterComponent } from './gst-document-register.component';

describe('GST document register', () => {
  const row = {
    invoiceId: 'invoice-1', number: 'INV-1', invoiceDate: '2026-12-01', customerName: 'Builder',
    invoiceStatus: 'Posted', irnStatus: 'recorded', irn: 'IRN-123', ewayStatus: 'validity-current',
    ewayBillNumber: 'EWB-456', ewayBillValidUntil: '2026-12-31T10:00:00Z',
  };
  const page = { rows: [row], total: 1, page: 1, pageSize: 25, asOf: '2026-12-10T10:00:00Z', canExport: true };

  async function render(api: { get: ReturnType<typeof vi.fn>; getBlob?: ReturnType<typeof vi.fn> }) {
    await TestBed.configureTestingModule({
      imports: [GstDocumentRegisterComponent], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(GstDocumentRegisterComponent);
    fixture.componentRef.setInput('periodStart', '2026-12-01');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('shows recorded source facts and forwards the applied filters to CSV', async () => {
    const api = {
      get: vi.fn(() => of(page)),
      getBlob: vi.fn(() => throwError(() => ({ status: 409 }))),
    };
    const { fixture, element } = await render(api);
    expect(element.textContent).toContain('IRN-123');
    expect(element.textContent).toContain('EWB-456');
    expect(element.querySelector('a[href="/m10/invoices?record=invoice-1"]')).toBeTruthy();

    const ewayFilter = element.querySelector<HTMLSelectElement>('select[name="ewayStatus"]')!;
    ewayFilter.value = 'validity-current';
    ewayFilter.dispatchEvent(new Event('change', { bubbles: true }));
    fixture.detectChanges();
    element.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    fixture.detectChanges();

    expect(api.get).toHaveBeenLastCalledWith(
      '/m13/document-register?periodStart=2026-12-01&ewayStatus=validity-current&page=1', expect.anything());
    const button = [...element.querySelectorAll('button')].find(x => x.textContent?.includes('Download register CSV'))!;
    button.click();
    fixture.detectChanges();
    expect(api.getBlob).toHaveBeenCalledOnce();
    expect(api.getBlob).toHaveBeenCalledWith(
      '/m13/document-register/export.csv?periodStart=2026-12-01&ewayStatus=validity-current', expect.anything());
    expect(element.textContent).toContain('10,000 rows');
  });

  it('retries a failed read and keeps CSV hidden without export scope', async () => {
    const api = { get: vi.fn().mockReturnValueOnce(throwError(() => ({ status: 503 })))
      .mockReturnValue(of({ ...page, rows: [], total: 0, canExport: false })) };
    const { fixture, element } = await render(api);
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('could not load');
    [...element.querySelectorAll('button')].find(x => x.textContent?.includes('Retry register'))!.click();
    fixture.detectChanges();
    expect(api.get).toHaveBeenCalledTimes(2);
    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(element.textContent).toContain('No invoices match');
    expect(element.textContent).not.toContain('Download register CSV');
  });

  it('cancels a previous month read when the input changes', async () => {
    const pending = new Subject<unknown>();
    const api = { get: vi.fn().mockReturnValueOnce(pending)
      .mockReturnValue(of({ ...page, rows: [], total: 0 })) };
    const { fixture, element } = await render(api);
    fixture.componentRef.setInput('periodStart', '2026-11-01');
    fixture.detectChanges();
    pending.next(page);
    fixture.detectChanges();
    expect(api.get).toHaveBeenLastCalledWith('/m13/document-register?periodStart=2026-11-01&page=1', expect.anything());
    expect(element.textContent).toContain('No invoices match');
    expect(element.textContent).not.toContain('IRN-123');
  });
});
