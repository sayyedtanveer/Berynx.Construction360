import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiClient } from '../../core/api/api-client.service';

interface ProductOption {
  productId: string;
  code: string;
  name: string;
  baseUnitCode: string;
}

interface ContactOption {
  contactId: string;
  name: string;
  role?: string;
}

interface CatalogueItem {
  catalogueItemId: string;
  productId: string;
  code: string;
  name: string;
  baseUnitCode: string;
  description: string;
  imageReference: string;
  keySpecs: string;
  indicativePrice: number | null;
  isPublished: boolean;
  updatedAt: string;
}

interface CatalogueRequest {
  productId: string;
  description: string;
  imageReference: string;
  keySpecs: string;
  indicativePrice: number | null;
  isPublished: boolean;
}

interface ConsentRecord {
  consentId: string;
  contactId: string;
  channel: string;
  isOptedIn: boolean;
  capturedAt: string;
  source: string;
  wording: string;
  optedOutAt: string | null;
  optOutSource: string;
}

interface ConsentRequest {
  contactId: string;
  channel: string;
  isOptedIn: boolean;
  source: string;
  wording: string;
}

@Component({
  selector: 'app-m17-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <main class="workspace workroom">
      <header class="page-head">
        <div>

          <h1>Promotion & catalogue</h1>
          <p class="intro">Manage published product information and auditable customer marketing consent.</p>
        </div>
        <button type="button" class="secondary" (click)="reload()" [disabled]="loading">Refresh</button>
      </header>

      <p class="notice error" role="alert" *ngIf="error">{{ error }}</p>
      <p class="notice success" role="status" *ngIf="success">{{ success }}</p>

      <nav class="tabs crystal-tabs" aria-label="Promotion workspace">
        <button type="button" [attr.aria-pressed]="activeTab === 'catalogue'" (click)="selectTab('catalogue')">Catalogue</button>
        <button *ngIf="canViewConsent" type="button" [attr.aria-pressed]="activeTab === 'consents'" (click)="selectTab('consents')">Consent records</button>
      </nav>

      <section *ngIf="activeTab === 'catalogue'" aria-labelledby="catalogue-heading">
        <div class="section-head">
          <div><p class="eyebrow">TENANT CATALOGUE</p><h2 id="catalogue-heading">Product entries</h2></div>
          <span class="count">{{ publishedCount }} published · {{ catalogue.length }} total</span>
        </div>

        <form *ngIf="canManageCatalogue" class="editor" (ngSubmit)="saveCatalogue()">
          <h3>{{ editingCatalogue ? 'Update catalogue entry' : 'Add product to catalogue' }}</h3>
          <label>Product
            <select name="productId" [(ngModel)]="catalogueDraft.productId" required>
              <option value="">Select an active product</option>
              <option *ngFor="let product of products" [value]="product.productId">{{ product.code }} · {{ product.name }} ({{ product.baseUnitCode }})</option>
            </select>
          </label>
          <label>Description
            <textarea name="description" [(ngModel)]="catalogueDraft.description" maxlength="2000" rows="2"></textarea>
          </label>
          <div class="fields">
            <label>Image reference
              <input name="imageReference" [(ngModel)]="catalogueDraft.imageReference" maxlength="500" autocomplete="off">
            </label>
            <label>Key specifications
              <input name="keySpecs" [(ngModel)]="catalogueDraft.keySpecs" maxlength="2000" autocomplete="off">
            </label>
            <label>Indicative price
              <input name="indicativePrice" type="number" min="0" step="0.01" [(ngModel)]="catalogueDraft.indicativePrice">
            </label>
          </div>
          <label class="check"><input name="isPublished" type="checkbox" [(ngModel)]="catalogueDraft.isPublished"> Publish in the tenant's public catalogue</label>
          <div class="actions">
            <button type="submit" [disabled]="saving || !catalogueDraft.productId">{{ saving ? 'Saving…' : 'Save entry' }}</button>
            <button type="button" class="secondary" (click)="resetCatalogue()" [disabled]="saving">Clear form</button>
          </div>
          <p class="hint">Indicative prices are informational; commercial offers and accepted quotations remain the source of truth.</p>
        </form>

        <div class="table-tools">
          <label class="search">Search catalogue
            <input name="catalogueSearch" [(ngModel)]="catalogueSearch" placeholder="Product or description">
          </label>
        </div>
        <p *ngIf="loadingCatalogue" class="muted" role="status">Loading catalogue…</p>
        <div class="table-wrap crystal-table-region" tabindex="0" role="region" aria-label="Results table" *ngIf="!loadingCatalogue">
          <table>
            <thead><tr><th scope="col">Product</th><th scope="col">Description</th><th scope="col">Indicative price</th><th scope="col">Publication</th><th scope="col">Last updated</th><th scope="col">Action</th></tr></thead>
            <tbody>
              <tr *ngFor="let item of filteredCatalogue">
                <td><strong>{{ item.name }}</strong><small>{{ item.code }} · {{ item.baseUnitCode }}</small></td>
                <td>{{ item.description || '—' }}<small *ngIf="item.keySpecs">{{ item.keySpecs }}</small></td>
                <td class="numeric">{{ item.indicativePrice === null ? '—' : (item.indicativePrice | number:'1.2-2') }}</td>
                <td><span class="status" [class.published]="item.isPublished">{{ item.isPublished ? 'Published' : 'Draft' }}</span></td>
                <td>{{ item.updatedAt | date:'medium' }}</td>
                <td><button *ngIf="canManageCatalogue" type="button" class="text-button" (click)="editCatalogue(item)">Edit</button></td>
              </tr>
              <tr *ngIf="filteredCatalogue.length === 0"><td colspan="6" class="empty">{{ catalogue.length ? 'No catalogue entries match this search.' : 'No catalogue entries yet. Add an active product above.' }}</td></tr>
            </tbody>
          </table>
        </div>
      </section>

      <section *ngIf="activeTab === 'consents'" aria-labelledby="consents-heading">
        <div class="section-head">
          <div><p class="eyebrow">AUDITABLE CONTACT PREFERENCES</p><h2 id="consents-heading">Marketing consent</h2></div>
        </div>
        <form *ngIf="canManageConsent" class="editor consent-editor" (ngSubmit)="saveConsent()">
          <h3>Record consent or opt-out</h3>
          <div class="fields">
            <label>Contact
              <select name="contactId" [(ngModel)]="consentDraft.contactId" required>
                <option value="">Select a contact</option>
                <option *ngFor="let contact of contacts" [value]="contact.contactId">{{ contact.name }}{{ contact.role ? ' · ' + contact.role : '' }}</option>
              </select>
            </label>
            <label>Channel
              <select name="channel" [(ngModel)]="consentDraft.channel" required>
                <option value="email">Email</option><option value="sms">SMS</option><option value="whatsapp">WhatsApp</option>
              </select>
            </label>
            <label>Preference
              <select name="isOptedIn" [(ngModel)]="consentDraft.isOptedIn">
                <option [ngValue]="true">Opted in</option><option [ngValue]="false">Opted out</option>
              </select>
            </label>
            <label>Capture source
              <input name="source" [(ngModel)]="consentDraft.source" maxlength="120" required>
            </label>
          </div>
          <label>Exact wording shown to the contact
            <textarea name="wording" [(ngModel)]="consentDraft.wording" maxlength="1000" rows="2" required></textarea>
          </label>
          <button type="submit" [disabled]="savingConsent || !consentDraft.contactId || !consentDraft.source.trim() || !consentDraft.wording.trim()">{{ savingConsent ? 'Saving…' : 'Save consent record' }}</button>
        </form>
        <div class="table-tools">
          <label class="search">Search consent records
            <input name="consentSearch" [(ngModel)]="consentSearch" placeholder="Contact or channel">
          </label>
          <button type="button" class="secondary" (click)="loadConsents()" [disabled]="loadingConsents">Refresh records</button>
        </div>
        <p *ngIf="loadingConsents" class="muted" role="status">Loading consent records…</p>
        <div class="table-wrap crystal-table-region" tabindex="0" role="region" aria-label="Results table" *ngIf="!loadingConsents">
          <table>
            <thead><tr><th scope="col">Contact</th><th scope="col">Channel</th><th scope="col">Preference</th><th scope="col">Captured</th><th scope="col">Source and wording</th></tr></thead>
            <tbody>
              <tr *ngFor="let record of filteredConsents">
                <td>{{ contactName(record.contactId) }}</td><td>{{ record.channel }}</td>
                <td><span class="status" [class.published]="record.isOptedIn">{{ record.isOptedIn ? 'Opted in' : 'Opted out' }}</span></td>
                <td>{{ record.capturedAt | date:'medium' }}</td><td>{{ record.source }}<small>{{ record.wording }}</small></td>
              </tr>
              <tr *ngIf="filteredConsents.length === 0"><td colspan="5" class="empty">{{ consents.length ? 'No consent records match this search.' : 'No consent records are available.' }}</td></tr>
            </tbody>
          </table>
        </div>
      </section>
    </main>
  `,
  styles: [`
    :host{display:block;color:var(--text-primary)}.workspace{}.page-head,.section-head,.table-tools,.actions{display:flex;align-items:center;justify-content:space-between;gap:var(--space-4)}.page-head{margin-bottom:var(--space-6)}.eyebrow{font-size:var(--font-size-xs);letter-spacing:.12em;font-weight:700;color:var(--brand);margin:0 0 var(--space-2)}h1{font-size:var(--font-page-title);margin:0;color:var(--text-primary)}h2{font-size:22px;margin:0;color:var(--text-primary)}h3{font-size:var(--font-card-title);color:var(--text-primary);margin:0 0 var(--space-3)}.intro,.hint,.muted{color:var(--text-secondary)}.intro{margin:var(--space-2) 0 0}.tabs button,.secondary{background:var(--surface-raised);border:1px solid var(--border-default);color:var(--text-primary);border-radius:var(--radius-md);padding:var(--space-2) var(--space-3)}.section-head{margin:var(--space-4) 0}.count{font-size:var(--font-size-sm);color:var(--text-primary)}.editor{background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-lg);padding:var(--space-5);margin:var(--space-4) 0 var(--space-6);display:grid;gap:var(--space-3);box-shadow:var(--shadow-md)}.fields{display:grid;grid-template-columns:repeat(auto-fit,minmax(190px,1fr));gap:var(--space-3)}label{display:grid;gap:var(--space-2);font-size:var(--font-size-sm);font-weight:600;color:var(--text-primary)}input,select,textarea{font:inherit;border:1px solid var(--control-border);border-radius:var(--radius-md);padding:var(--space-2) var(--space-3);color:var(--text-primary);background:var(--surface-raised);min-width:0}textarea{resize:vertical}.check{display:flex;align-items:center;gap:var(--space-2)}.check input{min-width:auto}.actions{justify-content:flex-start}.actions button,form>button[type=submit],.page-head>button:not(.secondary){background:var(--surface-hover);color:var(--text-primary);border:0;border-radius:var(--radius-md);padding:var(--space-3) var(--space-4);font-weight:700}.actions button:disabled,form>button:disabled,.page-head button:disabled{opacity:.55;cursor:not-allowed}.hint{font-size:var(--font-size-xs);margin:0}.table-tools{margin:var(--space-3) 0}.search{display:flex;align-items:center;gap:var(--space-3)}.search input{min-width:min(100%, 8rem)}.table-wrap{overflow:auto;border:1px solid var(--border-default);border-radius:var(--radius-lg);background:var(--surface-raised)}table{border-collapse:collapse;width:100%;min-width:760px}th,td{text-align:left;padding:var(--space-3) var(--space-3);border-bottom:1px solid var(--border-default);vertical-align:top}th{font-size:var(--font-size-xs);text-transform:uppercase;letter-spacing:.06em;color:var(--text-secondary);background:var(--surface-hover)}td{font-size:var(--font-size-sm)}td small{display:block;color:var(--text-secondary);margin-top:var(--space-1);max-width:380px;overflow-wrap:anywhere}.status{display:inline-block;border-radius:var(--radius-full);background:var(--surface-hover);color:var(--text-primary);padding:var(--space-1) var(--space-2);font-size:var(--font-size-xs)}.status.published{background:var(--success-light);color:var(--success)}.text-button{border:0;background:transparent;color:var(--text-primary);font-weight:700;cursor:pointer}.empty{text-align:center;padding:var(--space-8);color:var(--text-secondary)}.notice{border-radius:var(--radius-md);padding:var(--space-3) var(--space-3);margin:var(--space-3) 0}.error{background:var(--danger-light);color:var(--danger)}.success{background:var(--success-light);color:var(--success)}@media(max-width:680px){.workspace{padding-top:20px}.page-head{align-items:flex-start}.page-head h1{font-size:var(--font-size-3xl)}.table-tools{align-items:flex-start;flex-direction:column}.search{align-items:flex-start;flex-direction:column;width:100%}.search input{width:100%;min-width:0}.editor{padding:var(--space-4)}}
  `],
})
export class M17Page implements OnInit {
  private readonly api = inject(ApiClient);

  products: ProductOption[] = [];
  contacts: ContactOption[] = [];
  catalogue: CatalogueItem[] = [];
  consents: ConsentRecord[] = [];
  activeTab: 'catalogue' | 'consents' = 'catalogue';
  loading = false;
  loadingCatalogue = false;
  loadingConsents = false;
  saving = false;
  savingConsent = false;
  error = '';
  success = '';
  catalogueSearch = '';
  consentSearch = '';
  editingCatalogue = false;
  catalogueDraft: CatalogueRequest = this.emptyCatalogue();
  consentDraft: ConsentRequest = this.emptyConsent();

  canManageCatalogue = false;
  canViewConsent = false;
  canManageConsent = false;

  ngOnInit(): void {
    this.reload();
  }

  get publishedCount(): number {
    return this.catalogue.filter((item) => item.isPublished).length;
  }

  get filteredCatalogue(): CatalogueItem[] {
    const term = this.catalogueSearch.trim().toLowerCase();
    if (!term) return this.catalogue;
    return this.catalogue.filter((item) =>
      `${item.code} ${item.name} ${item.description} ${item.keySpecs}`.toLowerCase().includes(term),
    );
  }

  get filteredConsents(): ConsentRecord[] {
    const term = this.consentSearch.trim().toLowerCase();
    if (!term) return this.consents;
    return this.consents.filter((record) =>
      `${this.contactName(record.contactId)} ${record.channel} ${record.source} ${record.wording}`
        .toLowerCase()
        .includes(term),
    );
  }

  reload(): void {
    this.error = '';
    this.loading = true;
    this.api.get<{ permissions: string[] }>('/m02/context').subscribe({
      next: ({permissions}) => {
        this.canManageCatalogue = permissions.includes('m17.catalogue.manage');
        this.canViewConsent = permissions.includes('m17.consent.view');
        this.canManageConsent = this.canViewConsent && permissions.includes('m17.consent.manage');
        if (!this.canViewConsent) this.activeTab = 'catalogue';
        this.loadCatalogue(() => { this.loading = false; });
        if (this.canManageCatalogue)
          this.api.get<ProductOption[]>('/m03/products?includeInactive=false').subscribe({
            next: rows => { this.products = rows; },
            error: () => { this.error = 'Products could not be loaded. Check master-data access and try again.'; },
          });
        if (this.canViewConsent && permissions.includes('masters.view'))
          this.api.get<ContactOption[]>('/m03/contacts').subscribe({
            next: rows => { this.contacts = rows; },
            error: () => { this.error = 'Contact names could not be loaded.'; },
          });
      },
      error: () => { this.loading = false; this.error = 'Promotion access could not be loaded.'; },
    });
  }

  selectTab(tab: 'catalogue' | 'consents'): void {
    this.activeTab = tab;
    this.success = '';
    if (tab === 'consents' && this.consents.length === 0) this.loadConsents();
  }

  loadConsents(): void {
    this.error = '';
    this.loadingConsents = true;
    this.api.get<ConsentRecord[]>('/m17/consents').subscribe({
      next: (rows) => { this.consents = rows; this.loadingConsents = false; },
      error: () => { this.error = 'Consent records could not be loaded. The signed-in user needs M17 consent-view permission.'; this.loadingConsents = false; },
    });
  }

  editCatalogue(item: CatalogueItem): void {
    this.editingCatalogue = true;
    this.catalogueDraft = {
      productId: item.productId,
      description: item.description,
      imageReference: item.imageReference,
      keySpecs: item.keySpecs,
      indicativePrice: item.indicativePrice,
      isPublished: item.isPublished,
    };
    this.success = '';
  }

  resetCatalogue(): void {
    this.catalogueDraft = this.emptyCatalogue();
    this.editingCatalogue = false;
  }

  saveCatalogue(): void {
    if (!this.canManageCatalogue || !this.catalogueDraft.productId || this.saving) return;
    this.error = '';
    this.success = '';
    this.saving = true;
    const request = { ...this.catalogueDraft };
    this.api.post<unknown, CatalogueRequest>('/m17/catalogue', request).subscribe({
      next: () => {
        this.saving = false;
        this.success = this.editingCatalogue ? 'Catalogue entry updated.' : 'Catalogue entry saved.';
        this.resetCatalogue();
        this.loadCatalogue();
      },
      error: () => {
        this.saving = false;
        this.error = 'Catalogue entry was not saved. Check M17 permission, product status, and module entitlement.';
      },
    });
  }

  saveConsent(): void {
    if (!this.canManageConsent || !this.consentDraft.contactId || !this.consentDraft.source.trim() || !this.consentDraft.wording.trim() || this.savingConsent) return;
    this.error = '';
    this.success = '';
    this.savingConsent = true;
    const request = { ...this.consentDraft, source: this.consentDraft.source.trim(), wording: this.consentDraft.wording.trim() };
    this.api.post<unknown, ConsentRequest>('/m17/consents', request).subscribe({
      next: () => {
        this.savingConsent = false;
        this.success = 'Consent record saved.';
        this.consentDraft = this.emptyConsent();
        this.loadConsents();
      },
      error: () => {
        this.savingConsent = false;
        this.error = 'Consent was not saved. Check the contact, exact wording, M17 permission, and module entitlement.';
      },
    });
  }

  contactName(contactId: string): string {
    return this.contacts.find((contact) => contact.contactId === contactId)?.name ?? contactId;
  }

  private loadCatalogue(done?: () => void): void {
    this.loadingCatalogue = true;
    this.api.get<CatalogueItem[]>('/m17/catalogue').subscribe({
      next: (rows) => { this.catalogue = rows; this.loadingCatalogue = false; done?.(); },
      error: () => { this.error = this.error || 'Catalogue could not be loaded. Check M17 catalogue permission and module entitlement.'; this.loadingCatalogue = false; done?.(); },
    });
  }

  private emptyCatalogue(): CatalogueRequest {
    return { productId: '', description: '', imageReference: '', keySpecs: '', indicativePrice: null, isPublished: false };
  }

  private emptyConsent(): ConsentRequest {
    return { contactId: '', channel: 'email', isOptedIn: true, source: '', wording: '' };
  }
}
