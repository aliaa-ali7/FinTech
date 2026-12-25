import { Pipe, PipeTransform, inject } from '@angular/core';
import { I18n } from '../i18n/i18n';

/**
 * {{ amount | money: currency }}, in the current language: "EGP 1,000.00" or "‏١٬٠٠٠٫٠٠ ج.م.‏".
 * Display only: balances and totals always come from the API, the browser never adds money up.
 * Not pure, so it follows a language change.
 */
@Pipe({ name: 'money', pure: false })
export class MoneyPipe implements PipeTransform {
  private readonly i18n = inject(I18n);

  transform(amount: number | null | undefined, currency: string, sign?: 'in' | 'out'): string {
    return amount === null || amount === undefined ? '' : this.i18n.money(amount, currency, sign);
  }
}

/** IBAN in groups of four, for reading. The value sent to the API never has spaces. */
export function formatIban(iban: string): string {
  return iban.replace(/(.{4})(?=.)/g, '$1 ');
}

/** Country code, check digits and the last four: "EG38 •••• •••• 0002". */
export function maskIban(iban: string): string {
  return iban.length <= 8 ? iban : `${iban.slice(0, 4)} •••• •••• ${iban.slice(-4)}`;
}

/**
 * What users see as a transaction reference: the last 10 characters of its id. The start of a
 * Version 7 GUID is a timestamp, the same for everything created in the same minute; the end is random.
 * The history search finds a transaction by it.
 */
export function shortReference(id: string): string {
  return id.replace(/-/g, '').slice(-10).toUpperCase();
}

@Pipe({ name: 'iban' })
export class IbanPipe implements PipeTransform {
  transform(iban: string): string {
    return formatIban(iban);
  }
}

@Pipe({ name: 'maskedIban' })
export class MaskedIbanPipe implements PipeTransform {
  transform(iban: string): string {
    return maskIban(iban);
  }
}
