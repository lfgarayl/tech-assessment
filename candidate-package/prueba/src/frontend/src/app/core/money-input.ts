import { Directive, ElementRef, forwardRef, inject } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

const MAX_INTEGER_DIGITS = 12;

/**
 * Formats money while typing: comma between thousands, dot for decimals, at most 2 decimals
 * (1,234,567.89). Anything other than digits and the first dot is dropped.
 */
export function formatMoneyTyping(raw: string): string {
  const s = raw.replace(/[^\d.]/g, '');
  const dot = s.indexOf('.');
  let int = (dot >= 0 ? s.slice(0, dot) : s).replace(/^0+(?=\d)/, '').slice(0, MAX_INTEGER_DIGITS);
  const dec = dot >= 0 ? s.slice(dot + 1).replace(/\./g, '').slice(0, 2) : null;
  if (int === '' && dec !== null) int = '0';
  const grouped = int.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
  return dec === null ? grouped : `${grouped}.${dec}`;
}

/** Number shown by the field, or null when it is empty. */
export function parseMoney(text: string): number | null {
  const s = text.replace(/,/g, '');
  if (s === '' || s === '.') return null;
  const n = Number(s);
  return Number.isFinite(n) ? n : null;
}

/** Full display form with 2 decimals, used on blur and when the form sets a value. */
export function formatMoney(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '';
  return value.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

/** Number of digits and dots before position `pos`: used to keep the caret in place after formatting. */
function significantBefore(text: string, pos: number): number {
  return text.slice(0, pos).replace(/[^\d.]/g, '').length;
}

function positionAfter(text: string, count: number): number {
  if (count === 0) return 0;
  let seen = 0;
  for (let i = 0; i < text.length; i++) {
    if (/[\d.]/.test(text[i]) && ++seen === count) return i + 1;
  }
  return text.length;
}

/** Money mask for a text input in a reactive form. The form control holds a number (or null). */
@Directive({
  selector: 'input[appMoneyInput]',
  host: {
    type: 'text',
    inputmode: 'decimal',
    autocomplete: 'off',
    '(input)': 'onInput()',
    '(blur)': 'onBlur()',
  },
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => MoneyInputDirective), multi: true }],
})
export class MoneyInputDirective implements ControlValueAccessor {
  private readonly input = inject<ElementRef<HTMLInputElement>>(ElementRef).nativeElement;
  private onChange: (value: number | null) => void = () => {};
  private onTouched: () => void = () => {};

  writeValue(value: number | null): void {
    this.input.value = formatMoney(value);
  }

  registerOnChange(fn: (value: number | null) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(disabled: boolean): void {
    this.input.disabled = disabled;
  }

  protected onInput(): void {
    const raw = this.input.value;
    const caret = this.input.selectionStart ?? raw.length;
    const keep = significantBefore(raw, caret);
    const formatted = formatMoneyTyping(raw);
    this.input.value = formatted;
    const pos = positionAfter(formatted, keep);
    if (document.activeElement === this.input) this.input.setSelectionRange(pos, pos);
    this.onChange(parseMoney(formatted));
  }

  protected onBlur(): void {
    const value = parseMoney(this.input.value);
    if (value !== null) this.input.value = formatMoney(value);
    this.onTouched();
  }
}
