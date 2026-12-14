import { HttpErrorResponse } from '@angular/common/http';
import { parseApiError } from './error-parser';

function httpError(status: number, error: unknown): HttpErrorResponse {
  return new HttpErrorResponse({ status, error });
}

describe('parseApiError', () => {
  it('returns the fallback for empty input', () => {
    expect(parseApiError(null, 'fallback')).toBe('fallback');
  });

  it('returns a plain string error unchanged', () => {
    expect(parseApiError('boom')).toBe('boom');
  });

  it('explains a network error (status 0)', () => {
    expect(parseApiError(httpError(0, null))).toContain('Cannot reach the FleetFlow API');
  });

  it('flattens a validation ProblemDetails errors dictionary', () => {
    const message = parseApiError(
      httpError(400, {
        errors: {
          Email: ['Email is required.'],
          Password: ['Password is too short.', 'Password is too weak.']
        }
      })
    );

    expect(message).toContain('Email: Email is required.');
    expect(message).toContain('Password: Password is too short.');
    expect(message).toContain('Password: Password is too weak.');
  });

  it('reads the RFC 9457 detail field', () => {
    expect(parseApiError(httpError(409, { detail: 'Driver is already suspended.' }))).toBe(
      'Driver is already suspended.'
    );
  });

  it("reads the Result wrapper's nested error message", () => {
    expect(
      parseApiError(httpError(400, { error: { code: 'Auth.Invalid', message: 'Invalid credentials.' } }))
    ).toBe('Invalid credentials.');
  });

  it('falls back to the title when detail is absent', () => {
    expect(parseApiError(httpError(403, { title: 'Forbidden' }))).toBe('Forbidden');
  });
});
