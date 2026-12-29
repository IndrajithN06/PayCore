import { Component, computed, input } from '@angular/core';

type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';

const TONES: Record<string, Tone> = {
  Created: 'neutral',
  Authorized: 'info',
  Captured: 'success',
  Succeeded: 'success',
  Released: 'success',
  PartiallyRefunded: 'warning',
  Refunded: 'neutral',
  Voided: 'neutral',
  Pending: 'warning',
  Failed: 'danger',
  Rejected: 'danger',
};

/** "PartiallyRefunded" becomes "Partially refunded". */
export function statusLabel(status: string): string {
  const words = status.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase();
  return words.charAt(0).toUpperCase() + words.slice(1);
}

@Component({
  selector: 'app-status-badge',
  template: `<span class="badge" [class]="'badge badge--' + tone()">{{ label() }}</span>`,
})
export class StatusBadge {
  readonly status = input.required<string>();
  /** Overrides the colour, for badges that are not a domain status. */
  readonly forceTone = input<Tone>();

  protected readonly tone = computed(() => this.forceTone() ?? TONES[this.status()] ?? 'neutral');
  protected readonly label = computed(() => statusLabel(this.status()));
}
