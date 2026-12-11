import type { IconName } from '../../shared/ui/icon.component';

export interface NavigationItem {
  label: string;
  icon?: IconName;
  path?: string;
  children?: NavigationItem[];
  permission?: string;
  alternatePermission?: string;
  additionalPermissions?: string[];
  module?: string;
  platformOnly?: boolean;
  tenantAdminOnly?: boolean;
}

export interface NavigationGroup {
  label: string;
  items: NavigationItem[];
}

// Presentation metadata keyed by the server's stable module codes.
// Platform catalogue responses remain authoritative for names, availability and eligibility.
export const modulePresentation: Readonly<Record<string, { category: string; icon: IconName }>> = {
  M01: { category: 'Organization', icon: 'building' },
  M02: { category: 'Access control', icon: 'shield' },
  M03: { category: 'Masters', icon: 'layers' },
  M04: { category: 'Sales', icon: 'enquiry' },
  M05: { category: 'Sales', icon: 'file' },
  M06: { category: 'Sales', icon: 'orders' },
  M07: { category: 'Operations', icon: 'box' },
  M08: { category: 'Operations', icon: 'truck' },
  M09: { category: 'Operations', icon: 'clipboard' },
  M10: { category: 'Finance', icon: 'file' },
  M11: { category: 'Finance', icon: 'wallet' },
  M12: { category: 'Finance', icon: 'book' },
  M13: { category: 'Finance', icon: 'tax' },
  M14: { category: 'Finance', icon: 'wallet' },
  M15: { category: 'Workspace', icon: 'dashboard' },
  M16: { category: 'Workspace', icon: 'chart' },
  M17: { category: 'Sales', icon: 'megaphone' },
  M18: { category: 'Documents', icon: 'file' },
  M19: { category: 'Operations', icon: 'shield' },
};

const moduleNames: Readonly<Record<string, string>> = {
  M01: 'Company setup', M02: 'Identity & access', M03: 'Master data',
  M04: 'Enquiries', M05: 'Quotations', M06: 'Sales orders', M07: 'Procurement',
  M08: 'Dispatch & delivery', M09: 'Delivery challans', M10: 'Sales invoices',
  M11: 'Receivables', M12: 'Accounting', M13: 'GST workspace', M14: 'Expenses',
  M15: 'Operations dashboard', M16: 'Reports', M17: 'Promotion & catalogue',
  M18: 'Documents', M19: 'Quality & disputes',
};

const permissionAreas: Readonly<Record<string, string>> = {
  onboarding: 'Company setup', opening: 'Opening balances', usage: 'Plan & usage',
  users: 'Users', roles: 'Roles & permissions', approvals: 'Approvals',
  profile: 'Profile', sessions: 'Sessions', audit: 'Audit log',
  global: 'Workspace-wide permissions', masters: 'Master data', credit: 'Credit control',
  fleet: 'Fleet', notification: 'Notifications', notifications: 'Notifications',
  security: 'Security policy',
};

export function moduleDisplayName(code: string, catalogueName?: string): string {
  const name = catalogueName?.trim();
  if (name && !/^m\d{2}(?:\b|[_-])/i.test(name)) return name;
  const key = code.trim();
  return Object.hasOwn(moduleNames, key.toUpperCase()) ? moduleNames[key.toUpperCase()] :
    Object.hasOwn(permissionAreas, key.toLowerCase()) ? permissionAreas[key.toLowerCase()] :
    /^m\d+$/i.test(key) ? 'Other modules' : permissionWords(key);
}

export function permissionWords(value: string): string {
  const words = value.replace(/[._-]+/g, ' ').trim();
  return words ? words[0].toUpperCase() + words.slice(1) : 'Other permissions';
}

const destination = (label: string, path: string, module: string, permission?: string): NavigationItem =>
  ({ label, path, module, permission, icon: modulePresentation[module].icon });

const masterSection = (label: string, icon: IconName, children: NavigationItem[]): NavigationItem =>
  ({ label, icon, children, module: 'M03', permission: 'masters.view' });

const master = (label: string, slug: string): NavigationItem => ({ label, path: '/m03/' + slug });
const organization = (label: string, slug: string): NavigationItem =>
  ({ ...destination(label, '/setup/' + slug, 'M01'), tenantAdminOnly: true });
const access = (label: string, slug: string, permission: string, icon: IconName): NavigationItem =>
  ({ ...destination(label, '/m02/' + slug, 'M02', permission), icon });

