import { Pipe, PipeTransform } from '@angular/core';

const grouping = new Intl.NumberFormat('en-IN');

/**
 * Formats a whole number of paise as rupees. It splits with whole-number
 * arithmetic, so no amount is rounded. Other currencies are shown in their
 * smallest unit, because we do not know how many decimals they use.
 */
export function formatMoney(minorUnits: number, currency = 'INR'): string {
  if (currency !== 'INR') {
    return `${currency} ${minorUnits} (minor units)`;
  }

  const sign = minorUnits < 0 ? '-' : '';
  const absolute = Math.abs(minorUnits);
  const paise = absolute % 100;
  const rupees = (absolute - paise) / 100;

  return `${sign}₹${grouping.format(rupees)}.${String(paise).padStart(2, '0')}`;
}

@Pipe({ name: 'money' })
export class MoneyPipe implements PipeTransform {
  transform(minorUnits: number, currency = 'INR'): string {
    return formatMoney(minorUnits, currency);
  }
}
