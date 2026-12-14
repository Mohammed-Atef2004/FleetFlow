import { TestBed } from '@angular/core/testing';
import { ThemeService } from '../../core/services/theme.service';
import { AuthLayoutComponent } from './auth-layout.component';

describe('AuthLayoutComponent', () => {
  let theme: ThemeService;

  beforeEach(async () => {
    localStorage.removeItem('slfms_theme');
    await TestBed.configureTestingModule({ imports: [AuthLayoutComponent] }).compileComponents();
    theme = TestBed.inject(ThemeService);
  });

  it('renders a theme toggle with an accessible label', () => {
    const fixture = TestBed.createComponent(AuthLayoutComponent);
    fixture.detectChanges();
    const toggle = fixture.nativeElement.querySelector('.auth-theme-toggle') as HTMLButtonElement;

    expect(toggle).toBeTruthy();
    expect(toggle.getAttribute('aria-label')).toContain('Switch to');
  });

  it('flips the application theme and the icon when pressed', () => {
    const fixture = TestBed.createComponent(AuthLayoutComponent);
    fixture.detectChanges();
    const initial = theme.theme();
    const toggle = fixture.nativeElement.querySelector('.auth-theme-toggle') as HTMLButtonElement;

    toggle.click();
    fixture.detectChanges();

    expect(theme.theme()).not.toBe(initial);
    expect(document.documentElement.dataset['theme']).toBe(theme.theme());
    expect(toggle.getAttribute('aria-label')).toContain(
      theme.isDark() ? 'light' : 'dark'
    );
  });

  it('shows the mobile brand header for small screens', () => {
    const fixture = TestBed.createComponent(AuthLayoutComponent);
    fixture.detectChanges();

    const brand = fixture.nativeElement.querySelector('.auth-brand');
    expect(brand).toBeTruthy();
    expect(brand.textContent).toContain('FleetFlow');
  });
});
