import { HttpErrorResponse } from '@angular/common/http';

export function parseApiError(err: unknown, fallback = 'An unexpected error occurred.'): string {
  if (!err) return fallback;

  if (typeof err === 'string') return err;

  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) {
      return 'Cannot reach the FleetFlow API server. Make sure the backend is running on http://localhost:5022.';
    }

    const body = err.error;
    if (!body) {
      return err.message || `${err.status} ${err.statusText}`;
    }

    if (typeof body === 'string') {
      return body;
    }

    // 1. ValidationProblemDetails (PascalCase from ExceptionHandlingMiddleware or camelCase)
    const errorsDict = body.Errors ?? body.errors;
    if (errorsDict && !Array.isArray(errorsDict) && typeof errorsDict === 'object') {
      const messages = Object.entries(errorsDict)
        .flatMap(([field, msgs]) =>
          Array.isArray(msgs) ? msgs.map((m) => (field ? `${field}: ${m}` : String(m))) : [String(msgs)]
        );
      if (messages.length > 0) return messages.join(' • ');
    }

    // 2. ProblemDetails.extensions.errors array (from ApiController.HandleFailure)
    if (Array.isArray(errorsDict) && errorsDict.length > 0) {
      const messages = errorsDict
        .map((e: { message?: string; Message?: string }) => e.message ?? e.Message)
        .filter(Boolean);
      if (messages.length > 0) return messages.join(' • ');
    }

    // 3. ProblemDetails detail / title (both camelCase and PascalCase)
    if (body.detail || body.Detail) {
      return body.detail ?? body.Detail;
    }

    // 4. Result wrapper { error: { code, message } } or { message }
    if (body.error && typeof body.error === 'object' && (body.error.message || body.error.Message)) {
      return body.error.message ?? body.error.Message;
    }

    if (body.message || body.Message) {
      return body.message ?? body.Message;
    }

    if (body.title || body.Title) {
      return body.title ?? body.Title;
    }
  }

  return fallback;
}