export const moduleRoutes = [
  destination('Operations dashboard', '/m15/dashboard', 'M15', 'm15.dashboard.view'),
  destination('Reports', '/m16/reports', 'M16', 'm16.reports.view'),
  destination('Enquiries', '/m04/enquiries', 'M04', 'm04.enquiries.view'),
  destination('Quotations', '/m05/quotations', 'M05', 'm05.quotations.view'),
  destination('Sales orders', '/m06/orders', 'M06', 'm06.orders.view'),
  { ...destination('Promotion & catalogue', '/m17/promotion', 'M17', 'm17.catalogue.view'),
    alternatePermission: 'm17.catalogue.manage' },
  destination('Procurement', '/m07/procurement', 'M07', 'm07.purchase_orders.view'),
  { ...destination('Supplier sourcing', '/m07/supplier-sourcing', 'M07', 'm07.supplier_sourcing.view'),
    additionalPermissions: ['global.view_cost'] },
  { ...destination('Supplier comparison', '/m07/supplier-comparison', 'M07', 'm07.supplier_comparison.view'),
    additionalPermissions: ['global.view_cost'] },
  destination('Dispatch board', '/m08/dispatch', 'M08', 'm08.dispatch.view'),
  destination('Delivery challans', '/m09/challans', 'M09', 'm09.challans.view'),
  destination('Quality & disputes', '/m19/quality', 'M19', 'm19.samples.view'),
  destination('Sales invoices', '/m10/invoices', 'M10', 'm10.invoices.view'),
  destination('Receipts', '/m11/receipts', 'M11', 'm11.receipts.view'),
  destination('Accounting', '/m12/accounting', 'M12', 'm12.reports.view'),
  destination('GST workspace', '/m13/gst', 'M13', 'm13.gst.view'),
  destination('Expenses', '/m14/expenses', 'M14', 'm14.expenses.view'),
];

const inCategory = (category: string) =>
  moduleRoutes.filter(({ module }) => module && modulePresentation[module].category === category);

export const navigationCatalogue: readonly NavigationGroup[] = [
  { label: 'Workspace', items: [{ label: 'Dashboard', icon: 'home', path: '/' }, ...inCategory('Workspace')] },
  { label: 'Platform', items: [
    { label: 'Tenants', icon: 'building', path: '/setup/platform', platformOnly: true },
    { label: 'Plans & modules', icon: 'settings', path: '/setup/plans', platformOnly: true },
  ] },
  ...['Sales', 'Operations', 'Finance'].map((label) => ({ label, items: inCategory(label) })),
  { label: 'Masters', items: [
    masterSection('Customers', 'users', [
      master('All Customers', 'customers'), master('Customer Sites', 'sites'), master('Contacts', 'contacts'),
      master('Customer 360', 'customer-360'),
    ]),
    masterSection('Suppliers', 'truck', [
      master('All Suppliers', 'suppliers'), master('Supplier Plants', 'plants'), master('Supplier Banks', 'supplier-bank-accounts'),
    ]),
    destination('Products', '/m03/products', 'M03', 'masters.view'),
    masterSection('Pricing', 'tag', [
      master('Price Lists', 'price-lists'), master('Price Lines', 'price-lines'), master('RMC Rate Cards', 'rmc-rate-cards'),
    ]),
    masterSection('Fleet', 'truck', [
      master('Transporters', 'transporters'),
      master('Vehicles & Mixers', 'vehicles'), master('Drivers', 'drivers'), master('Pumps & Equipment', 'equipment'),
      master('Compliance', 'fleet-compliance'),
    ]),
    masterSection('Configuration', 'settings', [
      master('Tax & HSN', 'tax'), master('Category Tax Overrides', 'category-tax-overrides'),
      master('Units', 'units'), master('Unit conversions', 'unit-conversions'), master('Payment Terms', 'payment-terms'),
      master('Charge Types', 'charge-types'), master('Bank Accounts', 'bank-accounts'),
    ]),
  ] },
  { label: 'Organization', items: [organization('Company setup', 'company'), organization('Branches & plants', 'locations')] },
  { label: 'Access control', items: [
    access('Users', 'users', 'users.view', 'users'),
    access('Roles & permissions', 'roles', 'roles.view', 'lock'),
    access('Approval rules', 'approval-rules', 'approvals.view', 'settings'),
    access('My approvals', 'approvals', 'approvals.view', 'check'),
    access('Audit log', 'audit', 'audit.view', 'clipboard'),
  ] },
  { label: 'Account', items: [
    { ...destination('Profile & sessions', '/m02/profile', 'M02'), icon: 'user' },
    { ...destination('MFA setup', '/m02/mfa', 'M02'), icon: 'lock' },
  ] },
];
