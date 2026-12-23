import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { NotFoundComponent } from './notfound.component';

describe('NotFoundComponent', () => {
  beforeEach(() => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      imports: [NotFoundComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
  });

  const open = async (authenticated: boolean) => {
    const fixture = TestBed.createComponent(NotFoundComponent);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController)
      .expectOne('/api/auth/status')
      .flush({ authenticated, roles: [], mustChangePassword: false });
    await fixture.whenStable();
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).querySelector('.exit') as HTMLAnchorElement;
  };

  it('offers a signed-in visitor their files when opened directly', async () => {
    const exit = await open(true);
    expect(exit.textContent).toBe('Back to your files');
    expect(exit.getAttribute('href')).toBe('/');
  });

  it('offers a stranger the sign-in screen', async () => {
    const exit = await open(false);
    expect(exit.textContent).toBe('Sign in');
    expect(exit.getAttribute('href')).toBe('/login');
  });
});
