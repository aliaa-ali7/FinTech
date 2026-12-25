import { DOCUMENT } from '@angular/common';
import { Injectable, Pipe, PipeTransform, computed, inject, signal } from '@angular/core';
import { AR } from './messages-ar';
import { EN, MessageKey, Messages } from './messages-en';

export type Language = 'en' | 'ar';
export type Direction = 'ltr' | 'rtl';
export type TextParams = Readonly<Record<string, string | number>>;

export const LANGUAGES: readonly Language[] = ['en', 'ar'];

const MESSAGES: Readonly<Record<Language, Messages>> = { en: EN, ar: AR };

// ar-EG: Arabic texts with Egyptian conventions (Arabic-Indic digits, Egyptian month names).
const LOCALES: Readonly<Record<Language, string>> = { en: 'en-US', ar: 'ar-EG' };

/**
 * Runtime translations: the language can change without reloading, unlike Angular's build-time i18n,
 * which builds one app per language. All locale-aware formatting goes through Intl with the current
 * locale, so numbers, money and dates follow the language too.
 */
@Injectable({ providedIn: 'root' })
export class I18n {
  private readonly document = inject(DOCUMENT);
  private readonly current = signal<Language>('en');
  private readonly formats = new Map<string, Intl.NumberFormat | Intl.DateTimeFormat | Intl.RelativeTimeFormat>();

  readonly language = this.current.asReadonly();
  readonly dir = computed<Direction>(() => (this.current() === 'ar' ? 'rtl' : 'ltr'));
  readonly locale = computed(() => LOCALES[this.current()]);

  /** Switches the language, and with it the document's lang and dir (CSS uses logical properties). */
  use(language: Language): void {
    this.current.set(language);
    const html = this.document.documentElement;
    html.lang = language;
    html.dir = this.dir();
  }

  t(key: MessageKey, params?: TextParams): string {
    return interpolate(MESSAGES[this.current()][key] ?? EN[key], params);
  }

  /** For keys built at runtime (such as an API error code): the fallback is used for unknown keys. */
  translate(key: string, fallback: string, params?: TextParams): string {
    const text = (MESSAGES[this.current()] as Readonly<Record<string, string>>)[key];
    return interpolate(text ?? fallback, params);
  }

  /** Display only. A sign is shown when asked for: "+" for money in, "−" for money out. */
  money(amount: number, currency: string, sign?: 'in' | 'out'): string {
    const format = this.format(`money|${currency}|${sign ? 'always' : 'auto'}`, (locale) =>
      new Intl.NumberFormat(locale, { style: 'currency', currency, signDisplay: sign ? 'always' : 'auto' }),
    ) as Intl.NumberFormat;
    // Negating only flips the sign bit, so the displayed value stays exact.
    return format.format(sign === 'out' ? -amount : amount);
  }

  number(value: number): string {
    return (this.format('number', (locale) => new Intl.NumberFormat(locale)) as Intl.NumberFormat).format(value);
  }

  /** A timestamp from the API, in the user's time zone. */
  dateTime(iso: string, style: 'date' | 'dateTime' | 'time' = 'dateTime'): string {
    const options: Intl.DateTimeFormatOptions =
      style === 'date'
        ? { dateStyle: 'medium' }
        : style === 'time'
          ? { timeStyle: 'short' }
          : { dateStyle: 'medium', timeStyle: 'short' };
    return (this.format(`dt|${style}`, (locale) => new Intl.DateTimeFormat(locale, options)) as Intl.DateTimeFormat)
      .format(parseUtc(iso));
  }

  /** A calendar day from the API ("2030-01-31"), which is already a UTC day: shown without shifting it. */
  day(isoDay: string, style: 'short' | 'medium' = 'medium'): string {
    const options: Intl.DateTimeFormatOptions =
      style === 'short' ? { day: 'numeric', month: 'short', timeZone: 'UTC' } : { dateStyle: 'medium', timeZone: 'UTC' };
    return (this.format(`day|${style}`, (locale) => new Intl.DateTimeFormat(locale, options)) as Intl.DateTimeFormat)
      .format(new Date(`${isoDay}T00:00:00Z`));
  }

