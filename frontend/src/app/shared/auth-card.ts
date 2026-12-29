import { Component, input } from '@angular/core';

/** The frame shared by the signed-out screens. */
@Component({
  selector: 'app-auth-card',
  template: `<div class="auth">
    <aside class="auth__panel">
      <div class="auth__brand">
        <img src="favicon.svg" alt="" width="36" height="36" />
        <span>PayCore</span>
      </div>
      <div>
        <p class="auth__headline">Payments you can trace, down to the paisa.</p>
        <ul>
          <li>Partial capture, with the unused hold released only on confirmation</li>
          <li>Every provider report kept, and disagreements flagged</li>
          <li>Each business sees only its own payments</li>
        </ul>
      </div>
      <p class="auth__note">Learning project. No real money.</p>
    </aside>
    <main class="auth__main">
      <div class="auth__card">
        <h1>{{ heading() }}</h1>
        <p class="muted">{{ subheading() }}</p>
        <ng-content />
      </div>
    </main>
  </div>`,
})
export class AuthCard {
  readonly heading = input.required<string>();
  readonly subheading = input('');
}
