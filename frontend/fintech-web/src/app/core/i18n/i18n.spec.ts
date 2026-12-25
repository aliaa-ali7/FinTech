import { TestBed } from '@angular/core/testing';
import { I18n, normalizeDigits, parseUtc } from './i18n';
import { AR } from './messages-ar';
import { EN } from './messages-en';

describe('I18n', () => {
  let i18n: I18n;

  beforeEach(() => {
    i18n = TestBed.inject(I18n);
  });

  afterEach(() => i18n.use('en'));

  it('is English and left to right by default', () => {
    expect(i18n.language()).toBe('en');
    expect(i18n.dir()).toBe('ltr');
    expect(i18n.t('nav.dashboard')).toBe('Dashboard');
  });

  it('fills in parameters', () => {
    expect(i18n.t('open.done', { currency: 'USD' })).toBe('Your USD account is open');
  });

  it('switches the texts, the direction and the html attributes', () => {
    i18n.use('ar');

    expect(i18n.t('nav.dashboard')).toBe(AR['nav.dashboard']);
    expect(i18n.dir()).toBe('rtl');
    expect(document.documentElement.lang).toBe('ar');
    expect(document.documentElement.dir).toBe('rtl');
  });

  it('has an Arabic text for every key', () => {
    const missing = Object.keys(EN).filter((key) => !(AR as Record<string, string>)[key]?.trim());
    expect(missing).toEqual([]);
  });

  it('formats money for the language, with a sign for money in and out', () => {
    expect(i18n.money(1234.5, 'USD')).toBe('$1,234.50');
    expect(i18n.money(30, 'USD', 'in')).toBe('+$30.00');
    expect(i18n.money(30, 'USD', 'out')).toBe('-$30.00');

    i18n.use('ar');
    const arabic = i18n.money(1234.5, 'USD');
    expect(arabic).toMatch(/[\u0660-\u0669]/); // Arabic-Indic digits
    // Arabic thousands separator dropped, Arabic decimal point read as ".": the same value.
    expect(normalizeDigits(arabic)).toContain('1234.50');
  });

  it('keeps an API day on that day, whatever the time zone', () => {
    expect(i18n.day('2030-01-31', 'medium')).toBe('Jan 31, 2030');
  });

  it('describes recent times relatively', () => {
    const now = Date.parse('2030-01-01T12:00:00Z');
    expect(i18n.relative('2030-01-01T11:55:00Z', now)).toBe('5 minutes ago');
    expect(i18n.relative('2030-01-01T09:00:00Z', now)).toBe('3 hours ago');
  });
});

describe('i18n helpers', () => {
  it('reads a timestamp without a zone as UTC', () => {
    expect(parseUtc('2030-01-01T10:00:00').toISOString()).toBe('2030-01-01T10:00:00.000Z');
    expect(parseUtc('2030-01-01T10:00:00+02:00').toISOString()).toBe('2030-01-01T08:00:00.000Z');
  });

  it('turns Arabic-Indic digits and the Arabic decimal point into plain ones', () => {
    expect(normalizeDigits('١٢٣٫٥٠')).toBe('123.50');
    expect(normalizeDigits('۴۵')).toBe('45');
  });
});
