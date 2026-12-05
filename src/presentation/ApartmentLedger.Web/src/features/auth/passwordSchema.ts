import { z } from 'zod';

/** Mirrors the API's ASP.NET Core Identity password policy. */
export const passwordSchema = z
  .string()
  .min(8, 'At least 8 characters')
  .regex(/[a-z]/, 'Include a lowercase letter')
  .regex(/[A-Z]/, 'Include an uppercase letter')
  .regex(/[0-9]/, 'Include a digit')
  .regex(/[^a-zA-Z0-9]/, 'Include a symbol');
