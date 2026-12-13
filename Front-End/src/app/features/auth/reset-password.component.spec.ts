import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { ResetPasswordComponent } from './reset-password.component';

describe('ResetPasswordComponent', () => {
  function create(params: Record<string, string> = {}) {
    TestBed.overrideProvider(ActivatedRoute, {
      useValue: { snapshot: { queryParamMap: convertToParamMap(params) } }
    });
    const fixture = TestBed.createComponent(ResetPasswordComponent);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ResetPasswordComponent],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap({}) } } },
        {
          provide: AuthService,
          useValue: { resetPassword: () => ({ subscribe: () => undefined }) }
        },
        {
          provide: ToastService,
          useValue: { success: () => undefined, error: () => undefined }
        }
      ]
    }).compileComponents();
  });

  it('asks for the user id and token when no link credentials are present', () => {
    const fixture = create();
    const native = fixture.nativeElement as HTMLElement;

    expect(fixture.componentInstance.fromLink()).toBe(false);
    expect(native.querySelector('#userId')).toBeTruthy();
    expect(native.querySelector('#token')).toBeTruthy();
  });

  it('hides the technical fields when the credentials come from the email link', () => {
    const fixture = create({ userId: 'user-1', token: 'reset-token' });
    const native = fixture.nativeElement as HTMLElement;

    expect(fixture.componentInstance.fromLink()).toBe(true);
    expect(native.querySelector('#userId')).toBeNull();
    expect(native.querySelector('#token')).toBeNull();
    expect(native.querySelector('.alert-info')?.textContent).toContain('email link');
  });

  it('toggles the new password visibility', () => {
    const fixture = create({ userId: 'user-1', token: 'reset-token' });
    const toggle = fixture.nativeElement.querySelector('.password-toggle') as HTMLButtonElement;
    const input = fixture.nativeElement.querySelector('#newPassword') as HTMLInputElement;

    toggle.click();
    fixture.detectChanges();

    expect(input.type).toBe('text');
    expect(toggle.getAttribute('aria-pressed')).toBe('true');
  });
});