  /** "5 minutes ago", "yesterday", or the date when it is more than a week ago. */
  relative(iso: string, now = Date.now()): string {
    const seconds = Math.round((parseUtc(iso).getTime() - now) / 1000);
    const rtf = this.format(
      'relative',
      (locale) => new Intl.RelativeTimeFormat(locale, { numeric: 'auto' }),
    ) as Intl.RelativeTimeFormat;
    const abs = Math.abs(seconds);
    if (abs < 45) {
      return rtf.format(0, 'second');
    }
    if (abs < 45 * 60) {
      return rtf.format(Math.round(seconds / 60), 'minute');
    }
    if (abs < 22 * 3600) {
      return rtf.format(Math.round(seconds / 3600), 'hour');
    }
    const days = calendarDaysBetween(new Date(now), parseUtc(iso));
    return Math.abs(days) < 7 ? rtf.format(days, 'day') : this.dateTime(iso, 'date');
  }

  /** Heading for a group of transactions on the same local day: "Today", "Yesterday" or the date. */
  dayHeading(localDay: string, now = new Date()): string {
    const [year, month, day] = localDay.split('-').map(Number);
    const date = new Date(year, month - 1, day);
    const days = calendarDaysBetween(now, date);
    if (days === 0 || days === -1) {
      const rtf = this.format('relative', (locale) => new Intl.RelativeTimeFormat(locale, { numeric: 'auto' }));
      return capitalize((rtf as Intl.RelativeTimeFormat).format(days, 'day'));
    }
    const sameYear = year === now.getFullYear();
    const format = this.format(`heading|${sameYear}`, (locale) =>
      new Intl.DateTimeFormat(locale, {
        weekday: 'long',
        day: 'numeric',
        month: 'long',
        ...(sameYear ? {} : { year: 'numeric' }),
      }),
    ) as Intl.DateTimeFormat;
    return format.format(date);
  }

  private format<T extends Intl.NumberFormat | Intl.DateTimeFormat | Intl.RelativeTimeFormat>(
    name: string,
    create: (locale: string) => T,
  ): T {
    const locale = this.locale();
    const key = `${locale}|${name}`;
    let format = this.formats.get(key) as T | undefined;
    if (!format) {
      format = create(locale);
      this.formats.set(key, format);
    }
    return format;
  }
}

/** The API sends UTC times; one without a zone designator must not be read as local time. */
export function parseUtc(iso: string): Date {
  return new Date(/[zZ]|[+-]\d\d:?\d\d$/.test(iso) ? iso : `${iso}Z`);
}

/** The local calendar day of a timestamp, as "YYYY-MM-DD". */
export function localDayKey(iso: string): string {
  const date = parseUtc(iso);
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** Arabic-Indic and Persian digits typed on an Arabic keyboard become 0-9; "٫" becomes ".". */
export function normalizeDigits(value: string): string {
  return value
    .replace(/[\u0660-\u0669]/g, (d) => String(d.charCodeAt(0) - 0x0660))
    .replace(/[\u06f0-\u06f9]/g, (d) => String(d.charCodeAt(0) - 0x06f0))
    .replace(/\u066b/g, '.')
    .replace(/\u066c/g, '');
}

function calendarDaysBetween(from: Date, to: Date): number {
  const start = Date.UTC(from.getFullYear(), from.getMonth(), from.getDate());
  const end = Date.UTC(to.getFullYear(), to.getMonth(), to.getDate());
  return Math.round((end - start) / 86_400_000);
}

function interpolate(text: string, params?: TextParams): string {
  return params ? text.replace(/\{(\w+)\}/g, (match, name: string) => String(params[name] ?? match)) : text;
}

function capitalize(text: string): string {
  return text.charAt(0).toLocaleUpperCase() + text.slice(1);
}

function pad(value: number): string {
  return String(value).padStart(2, '0');
}

/**
 * {{ 'nav.dashboard' | t }}. Not pure: it reads the language signal, so the template updates when
 * the language changes even though the key does not.
 */
@Pipe({ name: 't', pure: false })
export class TranslatePipe implements PipeTransform {
  private readonly i18n = inject(I18n);

  transform(key: MessageKey, params?: TextParams): string {
    return this.i18n.t(key, params);
  }
}
