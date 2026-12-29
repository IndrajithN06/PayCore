import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthService } from './auth.service';

export type MerchantRole = 'Owner' | 'Admin' | 'Viewer';

export interface Me {
  merchant: { id: string; name: string } | null;
  role: MerchantRole | null;
}

/**
 * Which merchant the signed-in user belongs to. This only decides what to show:
 * the API checks membership and role again on every request.
 */
@Injectable({ providedIn: 'root' })
export class MembershipService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly cached = signal<{ userId: string; me: Me } | null>(null);

  private readonly current = computed(() => {
    const cached = this.cached();
    // Never show one user's merchant to the next one in the same tab.
    return cached && cached.userId === this.auth.userId() ? cached.me : null;
  });

  readonly merchantName = computed(() => this.current()?.merchant?.name ?? null);
  readonly role = computed(() => this.current()?.role ?? null);
  readonly canCreate = computed(() => this.role() === 'Owner' || this.role() === 'Admin');

  async load(): Promise<Me> {
    const known = this.current();
    if (known?.merchant) {
      return known;
    }
    const userId = this.auth.userId();
    const me = await firstValueFrom(this.http.get<Me>('/api/me'));
    if (userId) {
      this.cached.set({ userId, me });
    }
    return me;
  }

  async onboard(name: string): Promise<void> {
    const me = await firstValueFrom(this.http.post<Me>('/api/onboarding/merchant', { name }));
    const userId = this.auth.userId();
    if (userId) {
      this.cached.set({ userId, me });
    }
  }
}
