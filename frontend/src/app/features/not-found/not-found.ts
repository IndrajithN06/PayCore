import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { EmptyState } from '../../shared/state-views';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink, EmptyState],
  template: `<div class="card">
    <app-empty-state title="Page not found" message="There is nothing at this address.">
      <a class="button" routerLink="/">Go to the overview</a>
    </app-empty-state>
  </div>`,
})
export class NotFound {}
