import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { MembershipService } from '../../core/auth/membership.service';
import { AuthCard } from '../../shared/auth-card';
import { ErrorPanel, Loading } from '../../shared/state-views';

@Component({
  selector: 'app-onboarding',
  imports: [ReactiveFormsModule, AuthCard, Loading, ErrorPanel],
  templateUrl: './onboarding.html',
})
export class Onboarding implements OnInit {
  private readonly membership = inject(MembershipService);
  private readonly router = inject(Router);
  protected readonly auth = inject(AuthService);

  protected readonly view = signal<'loading' | 'form' | 'unavailable'>('loading');
  protected readonly submitted = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly name = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.pattern(/\S/), Validators.maxLength(100)],
  });

  ngOnInit(): void {
    void this.check();
  }

  protected async check(): Promise<void> {
    this.view.set('loading');
    try {
      if ((await this.membership.load()).merchant) {
        await this.router.navigateByUrl('/');
      } else {
        this.view.set('form');
      }
    } catch {
      this.view.set('unavailable');
    }
  }

  protected async submit(): Promise<void> {
    this.submitted.set(true);
    this.error.set('');
    if (this.name.invalid || this.busy()) {
      return;
    }

    this.busy.set(true);
    try {
      await this.membership.onboard(this.name.value.trim());
      await this.router.navigateByUrl('/');
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 409) {
        await this.check();
      } else {
        this.error.set('Your business could not be created. Try again.');
      }
    } finally {
      this.busy.set(false);
    }
  }
}
