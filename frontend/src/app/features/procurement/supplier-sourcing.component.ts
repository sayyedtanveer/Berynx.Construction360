import { CommonModule } from '@angular/common';
import { Component, computed, inject, input, OnInit, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { ApiClient } from '../../core/api/api-client.service';
import { SearchSelectComponent } from '../../shared/ui/search-select.component';

export interface SupplierOffer {
  offerId: string;
  branchId: string;
  supplierPartyId: string;
  supplierName: string;
  productId: string;
  productName: string;
  plantId: string | null;
  plantName: string | null;
  purchaseUnitCode: string;
  rate: number;
  normalizedBaseRate: number | null;
  effectiveFrom: string;
  effectiveTo: string | null;
  minimumQuantity: number;
  leadTimeDays: number | null;
  paymentTerms: string | null;
  freight: number | null;
  discount: number | null;
  loading: number | null;
  unloading: number | null;
  pumping: number | null;
  otherCharges: number | null;
  tax: number | null;
  recoverableTax: number | null;
  serviceArea: string | null;
  availability: string | null;
  preferred: boolean;
  active: boolean;
  version: number;
  status: string;
  landedCost: number | null;
  effectiveUnitCost: number | null;
  canEdit: boolean;
}

interface Product { productId: string; name: string; code: string; baseUnitCode: string }
interface Supplier { partyId: string; legalName: string; tradeName?: string }
type OfferDraft = Partial<SupplierOffer>;
interface PurchaseHistoryRow { invoiceId: string; invoiceDate: string; unit: string; rate: number }
interface WorkbookChange { rowNumber: number; action: string; supplier: string; productCode: string; plant: string; purchaseUnitCode: string; rate: number; effectiveFrom: string }
interface WorkbookPreview { rows: number; previewToken: string; changes: WorkbookChange[] }
interface WorkbookError { rowNumber: number; message: string }
type OfferSort = 'landedCost' | 'normalizedBaseRate' | 'leadTimeDays' | 'supplierName' | 'plantName' | 'paymentTerms' | 'status' | 'preferred';
const costs = [
  ['discount', 'Discount'], ['freight', 'Freight'], ['loading', 'Loading'], ['unloading', 'Unloading'],
  ['pumping', 'Pumping'], ['otherCharges', 'Other charges'], ['tax', 'Tax'], ['recoverableTax', 'Recoverable tax'],
] as const;

@Component({
  selector: 'app-supplier-sourcing',
  imports: [CommonModule, FormsModule, SearchSelectComponent],
  templateUrl: './supplier-sourcing.component.html',
  styleUrl: './supplier-sourcing.component.scss',
})
export class SupplierSourcingComponent implements OnInit {
  private readonly api = inject(ApiClient);
  readonly products = input.required<readonly Product[]>();
  readonly suppliers = input.required<readonly Supplier[]>();
  readonly initialBranch = input('');
  readonly initialProduct = input('');
  readonly initialQuantity = input<number | null>(null);
  readonly initialDate = input('');
  readonly siteId = input('');
  readonly salesOrderLineId = input('');
  readonly contextual = input(false);
  readonly canManage = input(false);
  readonly canCompare = input(true);
  readonly comparisonOnly = input(false);
  readonly selected = output<SupplierOffer>();
  readonly branches = signal<{ id: string; name: string }[]>([]);
  readonly plants = signal<{ plantId: string; name: string; supplierPartyId?: string }[]>([]);
  readonly offers = signal<SupplierOffer[]>([]);
  readonly sortBy = signal<OfferSort>('landedCost');
  readonly sortedOffers = computed(() => {
    const field = this.sortBy();
    return this.offers().slice().sort((left, right) => {
      const a = left[field], b = right[field];
      const order = a == null ? Number(b != null) : b == null ? -1 :
        typeof a === 'number' && typeof b === 'number' ? a - b :
        typeof a === 'boolean' && typeof b === 'boolean' ? Number(b) - Number(a) : String(a).localeCompare(String(b));
      return order || left.supplierName.localeCompare(right.supplierName) || left.offerId.localeCompare(right.offerId);
    });
  });
  readonly busy = signal(false);
  readonly error = signal('');
  readonly notice = signal('');
  readonly workbookBusy = signal(false);
  readonly workbookHistory = signal<{batchId: string; created: number; updated: number; confirmedAt: string}[] | null>(null);
  readonly workbookErrors = signal<WorkbookError[]>([]);
  readonly workbookPreview = signal<WorkbookPreview | null>(null);
  workbookFile: File | null = null;

  loadWorkbookHistory(): void {
    if (!this.branchId) return;
    const branch = this.branchId;
    this.workbookHistory.set(null);
    this.api.get<NonNullable<ReturnType<typeof this.workbookHistory>>>(
      '/m07/supplier-offers/import/history?' + new URLSearchParams({ branchId: branch })).subscribe({
      next: rows => { if (this.branchId === branch) this.workbookHistory.set(rows); },
      error: () => this.error.set('Supplier offer import history could not be loaded.'),
    });
  }
  private previewedBranch = '';
  readonly purchaseHistory = signal<Record<string, PurchaseHistoryRow[]>>({});
  readonly productOptions = computed(() => this.products().map(row => ({ value: row.productId, label: row.code + ' · ' + row.name })));
  readonly supplierOptions = computed(() => this.suppliers().map(row => ({ value: row.partyId, label: row.tradeName || row.legalName })));
  readonly branchOptions = computed(() => this.branches().map(row => ({ value: row.id, label: row.name })));
  readonly costs = costs;
  branchId = '';
  productId = '';
  supplierId = '';
  quantity: number | null = null;
  deliveryDate = '';
  draft: OfferDraft | null = null;

  ngOnInit(): void {
    this.branchId = this.initialBranch();
    this.productId = this.initialProduct();
    this.quantity = this.initialQuantity();
    this.deliveryDate = this.initialDate();
    if (!this.contextual()) {
      this.api.get<{branches: {id: string; name: string}[]}>('/m07/supplier-offers/branches' +
        (this.comparisonOnly() ? '?comparison=true' : '')).subscribe({
        next: result => this.branches.set(result.branches),
        error: () => this.error.set('Branch lookup is unavailable.'),
      });
    }
    if (this.canManage()) this.api.get<ReturnType<typeof this.plants>>('/m03/plants').subscribe({
      next: result => this.plants.set(result),
      error: () => this.error.set('Plant lookup is unavailable.'),
    });
    if (this.contextual()) this.load();
  }

  get lowest(): number | null {
    const comparable = this.offers().filter(row => this.eligible(row) && row.landedCost != null);
    return comparable.length ? Math.min(...comparable.map(row => row.landedCost!)) : null;
  }

  get lowestBaseRate(): number | null {
    const rates = this.offers().filter(row => this.eligible(row) && row.normalizedBaseRate != null);
    return rates.length ? Math.min(...rates.map(row => row.normalizedBaseRate!)) : null;
  }

  isLowestRate(offer: SupplierOffer): boolean {
    return !!this.productId && this.eligible(offer) && offer.normalizedBaseRate != null && offer.normalizedBaseRate === this.lowestBaseRate;
  }

  eligible(row: SupplierOffer): boolean { return row.status?.toLowerCase() === 'eligible'; }

  selectable(row: SupplierOffer): boolean {
    return this.contextual() && this.eligible(row) && row.normalizedBaseRate != null;
  }

  load(): void {
    if (!this.branchId || this.busy()) return;
    this.error.set('');
    this.offers.set([]);
    this.purchaseHistory.set({});
    const params = new URLSearchParams({ branchId: this.branchId });
    if (this.productId) params.set('productId', this.productId);
    if (this.supplierId) params.set('supplierPartyId', this.supplierId);
    if (this.comparisonOnly()) params.set('comparison', 'true');
    if (this.canCompare() && this.quantity) params.set('quantity', String(this.quantity));
    if (this.deliveryDate) params.set('deliveryDate', this.deliveryDate);
    if (this.siteId()) params.set('siteId', this.siteId());
    if (this.salesOrderLineId()) params.set('salesOrderLineId', this.salesOrderLineId());
    this.busy.set(true);
    this.api.get<SupplierOffer[]>('/m07/supplier-offers?' + params).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: rows => this.offers.set(rows),
      error: failure => this.error.set(failure?.error?.detail ?? 'Supplier offers could not be loaded. Check branch and cost access.'),
    });
  }

  loadHistory(offer: SupplierOffer): void {
    const params = new URLSearchParams({ branchId: offer.branchId, supplierPartyId: offer.supplierPartyId, productId: offer.productId });
    this.api.get<PurchaseHistoryRow[]>('/m07/supplier-offers/purchase-history?' + params).subscribe({
      next: rows => this.purchaseHistory.update(history => ({ ...history, [offer.offerId]: rows })),
      error: () => this.error.set('Posted purchase history could not be loaded.'),
    });
  }

  changeWorkbook(file: File | null): void {
    this.workbookFile = file;
    this.workbookPreview.set(null);
    this.workbookErrors.set([]);
  }

  downloadWorkbook(includeExisting: boolean): void {
    if (!this.branchId || this.workbookBusy()) return;
    const query = new URLSearchParams({ branchId: this.branchId, includeExisting: String(includeExisting) });
    this.workbookBusy.set(true);
    this.api.getBlob('/m07/supplier-offers/workbook?' + query).pipe(finalize(() => this.workbookBusy.set(false))).subscribe({
      next: blob => {
        const url = URL.createObjectURL(blob);
        const download = document.createElement('a');
        download.href = url;
        download.download = includeExisting ? 'supplier-offers.xlsx' : 'supplier-offer-template.xlsx';
        download.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
      },
      error: failure => this.error.set(failure?.error?.detail ?? 'The workbook could not be downloaded.'),
    });
  }

  canConfirmWorkbook(): boolean {
    return !!this.workbookPreview()?.previewToken && this.previewedBranch === this.branchId && !!this.workbookFile;
  }

  importWorkbook(confirm: boolean): void {
    if (!this.branchId || !this.workbookFile || this.workbookBusy() || (confirm && !this.canConfirmWorkbook())) return;
    const branch = this.branchId;
    const query = new URLSearchParams({ branchId: branch });
    if (confirm) query.set('previewToken', this.workbookPreview()!.previewToken);
    this.workbookPreview.set(null);
    this.workbookErrors.set([]);
    this.error.set('');
    this.notice.set('');
    const body = new FormData();
    body.append('file', this.workbookFile);
    this.workbookBusy.set(true);
    const request = '/m07/supplier-offers/import/' + (confirm ? 'confirm?' : 'preview?') + query;
    this.api.post<WorkbookPreview | { created: number; updated: number }, FormData>(request, body)
      .pipe(finalize(() => this.workbookBusy.set(false))).subscribe({
        next: result => {
          if ('previewToken' in result) {
            this.previewedBranch = branch;
            this.workbookPreview.set(result);
          } else {
            this.notice.set(`Workbook applied. ${result.created} created and ${result.updated} updated.`);
            this.load();
          }
        },
        error: failure => {
          const rows = failure?.error?.errors;
          if (Array.isArray(rows)) this.workbookErrors.set(rows);
          else this.error.set(failure?.error?.detail ?? 'The workbook could not be processed. Preview again.');
        },
      });
  }

  edit(row?: SupplierOffer): void {
    this.error.set('');
    this.notice.set('');
    this.draft = row ? { ...row } : {
      branchId: this.branchId, productId: this.productId, supplierPartyId: this.supplierId,
      active: true, preferred: false, minimumQuantity: 0, effectiveFrom: this.deliveryDate,
      purchaseUnitCode: this.products().find(product => product.productId === this.productId)?.baseUnitCode,
    };
  }

  save(): void {
    const draft = this.draft;
    if (!draft || this.busy()) return;
    const body = { ...draft, effectiveTo: draft.effectiveTo || null, plantId: draft.plantId || null };
    const result = draft.offerId
      ? this.api.put<SupplierOffer, OfferDraft>('/m07/supplier-offers/' + draft.offerId, body)
      : this.api.post<SupplierOffer, OfferDraft>('/m07/supplier-offers', body);
    this.busy.set(true);
    this.error.set('');
    result.subscribe({
      next: () => {
        this.busy.set(false);
        this.draft = null;
        this.notice.set('Supplier offer saved.');
        this.load();
      },
      error: failure => {
        this.busy.set(false);
        this.error.set(failure?.error?.detail ?? 'The supplier offer could not be saved.');
      },
    });
  }
}
