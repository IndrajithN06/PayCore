import { formatMoney } from './money';

describe('formatMoney', () => {
  it('shows paise as rupees with Indian grouping', () => {
    expect(formatMoney(0)).toBe('₹0.00');
    expect(formatMoney(5)).toBe('₹0.05');
    expect(formatMoney(200000)).toBe('₹2,000.00');
    expect(formatMoney(1234567890)).toBe('₹1,23,45,678.90');
    expect(formatMoney(-150)).toBe('-₹1.50');
  });

  it('keeps every paisa at the largest amount the API accepts', () => {
    expect(formatMoney(9007199254740991)).toBe('₹9,00,71,99,25,47,409.91');
  });

  it('does not present another currency as rupees', () => {
    expect(formatMoney(500, 'USD')).toBe('USD 500 (minor units)');
  });
});
