import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { M03CreateInContextDrawerComponent } from '../masters/m03-create-in-context-drawer.component';
import { M05Page } from './m05.page';

describe('M05Page', () => {
  it('creates and selects missing masters without losing the quotation draft', async () => {
    const createdMasters: Record<string, object> = {
      '/m03/parties': { partyId: 'customer-new', legalName: 'New customer', stateCode: '27' },
      '/m03/sites': { siteId: 'site-new', customerPartyId: 'customer-new', name: 'New site', stateCode: '29' },
      '/m03/contacts': { contactId: 'contact-new', partyId: 'customer-new' },
      '/m03/products': { productId: 'product-new', name: 'New product', baseUnitCode: 'BAG' },
    };
    const post = vi.fn((path: string) => of(createdMasters[path]));
    await TestBed.configureTestingModule({
      imports: [M05Page],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { queryParamMap: of(convertToParamMap({})) } },
        { provide: ApiClient, useValue: {
          get: (path: string) => of(path === '/m02/context'
            ? { modules: ['M03'], permissions: ['masters.create'] }
            : path.startsWith('/m05/') ? { rows: [] } : []),
          post,
        } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(M05Page);
    fixture.detectChanges();
    const page = fixture.componentInstance;
    page.openNew();
    page.addLine();
    page.draft.lines[0].quantity = 4;
    page.draft.lines[1].quantity = 8;
    page.draft.internalNotes = 'Retain these notes';
    page.draft.charges = [{ description: 'Transport', amount: 240 }];
    const draft = page.draft;

    const openMaster = (name: string): M03CreateInContextDrawerComponent => {
      fixture.detectChanges();
      const button = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
        .find(item => (item.getAttribute('aria-label') ?? item.textContent?.trim()) === name);
      expect(button).toBeDefined();
      button!.click();
      fixture.detectChanges();
      return fixture.debugElement.query(By.directive(M03CreateInContextDrawerComponent)).componentInstance;
    };
    const cancel = openMaster('New customer');
    cancel.close();
    const customer = openMaster('New customer');
    customer.values = { legalName: 'New customer' };
    customer.save();
    const site = openMaster('New site');
    site.values = { name: 'New site' };
    site.save();
    const contact = openMaster('New contact');
    contact.values = { name: 'New contact' };
    contact.save();
    const product = openMaster('New product for line 2');
    product.values = { name: 'New product' };
    product.save();
    fixture.detectChanges();

    expect(post).toHaveBeenCalledTimes(4);
    expect(post).toHaveBeenCalledWith('/m03/sites', expect.objectContaining({ customerPartyId: 'customer-new' }));
    expect(post).toHaveBeenCalledWith('/m03/contacts', expect.objectContaining({ partyId: 'customer-new' }));
    expect(page.draft).toBe(draft);
    expect(page.draft).toMatchObject({
      customerPartyId: 'customer-new', siteId: 'site-new', contactId: 'contact-new', placeOfSupplyStateCode: '29',
      internalNotes: 'Retain these notes', charges: [{ description: 'Transport', amount: 240 }],
      lines: [{ productId: '', quantity: 4 }, { productId: 'product-new', unitCode: 'BAG', quantity: 8 }],
    });
    expect(page.creating()).toBe(true);
    expect(page.customerContacts()).toContainEqual(expect.objectContaining({ name: 'New contact' }));
    expect(fixture.debugElement.query(By.directive(M03CreateInContextDrawerComponent))).toBeNull();
  }, 15000);

  it('loads quotations and reuses M03 customer/product masters', async () => {
    const api = {
      get: vi.fn((path: string) => of(path.startsWith('/m05/quotations')
        ? { rows: [{ quotationId: 'quote-1', number: 'QT-2026-000001', status: 'Approved' }] }
        : [])),
      post: vi.fn(() => of({})),
      getText: vi.fn(() => of('')),
    };
    await TestBed.configureTestingModule({
      imports: [M05Page],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { queryParamMap: of(convertToParamMap({})) } },
        { provide: ApiClient, useValue: api },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(M05Page);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(api.get).toHaveBeenCalledWith(expect.stringContaining('/m05/quotations'));
    expect(api.get).toHaveBeenCalledWith('/m03/parties?role=Customer');
    expect(api.get).toHaveBeenCalledWith('/m03/products?includeInactive=false');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('QT-2026-000001');
  });

  it('creates a quotation using server-resolved price and tax inputs', async () => {
    const api = {
      get: vi.fn(() => of({ rows: [] })),
      post: vi.fn(() => of({ quotationId: 'quote-2' })),
      getText: vi.fn(() => of('')),
    };
    await TestBed.configureTestingModule({
      imports: [M05Page],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { queryParamMap: of(convertToParamMap({})) } },
        { provide: ApiClient, useValue: api },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(M05Page);
    fixture.detectChanges();
    await fixture.whenStable();
    const page = fixture.componentInstance;
    page.draft = {
      customerPartyId: 'customer-1', siteId: '', contactId: '', branchId: '',
      productId: 'product-1', quantity: 5, unitCode: 'BAG', discountPercent: 0,
      priceBasis: 'ExPlant', validUntil: '2026-12-10', paymentTermId: '',
      placeOfSupplyStateCode: '27', deliveryTerms: 'Deliver to site',
      termsAndConditions: 'Valid until date shown', internalNotes: '',
      charges: [],
    };

    page.save();

    expect(api.post).toHaveBeenCalledWith('/m05/quotations', expect.objectContaining({
      customerPartyId: 'customer-1',
      lines: [expect.objectContaining({ productId: 'product-1', rate: null, quantity: 5 })],
      idempotencyKey: expect.any(String),
    }));
  });

  it('submits multiple lines and configured charges', async () => {
    const api = {
      get: vi.fn(() => of({ rows: [] })),
      post: vi.fn(() => of({ quotationId: 'quote-multiple' })),
      getText: vi.fn(() => of('')),
    };
    await TestBed.configureTestingModule({
      imports: [M05Page],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { queryParamMap: of(convertToParamMap({})) } },
        { provide: ApiClient, useValue: api },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(M05Page);
    fixture.detectChanges();
    await fixture.whenStable();
    const page = fixture.componentInstance;
    page.draft = {
      customerPartyId: 'customer-1', siteId: '', contactId: '', branchId: '',
      lines: [
        { productId: 'product-1', quantity: 5, unitCode: 'BAG', discountPercent: 0 },
        { productId: 'product-2', quantity: 2, unitCode: 'MT', discountPercent: 1 },
      ],
      charges: [{ chargeTypeId: 'charge-1', description: 'Transport', amount: 250 }],
      priceBasis: 'Delivered', validUntil: '2026-12-10', paymentTermId: '',
      placeOfSupplyStateCode: '27', deliveryTerms: 'Deliver to site',
      termsAndConditions: 'Valid until date shown', internalNotes: '',
    };

    page.save();

    expect(api.post).toHaveBeenCalledWith('/m05/quotations', expect.objectContaining({
      lines: [
        expect.objectContaining({ productId: 'product-1', quantity: 5, rate: null }),
        expect.objectContaining({ productId: 'product-2', quantity: 2, rate: null }),
      ],
      charges: [expect.objectContaining({ chargeTypeId: 'charge-1', amount: 250 })],
    }));
  });
});
