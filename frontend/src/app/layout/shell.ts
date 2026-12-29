import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  ActivatedRouteSnapshot,
  NavigationEnd,
  Router,
  RouterLink,
  RouterLinkActive,
  RouterOutlet,
} from '@angular/router';
import { filter, map, startWith } from 'rxjs';
import { AuthService } from '../core/auth/auth.service';
import { MembershipService } from '../core/auth/membership.service';
import { Icon } from '../shared/icon';

/** The frame around the signed-in screens: navigation and who is signed in. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Icon],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  protected readonly auth = inject(AuthService);
  protected readonly membership = inject(MembershipService);
  private readonly router = inject(Router);

  /** The current screen's name and description, shown in the top bar. */
  protected readonly page = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      startWith(null),
      map(() => pageOf(this.router.routerState.snapshot.root)),
    ),
  );
}

function pageOf(route: ActivatedRouteSnapshot): { heading: string; hint: string } {
  let current = route;
  while (current.firstChild) {
    current = current.firstChild;
  }
  return { heading: current.data['heading'] ?? '', hint: current.data['hint'] ?? '' };
}
