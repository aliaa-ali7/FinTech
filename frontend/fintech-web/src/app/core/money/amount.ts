import { AbstractControl, ValidationErrors } from '@angular/forms';
import { normalizeDigits } from '../i18n/i18n';

// Up to 2 decimals, like the currencies the API supports, and at most 12 whole digits, so the value
// stays exact as a JavaScript number (about 15 significant digits). The API checks again.
export const AMOUNT_PATTERN = /^\d{1,12}([.,]\d{1,2})?$/;
// Country code and digits (Egyptian IBANs: EG + 27 digits). The API validates the checksum.
export const IBAN_PATTERN = /^[A-Z]{2}\d{27}$/;

/** Accepts Arabic-Indic digits and a comma or point as the decimal separator. */
export function parseAmount(value: string): number {
  return Number(normalizeDigits(value.trim()).replace(',', '.'));
}

export function positiveAmount(control: AbstractControl<string>): ValidationErrors | null {
  const value = normalizeDigits(control.value.trim());
  if (value === '') {
    return null;
  }
  return AMOUNT_PATTERN.test(value) && /[1-9]/.test(value) ? null : { amount: true };
}

export function compactIban(value: string): string {
  return normalizeDigits(value).replace(/\s+/g, '').toUpperCase();
}

export function validIban(control: AbstractControl<string>): ValidationErrors | null {
  return control.value === '' || IBAN_PATTERN.test(compactIban(control.value)) ? null : { iban: true };
}
