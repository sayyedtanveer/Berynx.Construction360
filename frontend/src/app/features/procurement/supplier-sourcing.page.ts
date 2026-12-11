import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { ApiClient } from '../../core/api/api-client.service';
import { SupplierSourcingComponent } from './supplier-sourcing.component';

interface ProductOption { productId: string; name: string; code: string; baseUnitCode: string }
interface SupplierOption { partyId: string; legalName: string; tradeName?: string }

@Component({
  imports: [SupplierSourcingComponent],
  template: `
    <main class="workspace workroom">
      <h1>{{ comparison ? 'Supplier comparison' : 'Supplier sourcing' }}</h1>
      @if (notice()) { <p role="alert">{{ notice() }}</p> }
      <app-supplier-sourcing [products]="products()" [suppliers]="suppliers()"
        [canCompare]="comparison" [comparisonOnly]="comparison" [canManage]="canManage()" />
    </main>
  `,
})
export class SupplierSourcingPage {
  private readonly api = inject(ApiClient);
  readonly comparison = inject(ActivatedRoute).snapshot.data['comparison'] === true;
  readonly products = signal<ProductOption[]>([]);
  readonly suppliers = signal<SupplierOption[]>([]);
  readonly notice = signal('');
  readonly canManage = signal(false);

  constructor() {
    const lookupFailure = () => this.notice.set('Some master options are unavailable. Check your master-data permissions.');
    this.api.get<ProductOption[]>('/m03/products?includeInactive=false').subscribe({
      next: rows => this.products.set(rows), error: lookupFailure,
    });
    this.api.get<SupplierOption[]>('/m03/parties?role=Supplier').subscribe({
      next: rows => this.suppliers.set(rows), error: lookupFailure,
    });
    if (!this.comparison) {
      this.api.get<{ permissions: string[] }>('/m02/context').subscribe({
        next: ({ permissions }) => this.canManage.set(permissions.includes('m07.supplier_sourcing.manage')),
      });
    }
  }
}
