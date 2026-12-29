import { Component, input, output } from '@angular/core';
import { Icon } from './icon';

@Component({
  selector: 'app-loading',
  template: `<div class="state" role="status">
    <div class="skeleton" aria-hidden="true"><span></span><span></span><span></span></div>
    <span>{{ label() }}</span>
  </div>`,
})
export class Loading {
  readonly label = input('Loading…');
}

@Component({
  selector: 'app-empty-state',
  imports: [Icon],
  template: `<div class="state">
    <span class="state__icon"><app-icon name="inbox" /></span>
    <strong>{{ title() }}</strong>
    <span>{{ message() }}</span>
    <ng-content />
  </div>`,
})
export class EmptyState {
  readonly title = input.required<string>();
  readonly message = input('');
}

@Component({
  selector: 'app-error-panel',
  imports: [Icon],
  template: `<div class="state state--error" role="alert">
    <span class="state__icon"><app-icon name="alert" /></span>
    <strong>Something went wrong</strong>
    <span>{{ message() }}</span>
    <button type="button" class="button" (click)="retry.emit()">
      <app-icon name="refresh" />Try again
    </button>
  </div>`,
})
export class ErrorPanel {
  readonly message = input.required<string>();
  readonly retry = output<void>();
}
