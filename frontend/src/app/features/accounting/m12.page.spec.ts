import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { M12Page } from './m12.page';

describe('M12Page', () => {
  it('requests a voucher XML for the exact dates and reports a failed download', async () => {
    await TestBed.configureTestingModule({
      imports: [M12Page], providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    const fixture = TestBed.createComponent(M12Page);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne('/api/v1/m12/trial-balance').flush({ balances: [] });

    const page = fixture.componentInstance;
    page.stmtFilter = { from: '2026-12-10', to: '2026-12-01' };
    page.exportTallyVouchers();
    http.expectNone(request => request.url.includes('tally-export'));

    page.stmtFilter = { from: '2026-12-01', to: '2026-12-10' };
    page.exportTallyVouchers();
    page.exportTallyVouchers();
    expect(page.exportingVouchers()).toBe(true);
    const request = http.expectOne('/api/v1/m12/statements/tally-export?from=2026-12-01&to=2026-12-10');
    expect(request.request.responseType).toBe('blob');
    request.flush(new Blob(), { status: 403, statusText: 'Forbidden' });
    expect(page.exportingVouchers()).toBe(false);
    expect(page.error()).toContain('accounting access');
    http.verify();
  });

  it('opens the exact linked voucher and shows its authorized reversal reference', async () => {
    const api = {
      get: vi.fn((path: string) => of(path === '/m12/vouchers/voucher-1'
        ? { voucher: { number: 'JV-001', sourceModule: 'M07', voucherType: 'Purchase' }, lines: [],
          reversedBy: { voucherId: 'voucher-2', number: 'JV-002', voucherDate: '2026-12-10' } }
        : { items: [] })),
    };
    await TestBed.configureTestingModule({
      imports: [M12Page],
      providers: [provideRouter([]), { provide: ApiClient, useValue: api },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ voucherId: 'voucher-1' }) } } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M12Page);
    fixture.detectChanges();
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    expect(api.get).toHaveBeenCalledWith('/m12/vouchers/voucher-1');
    expect(api.get).not.toHaveBeenCalledWith('/m12/trial-balance');
    expect(root.querySelector('dialog h2')?.textContent).toBe('JV-001');
    expect(root.querySelector('a[href="/m12/accounting/vouchers/voucher-2"]')?.textContent).toBe('JV-002');
  });

  it('loads the real trial-balance endpoint and empty state', async () => {
    const api = { get: vi.fn(() => of({ balances: [], items: [] })), post: vi.fn(() => of({})) };
    await TestBed.configureTestingModule({
      imports: [M12Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M12Page);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(api.get).toHaveBeenCalledWith('/m12/trial-balance');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No posted voucher balances');
  });

  it('uses the API-provided trial-balance totals instead of floating-point re-aggregation', async () => {
    const trialBalance = {
      balances: [
        { ledgerCode: '1000', debit: 0.1, credit: 0 },
        { ledgerCode: '2000', debit: 0.2, credit: 0.3 },
      ],
      totalDebit: 0.3,
      totalCredit: 0.3,
    };
    const api = {
      get: vi.fn(() => of(trialBalance)),
      post: vi.fn(() => of({})),
    };
    await TestBed.configureTestingModule({
      imports: [M12Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M12Page);
    fixture.detectChanges();
    await fixture.whenStable();

    const page = fixture.componentInstance;
    expect(page.totalDebit()).toBe(0.3);
    expect(page.totalCredit()).toBe(0.3);
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('0.30');
  });
  it('saves a tenant ledger account using the current chart version', async () => {
    const api = { get: vi.fn(() => of({ balances: [], items: [], version: 7, branches: [], accounts: [], codes: [] })), post: vi.fn(() => of({})) };
    await TestBed.configureTestingModule({
      imports: [M12Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M12Page);
    fixture.detectChanges();
    await fixture.whenStable();
    const page = fixture.componentInstance;
    page.loadAccounts();
    await fixture.whenStable();
    page.ledgerForm = { code: 'project-cost', name: 'Project costs', group: 'Expenses' };
    page.createAccount();
    expect(api.post).toHaveBeenCalledWith('/m12/accounts', {
      code: 'project-cost', name: 'Project costs', group: 'Expenses', version: 7,
    });
  });

  it('uses active chart-of-accounts entries for manual voucher lines', async () => {
    const api = {
      get: vi.fn((path: string) => of(path === '/m12/accounts'
        ? { version: 2, items: [
            { code: 'cash', name: 'Cash', isActive: true },
            { code: 'old-ledger', name: 'Inactive ledger', isActive: false },
          ] }
        : { balances: [], totalDebit: 0, totalCredit: 0 })),
      post: vi.fn(() => of({})),
    };
    await TestBed.configureTestingModule({
      imports: [M12Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M12Page);
    fixture.detectChanges();
    const page = fixture.componentInstance;
    page.openJournal();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(api.get).toHaveBeenCalledWith('/m12/accounts');
    expect(page.activeAccounts().map(account => account.code)).toEqual(['cash']);
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Cash');
    expect((fixture.nativeElement as HTMLElement).textContent).not.toContain('Inactive ledger');
  });

  it('posts a manual voucher with branch dimensions and refreshes accounting views', async () => {
    await TestBed.configureTestingModule({
      imports: [M12Page],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(M12Page);
    fixture.detectChanges();
    http.expectOne('/api/v1/m12/trial-balance').flush({
      balances: [], totalDebit: 0, totalCredit: 0,
    });

    const page = fixture.componentInstance;
    page.openJournal();
    http.expectOne('/api/v1/m12/accounts').flush({
      version: 5, items: [{ code: 'cash', name: 'Cash', isActive: true }],
    });
    page.form = {
      voucherType: 'Journal',
      branchId: 'branch-1',
      voucherDate: '2026-05-14',
      narration: 'Opening adjustment',
    };
    page.lines = [
      { ledgerCode: 'cash', partyId: '', debit: 10, credit: 0, narration: 'Debit' },
      { ledgerCode: 'revenue', partyId: '', debit: 0, credit: 10, narration: 'Credit' },
    ];
    page.postJournal();

    const post = http.expectOne('/api/v1/m12/vouchers/manual');
    expect(post.request.method).toBe('POST');
    expect(post.request.body).toEqual({
      voucherType: 'Journal',
      branchId: 'branch-1',
      voucherDate: '2026-05-14',
      narration: 'Opening adjustment',
      idempotencyKey: expect.any(String),
      lines: [
        {
          ledgerCode: 'cash', partyId: null, debit: 10, credit: 0, narration: 'Debit',
          branchId: 'branch-1', siteId: null, salesOrderId: null, tripId: null,
        },
        {
          ledgerCode: 'revenue', partyId: null, debit: 0, credit: 10, narration: 'Credit',
          branchId: 'branch-1', siteId: null, salesOrderId: null, tripId: null,
        },
      ],
    });
    post.flush({ number: 'JV-001' });
    http.expectOne('/api/v1/m12/trial-balance').flush({
      balances: [], totalDebit: 10, totalCredit: 10,
    });
    http.expectOne('/api/v1/m12/vouchers').flush({ items: [{ number: 'JV-001' }] });

    expect(page.notice()).toBe('Voucher JV-001 posted.');
    expect(page.totalDebit()).toBe(10);
    expect(page.vouchers()).toEqual([{ number: 'JV-001' }]);
    http.verify();
  });

  it('loads voucher detail, reverses manual vouchers, and queries ledger, statements, and periods', async () => {
    await TestBed.configureTestingModule({
      imports: [M12Page],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(M12Page);
    fixture.detectChanges();
    http.expectOne('/api/v1/m12/trial-balance').flush({ balances: [], totalDebit: 0, totalCredit: 0 });

    const page = fixture.componentInstance;
    page.openVoucherDetail('v-1');
    http.expectOne('/api/v1/m12/vouchers/v-1').flush({
      voucher: { voucherId: 'v-1', number: 'JV-001', sourceModule: 'Manual' },
      lines: [], events: [], reversedBy: null,
    });
    vi.spyOn(window, 'prompt').mockReturnValue('Correction');
    page.reverseVoucher({ voucherId: 'v-1' });
    const rev = http.expectOne('/api/v1/m12/vouchers/v-1/reverse');
    expect(rev.request.method).toBe('POST');
    rev.flush({ number: 'JV-002' });
    http.expectOne('/api/v1/m12/vouchers/v-1').flush({ voucher: { voucherId: 'v-1', number: 'JV-001' }, lines: [], events: [] });
    http.expectOne('/api/v1/m12/vouchers').flush({ items: [] });
    http.expectOne('/api/v1/m12/trial-balance').flush({ balances: [], totalDebit: 0, totalCredit: 0 });

    page.ledgerFilter = { ledgerCode: 'cash', from: '2026-04-01', to: '2026-06-30' };
    page.loadLedgerBook();
    http.expectOne('/api/v1/m12/ledger?ledgerCode=cash&from=2026-04-01&to=2026-06-30')
      .flush({ openingBalance: 0, closingBalance: 100, entries: [] });
    expect(page.ledgerBook()?.closingBalance).toBe(100);

    page.stmtFilter = { from: '2026-04-01', to: '2026-06-30' };
    page.loadStatements();
    http.expectOne('/api/v1/m12/statements?from=2026-04-01&to=2026-06-30')
      .flush({ profitAndLoss: { totalIncome: 100, totalExpenses: 40, netProfit: 60 }, balanceSheet: { totalAssets: 200, totalLiabilitiesAndEquity: 200 } });
    expect(page.statements()?.profitAndLoss.netProfit).toBe(60);

    page.periodForm = { periodStart: '2026-04-01', reason: 'Month closed' };
    page.lockPeriod();
    const lockReq = http.expectOne('/api/v1/m12/periods/lock');
    expect(lockReq.request.body.isLocked).toBe(true);
    lockReq.flush({ isLocked: true });
    http.expectOne('/api/v1/m12/periods').flush([{ periodStart: '2026-04-01', periodEnd: '2026-04-30', isLocked: true }]);
    http.verify();
  });
});
