import { Component, computed, input, model, signal } from '@angular/core';

import { IconComponent } from '../../shared/ui/icon.component';
import { moduleDisplayName, modulePresentation } from '../../core/layout/navigation-catalogue';

export interface CatalogueModule {
  moduleCode: string;
  name: string;
  description?: string;
  category?: string;
  sortOrder?: number;
  isActive: boolean;
  isCore: boolean;
}

@Component({
  selector: 'app-module-access',
  imports: [IconComponent],
  template: `
    <div class="access-grid">
      <div class="catalogue">
        <div class="filters">
          <label>Search modules<input type="search" placeholder="Module name or description" [value]="search()" (input)="search.set($any($event.target).value); page.set(0)" /></label>
          <label>Category<select [value]="category()" (change)="setCategory($any($event.target).value)">
            <option value="">All categories</option>
            @for (item of categoryNames(); track item) { <option [value]="item">{{ item }}</option> }
          </select></label>
          <label>Access<select [value]="mode()" (change)="mode.set($any($event.target).value); page.set(0)">
            <option value="">All modules</option><option value="included">{{ forPlan() ? 'Required' : 'Included' }}</option>
            <option value="optional">Optional</option><option value="selected">Selected</option>
          </select></label>
        </div>
        <ul class="module-list" aria-label="Module catalogue">
          @for (entry of pageRows(); track entry.moduleCode) {
            <li>
              <span class="module-icon"><app-icon [name]="entry.icon" /></span>
              <div class="module-copy">
                <strong>{{ entry.name }}</strong>
                @if (entry.description) { <small>{{ entry.description }}</small> }
              </div>
              @if (entry.included) { <span class="included"><app-icon name="check" />{{ forPlan() ? 'Required' : 'Included' }}</span> }
              @else {
                <label class="toggle">
                  <input type="checkbox" [checked]="selected().includes(entry.moduleCode)"
                    (change)="toggle(entry.moduleCode, $any($event.target).checked)"
                    [attr.aria-label]="(forPlan() ? 'Include in plan: ' : 'Add-on: ') + entry.name" />
                  {{ selected().includes(entry.moduleCode) ? 'Selected' : (forPlan() ? 'Include' : 'Add-on') }}
                </label>
              }
            </li>
          } @empty { <li><p role="status">No modules match these filters.</p></li> }
        </ul>
        @if (filtered().length > pageSize) {
          <div class="pagination">
            <button class="crystal-secondary" type="button" [disabled]="pageIndex() === 0" (click)="page.set(pageIndex() - 1)">Previous</button>
            <span aria-live="polite">Page {{ pageIndex() + 1 }} of {{ pageCount() }}</span>
            <button class="crystal-secondary" type="button" [disabled]="pageIndex() + 1 >= pageCount()" (click)="page.set(pageIndex() + 1)">Next</button>
          </div>
        }
      </div>
      <aside class="crystal-surface">
        <h3>{{ forPlan() ? 'Plan modules' : 'Module access' }}</h3>
        <p aria-live="polite">{{ includedCount() }} {{ forPlan() ? 'required' : 'included' }} · {{ selectedRows().length }} {{ forPlan() ? 'selected' : 'add-ons' }}</p>
        @if (selectedRows().length) {
          <ul [attr.aria-label]="forPlan() ? 'Selected modules' : 'Selected add-ons'">
            @for (entry of selectedRows(); track entry.moduleCode) { <li>{{ entry.name }}</li> }
          </ul>
        } @else { <p>{{ forPlan() ? 'No optional modules selected.' : 'No add-ons selected.' }}</p> }
      </aside>
    </div>
  `,
  styleUrl: './module-access.component.scss',
})
export class ModuleAccessComponent {
  readonly modules = input.required<CatalogueModule[]>();
  readonly included = input<string[]>([]);
  readonly forPlan = input(false);
  readonly selected = model<string[]>([]);
  readonly category = signal('');
  readonly search = signal('');
  readonly mode = signal('');
  readonly page = signal(0);
  readonly pageSize = 12;
  readonly rows = computed(() => {
    const included = new Set(this.included());
    return this.modules().filter(module => module.isActive).map(module => ({
      ...module,
      name: moduleDisplayName(module.moduleCode, module.name),
      category: module.category || modulePresentation[module.moduleCode]?.category || 'Other',
      icon: modulePresentation[module.moduleCode]?.icon ?? 'layers' as const,
      included: module.isCore || included.has(module.moduleCode),
    }));
  });
  readonly includedCount = computed(() => this.rows().filter(row => row.included).length);
  readonly categoryNames = computed(() => [...new Set(this.rows().map(row => row.category))].sort());
  readonly selectedRows = computed(() => {
    const selected = new Set(this.selected());
    return this.rows().filter(row => !row.included && selected.has(row.moduleCode));
  });
  readonly filtered = computed(() => {
    const query = this.search().trim().toLowerCase();
    const category = this.category();
    const mode = this.mode();
    const selected = new Set(this.selected());
    return this.rows().filter(row => (!category || row.category === category)
      && (!query || [row.name, row.description].some(value => value?.toLowerCase().includes(query)))
      && (!mode || (mode === 'included' && row.included)
        || (mode === 'optional' && !row.included)
        || (mode === 'selected' && !row.included && selected.has(row.moduleCode))));
  });
  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.filtered().length / this.pageSize)));
  readonly pageIndex = computed(() => Math.min(this.page(), this.pageCount() - 1));
  readonly pageRows = computed(() => this.filtered().slice(this.pageIndex() * this.pageSize, (this.pageIndex() + 1) * this.pageSize));

  setCategory(category: string): void {
    this.category.set(category);
    this.page.set(0);
  }

  toggle(code: string, checked: boolean): void {
    const selected = new Set(this.selected());
    if (checked) selected.add(code);
    else selected.delete(code);
    this.selected.set([...selected]);
  }
}
