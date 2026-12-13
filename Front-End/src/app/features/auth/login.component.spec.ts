import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { LoginComponent } from './login.component';

describe('LoginComponent', () => {
  function create() {
    const fixture = TestBed.createComponent(LoginComponent);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: { login: () => ({ subscribe: () => undefined }) }
        },
        {
          provide: ToastService,
          useValue: { success: () => undefined, error: () => undefined }
        }
      ]
    }).compileComponents();
  });

  it('starts with the password masked', () => {
    const fixture = create();
    const input = fixture.nativeElement.querySelector('#password') as HTMLInputElement;

    expect(input.type).toBe('password');
    expect(input.getAttribute('autocomplete')).toBe('current-password');
  });

  it('reveals and re-masks the password from the inline toggle', () => {
    const fixture = create();
    const toggle = fixture.nativeElement.querySelector('.password-toggle') as HTMLButtonElement;
    const input = fixture.nativeElement.querySelector('#password') as HTMLInputElement;

    toggle.click();
    fixture.detectChanges();
    expect(input.type).toBe('text');
    expect(toggle.getAttribute('aria-pressed')).toBe('true');

    toggle.click();
    fixture.detectChanges();
    expect(input.type).toBe('password');
    expect(toggle.getAttribute('aria-pressed')).toBe('false');
  });

  it('uses email autocomplete and a numeric 2FA input', () => {
    const fixture = create();
    const email = fixture.nativeElement.querySelector('#email') as HTMLInputElement;

    expect(email.getAttribute('autocomplete')).toBe('email');
    expect(email.hasAttribute('autofocus')).toBe(true);

    fixture.componentInstance.twoFactorUserId.set('user-1');
    fixture.detectChanges();
    const totp = fixture.nativeElement.querySelector('#totpCode') as HTMLInputElement;

    expect(totp.getAttribute('inputmode')).toBe('numeric');
    expect(totp.getAttribute('autocomplete')).toBe('one-time-code');
  });
});
