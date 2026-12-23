import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { provideToastr } from 'ngx-toastr';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { PublicShareComponent } from './publicshare.component';

const shareId = '2f1d4a2c-8f4f-4a5f-9f0e-0e2b0f5f1a11';

describe('PublicShareComponent', () => {
  let fixture: ComponentFixture<PublicShareComponent>;
  let http: HttpTestingController;
  let navigations: unknown[][];

  beforeEach(() => {
    TestBed.resetTestingModule();
    navigations = [];

    TestBed.configureTestingModule({
      imports: [PublicShareComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideToastr(),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: new Map([['id', shareId]]) } },
        },
        {
          provide: Router,
          useValue: {
            navigate: (commands: unknown[]) => {
              navigations.push(commands);
              return Promise.resolve(true);
            },
          },
        },
      ],
    });

    fixture = TestBed.createComponent(PublicShareComponent);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => vi.unstubAllGlobals());

  it('reads the link through the anonymous half of the API', async () => {
    fixture.detectChanges();

    const request = http.expectOne(`/public-api/share/${shareId}`);
    expect(request.request.method).toBe('GET');
    request.flush({ id: shareId, name: 'holiday.zip', size: 1500, isDir: false });
    await fixture.whenStable();

    expect(fixture.componentInstance.share()?.name).toBe('holiday.zip');
    expect(fixture.componentInstance.loading()).toBe(false);
    expect(fixture.componentInstance.downloadUrl()).toBe(
      `${location.origin}/public-api/share/${shareId}/download?ngsw-bypass`,
    );
    expect(navigations).toEqual([]);
  });

  it('copies the address of the file, not of the page', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    vi.stubGlobal('navigator', { clipboard: { writeText } });

    fixture.detectChanges();
    http
      .expectOne(`/public-api/share/${shareId}`)
      .flush({ id: shareId, name: 'holiday.zip', size: 1500, isDir: false });
    await fixture.whenStable();
    fixture.detectChanges();

    const link = (fixture.nativeElement as HTMLElement).querySelector(
      'a.link',
    ) as HTMLAnchorElement;
    const click = new MouseEvent('click', { bubbles: true, cancelable: true });
    link.dispatchEvent(click);

    const file = `${location.origin}/public-api/share/${shareId}/download`;
    expect(writeText).toHaveBeenCalledWith(file);
    expect(click.defaultPrevented).toBe(true);
    expect(link.href).toBe(`${file}?ngsw-bypass`);
  });

  it('sends a dead link to the 404 screen rather than reporting an error', async () => {
    fixture.detectChanges();

    http
      .expectOne(`/public-api/share/${shareId}`)
      .flush(
        { detail: 'This link is no longer available.' },
        { status: 404, statusText: 'Not Found' },
      );
    await fixture.whenStable();

    expect(fixture.componentInstance.share()).toBeNull();
    expect(fixture.componentInstance.loading()).toBe(false);
    expect(navigations).toEqual([['/404']]);
  });

  it('opens the title the link sits in from the chevron, with its poster from the anonymous route', async () => {
    fixture.detectChanges();

    http.expectOne(`/public-api/share/${shareId}`).flush({
      id: shareId,
      name: 'heat.mkv',
      size: 1500,
      isDir: false,
      info: {
        id: '00000000-0000-0000-0000-000000000000',
        found: true,
        query: '',
        source: 'tmdb',
        mediaType: 'movie',
        title: 'Heat',
        year: 1995,
        overview: 'A group of high-end professional thieves.',
        rating: 7.9,
        genres: ['Crime'],
        platforms: [],
        hasPoster: true,
        externalUrl: 'https://www.themoviedb.org/movie/949',
        fetchedAt: '2026-11-01T10:00:00Z',
      },
    });
    await fixture.whenStable();
    fixture.detectChanges();

    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('.info-toggle')?.textContent).toContain('About Heat');
    expect(page.querySelector('.title-info')).toBeNull();

    (page.querySelector('.info-toggle') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(page.querySelector('.headline')?.textContent).toBe('Heat');
    expect(page.querySelector('.poster')?.getAttribute('src')).toBe(
      `/og/share/${shareId}/poster?v=2026-11-01T10%3A00%3A00Z`,
    );
    expect(page.querySelector('.source')?.textContent).toContain('via TMDb');
  });
});
