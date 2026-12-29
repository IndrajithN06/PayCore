import { Component, computed, input } from '@angular/core';

/** Line icons drawn on a 24 by 24 grid. */
const PATHS = {
  overview: 'M4 4h7v7H4z M13 4h7v4h-7z M13 11h7v9h-7z M4 14h7v6H4z',
  payments:
    'M3 7a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z M3 10h18 M7 15h4',
  refresh: 'M20 12a8 8 0 1 1-2.6-5.9 M20 4v4h-4',
  alert: 'M12 4 2.5 20h19z M12 10v4 M12 17v.5',
  clock: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z M12 7v5l3 2',
  check: 'm5 12.5 4.5 4.5L19 7.5',
  cross: 'M6 6l12 12 M18 6 6 18',
  plus: 'M12 5v14 M5 12h14',
  inbox: 'M4 13 6.5 5h11L20 13v6H4z M4 13h4l1.5 2.5h5L16 13h4',
  back: 'M19 12H5 M11 6l-6 6 6 6',
  forward: 'M5 12h14 M13 6l6 6-6 6',
  copy: 'M9 9h10v11H9z M5 15V4h10',
  signout: 'M9 4H5v16h4 M13 8l4 4-4 4 M17 12H9',
} as const;

export type IconName = keyof typeof PATHS;

@Component({
  selector: 'app-icon',
  // Decorative: the text beside it carries the meaning.
  template: `<svg
    viewBox="0 0 24 24"
    fill="none"
    stroke="currentColor"
    stroke-width="1.7"
    stroke-linecap="round"
    stroke-linejoin="round"
    aria-hidden="true"
    focusable="false"
  >
    <path [attr.d]="path()" />
  </svg>`,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
      height: 1.125rem;
      width: 1.125rem;
    }
    svg {
      height: 100%;
      width: 100%;
    }
  `,
})
export class Icon {
  readonly name = input.required<IconName>();
  protected readonly path = computed(() => PATHS[this.name()]);
}
