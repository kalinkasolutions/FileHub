import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '@services/auth.service';
import { map } from 'rxjs';

/** Keeps a signed-in caller off the sign-in form. When the server could not be asked, the form shows. */
export const signedOutGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  return authService
    .ensureLoaded()
    .pipe(map((status) => (status?.authenticated ? router.createUrlTree(['/']) : true)));
};
