import { Component, computed, input } from '@angular/core';

const glyphs = {
  brand: 'M3 19V9l5-4 4 3 5-5 4 3v13H3zm5 0v-6l4-3 5 4v5',
  home: 'M3 10l9-7 9 7v10H3zm6 10v-7h6v7',
  dashboard: 'M3 3h8v8H3zm10 0h8v5h-8zM3 13h8v8H3zm10-3h8v11h-8z',
  chart: 'M3 3v18h18M7 16v-4m5 4V7m5 9v-6',
  megaphone: 'M3 10h5l11-5v14L8 14H3zm5 4 2 7h3l-2-6',
  shield: 'M12 3l8 3v6c0 4-3 7-8 9-5-2-8-5-8-9V6zm-3 9 2 2 4-4',
  enquiry: 'M4 4h16v12H9l-5 4zm4 5h8m-8 3h5',
  file: 'M6 3h8l4 4v14H6zm8 0v5h4m-9 4h6m-6 4h6',
  orders: 'M4 8h16l-1 13H5zm4 0V6a4 4 0 1 1 8 0v2',
  box: 'M3 7l9-4 9 4v10l-9 4-9-4zm0 0 9 4 9-4m-9 4v10M7.5 5 17 9',
  truck: 'M2 5h13v12H2zm13 4h4l3 4v4h-7M8 18a2 2 0 1 1-4 0 2 2 0 1 1 4 0Zm12 0a2 2 0 1 1-4 0 2 2 0 1 1 4 0Z',
  wallet: 'M20 8V5H5a2 2 0 0 0 0 4h16v11H5a2 2 0 0 1-2-2V7m18 6h-5v4h5',
  book: 'M5 3h15v18H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2zm-2 15c0-1 1-2 2-2h15M8 7h7m-7 4h5',
  tax: 'M5 19 19 5M9 7a2 2 0 1 1-4 0 2 2 0 1 1 4 0Zm10 10a2 2 0 1 1-4 0 2 2 0 1 1 4 0Z',
  building: 'M3 21h18M5 21V8h6v13m0 0V3h8v18M8 12v1m0 3v1m7-10v1m0 3v1m0 3v1',
  settings: 'M4 6h16M4 12h16M4 18h16M8 4v4m8 2v4m-5 2v4',
  users: 'M16 20v-2c0-2-2-4-5-4H6c-3 0-4 2-4 4v2m20 0v-2c0-2-2-4-4-4M12 7a4 4 0 1 1-8 0 4 4 0 1 1 8 0zm5-4a4 4 0 0 1 0 8',
  user: 'M20 21v-2c0-3-2-5-5-5H9c-3 0-5 2-5 5v2m12-14a4 4 0 1 1-8 0 4 4 0 1 1 8 0Z',
  lock: 'M5 10h14v11H5zm3 0V7a4 4 0 1 1 8 0v3m-4 4v3',
  check: 'M5 12l4 4L19 6',
  clipboard: 'M9 4H5v17h14V4h-4m-6-1h6v4H9zm-1 9h8m-8 4h5',
  tag: 'M3 3h8l10 10-8 8L3 11zm4 4h.01',
  layers: 'M3 8l9-5 9 5-9 5zm0 4 9 5 9-5M3 16l9 5 9-5',
  bell: 'M18 8a6 6 0 0 0-12 0v5l-3 4h18l-3-4zm-8 12a2 2 0 0 0 4 0',
  menu: 'M4 6h16M4 12h16M4 18h16',
  close: 'M6 6l12 12M6 18 18 6',
  chevron: 'm9 6 6 6-6 6',
  arrow: 'M4 12h15m-6-6 6 6-6 6',
  logout: 'M10 4H4v16h6m-1-8h12m-4-4 4 4-4 4',
  eye: 'M2 12s3-6 10-6 10 6 10 6-3 6-10 6-10-6-10-6zm13 0a3 3 0 1 1-6 0 3 3 0 1 1 6 0Z',
  eyeOff: 'M3 3l18 18M10 6h2c7 0 10 6 10 6s-1 2-3 3M6 8c-3 2-4 4-4 4s3 6 10 6c1 0 2 0 3-1',
  alert: 'M12 3 2 20h20zm0 6v5m0 3h.01',
  search: 'M20 20l-5-5m2-5A7 7 0 1 1 3 10a7 7 0 1 1 14 0Z',
  refresh: 'M20 8a8 8 0 1 0 1 7m-1-11v5h-5',
} as const;

export type IconName = keyof typeof glyphs;

@Component({
  selector: 'app-icon',
  template: `<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path [attr.d]="path()" /></svg>`,
  styles: `
    :host { display: inline-flex; inline-size: var(--icon-size); block-size: var(--icon-size); flex: none; }
    svg { inline-size: 100%; block-size: 100%; fill: none; stroke: currentColor; stroke-width: 1.6; stroke-linecap: round; stroke-linejoin: round; }
  `,
})
export class IconComponent {
  readonly name = input.required<IconName>();
  protected readonly path = computed(() => glyphs[this.name()]);
}
