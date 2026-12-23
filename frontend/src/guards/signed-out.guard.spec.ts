import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  Router,
  RouterStateSnapshot,
  provideRouter,
} from '@angular/router';
import { AuthService } from '@services/auth.service';
import { Observable, firstValueFrom, of } from 'rxjs';
import { beforeEach, describe, expect, it } from 'vitest';
import { signedOutGuard } from './signed-out.guard';

describe('signedOutGuard', () => {
  let status: { authenticated: boolean } | null;

  beforeEach(() => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { ensureLoaded: () => of(status) } },
      ],
    });
  });

  const run = () =>
    TestBed.runInInjectionContext(() =>
      firstValueFrom(
        signedOutGuard(
          {} as ActivatedRouteSnapshot,
          {} as RouterStateSnapshot,
        ) as Observable<unknown>,
      ),
    );

  it('sends a signed-in caller to their files', async () => {
    status = { authenticated: true };
    expect(await run()).toEqual(TestBed.inject(Router).createUrlTree(['/']));
  });

  it('shows the form to a signed-out caller, and when the server could not be asked', async () => {
    status = { authenticated: false };
    expect(await run()).toBe(true);

    status = null;
    expect(await run()).toBe(true);
  });
});
