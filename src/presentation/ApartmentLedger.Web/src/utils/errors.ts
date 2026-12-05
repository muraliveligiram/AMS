import { isAxiosError } from 'axios';
import type { FieldValues, Path, UseFormSetError } from 'react-hook-form';
import type { ProblemDetails } from '@/types';

/** Human-readable message from an API error (ProblemDetails) or any thrown value. */
export function getErrorMessage(error: unknown, fallback = 'Something went wrong. Please try again.'): string {
  if (isAxiosError<ProblemDetails>(error)) {
    if (!error.response) return 'Cannot reach the server. Check your connection and try again.';
    const problem = error.response.data;
    if (problem?.errors) {
      const first = Object.values(problem.errors).flat()[0];
      if (first) return first;
    }
    if (error.response.status === 429) return 'Too many attempts. Please wait a minute and try again.';
    return problem?.detail || problem?.title || fallback;
  }
  if (error instanceof Error) return error.message;
  return fallback;
}

/**
 * Copies ProblemDetails validation errors onto react-hook-form fields. Returns true when at least
 * one field error was applied (so the caller can skip a generic toast).
 */
export function applyServerErrors<T extends FieldValues>(error: unknown, setError: UseFormSetError<T>): boolean {
  if (!isAxiosError<ProblemDetails>(error) || !error.response?.data?.errors) return false;
  let applied = false;
  for (const [key, messages] of Object.entries(error.response.data.errors)) {
    if (!key || !messages?.length) continue;
    setError(key as Path<T>, { type: 'server', message: messages[0] });
    applied = true;
  }
  return applied;
}
