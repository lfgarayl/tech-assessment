import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { formatMoney, formatMoneyTyping, MoneyInputDirective, parseMoney } from './money-input';

describe('money mask', () => {
  it('groups thousands with commas while typing', () => {
    expect(formatMoneyTyping('1500000')).toBe('1,500,000');
    expect(formatMoneyTyping('1,5000,00')).toBe('1,500,000');
    expect(formatMoneyTyping('999')).toBe('999');
  });

  it('keeps one dot and at most 2 decimals', () => {
    expect(formatMoneyTyping('10000.5')).toBe('10,000.5');
    expect(formatMoneyTyping('10000.555')).toBe('10,000.55');
    expect(formatMoneyTyping('1.2.3')).toBe('1.23');
    expect(formatMoneyTyping('.5')).toBe('0.5');
  });

  it('drops letters, spaces and leading zeros', () => {
    expect(formatMoneyTyping('ab 12x3')).toBe('123');
    expect(formatMoneyTyping('000250')).toBe('250');
  });

  it('parses the shown text to a number, or null when empty', () => {
    expect(parseMoney('1,500,000.25')).toBe(1500000.25);
    expect(parseMoney('')).toBeNull();
    expect(parseMoney('.')).toBeNull();
  });

  it('formats a value with 2 decimals', () => {
    expect(formatMoney(2000000)).toBe('2,000,000.00');
    expect(formatMoney(10000.5)).toBe('10,000.50');
    expect(formatMoney(null)).toBe('');
  });
});

@Component({
  imports: [ReactiveFormsModule, MoneyInputDirective],
  template: `<input appMoneyInput [formControl]="control" />`,
})
class HostComponent {
  readonly control = new FormControl<number | null>(null);
}

describe('money input in a form', () => {
  function render() {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
    return { fixture, input, control: fixture.componentInstance.control };
  }

  it('is a text input with a decimal keyboard', () => {
    const { input } = render();
    expect(input.type).toBe('text');
    expect(input.getAttribute('inputmode')).toBe('decimal');
  });

  it('typing shows grouped text and gives the form a number', () => {
    const { input, control } = render();
    input.value = '1234567.8';
    input.dispatchEvent(new Event('input'));
    expect(input.value).toBe('1,234,567.8');
    expect(control.value).toBe(1234567.8);
  });

  it('blur completes 2 decimals and marks the field touched', () => {
    const { input, control } = render();
    input.value = '250000';
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
    expect(input.value).toBe('250,000.00');
    expect(control.touched).toBe(true);
  });

  it('a value set by the form is shown formatted, and reset empties it', () => {
    const { input, control } = render();
    control.setValue(400000);
    expect(input.value).toBe('400,000.00');
    control.reset();
    expect(input.value).toBe('');
  });

  it('clearing the field gives null', () => {
    const { input, control } = render();
    control.setValue(400000);
    input.value = '';
    input.dispatchEvent(new Event('input'));
    expect(control.value).toBeNull();
  });
});
