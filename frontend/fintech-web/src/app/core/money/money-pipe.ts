import { LOCALE_ID, Pipe, PipeTransform, inject } from '@angular/core';

const formatters = new Map<string, Intl.NumberFormat>();

/** Formats an amount from the API with its currency. Display only: no arithmetic on balances. */
export function formatMoney(amount: number, currency: string, locale: string): string {
  const key = `${locale}|${currency}`;
  let formatter = formatters.get(key);
  if (!formatter) {
    formatter = new Intl.NumberFormat(locale, { style: 'currency', currency });
    formatters.set(key, formatter);
  }
  return formatter.format(amount);
}

@Pipe({ name: 'money' })
export class MoneyPipe implements PipeTransform {
  private readonly locale = inject(LOCALE_ID);

  transform(amount: number | null | undefined, currency: string): string {
    return amount === null || amount === undefined ? '' : formatMoney(amount, currency, this.locale);
  }
}

/** IBAN in groups of four, for reading. The value sent to the API never has spaces. */
export function formatIban(iban: string): string {
  return iban.replace(/(.{4})(?=.)/g, '$1 ');
}

@Pipe({ name: 'iban' })
export class IbanPipe implements PipeTransform {
  transform(iban: string): string {
    return formatIban(iban);
  }
}
