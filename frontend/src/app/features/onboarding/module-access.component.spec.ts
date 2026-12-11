import { TestBed } from '@angular/core/testing';
import { ModuleAccessComponent } from './module-access.component';

describe('ModuleAccessComponent', () => {
  it('keeps add-ons selected across pages and filters in a 100-module catalogue', () => {
    const fixture = TestBed.createComponent(ModuleAccessComponent);
    const modules = Array.from({ length: 100 }, (_, index) => ({
      moduleCode: 'TEST-' + index, name: 'Test module ' + index,
      category: index < 50 ? 'Sales' : 'Delivery', isActive: true, isCore: index === 0,
    }));
    fixture.componentRef.setInput('modules', modules);
    fixture.componentRef.setInput('included', ['TEST-1']);
    fixture.detectChanges();

    const picker = fixture.componentInstance;
    expect(picker.pageCount()).toBe(9);
    expect(picker.includedCount()).toBe(2);
    picker.toggle('TEST-2', true);
    picker.page.set(6);
    picker.toggle(picker.pageRows()[0].moduleCode, true);
    picker.setCategory('Delivery');
    expect(picker.selectedRows().length).toBe(2);
    picker.setCategory('');
    picker.mode.set('selected');
    expect(picker.pageRows().map(module => module.moduleCode)).toEqual(['TEST-2', 'TEST-72']);
    fixture.componentRef.setInput('included', ['TEST-1', 'TEST-2']);
    expect(picker.selectedRows().map(module => module.moduleCode)).toEqual(['TEST-72']);
  });
});
