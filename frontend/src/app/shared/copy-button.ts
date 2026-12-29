import { Component, input, signal } from '@angular/core';
import { Icon } from './icon';

/** Copies a value, such as a full id, to the clipboard. */
@Component({
  selector: 'app-copy-button',
  imports: [Icon],
  template: `<button type="button" [attr.aria-label]="'Copy ' + label()" (click)="copy()">
    <app-icon [name]="copied() ? 'check' : 'copy'" />
    <span class="sr-only" role="status">{{ copied() ? 'Copied' : '' }}</span>
  </button>`,
  styles: `
    button {
      background: none;
      border: 0;
      border-radius: var(--radius-sm);
      color: var(--muted);
      cursor: pointer;
      display: inline-flex;
      padding: 0.25rem;
      vertical-align: middle;
    }
    button:hover {
      background: var(--neutral-soft);
      color: var(--ink);
    }
    app-icon {
      height: 0.9375rem;
      width: 0.9375rem;
    }
  `,
})
export class CopyButton {
  readonly value = input.required<string>();
  readonly label = input('value');
  protected readonly copied = signal(false);

  protected async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.value());
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 1500);
    } catch {
      // Clipboard access can be refused; the value stays visible to copy by hand.
    }
  }
}
