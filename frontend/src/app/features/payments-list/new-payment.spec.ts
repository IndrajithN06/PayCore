import { toPaise } from './rupees';

describe('toPaise', () => {
  it('converts rupees to whole paise exactly', () => {
    expect(toPaise('2000')).toBe(200000);
    expect(toPaise('0.01')).toBe(1);
    expect(toPaise('19.9')).toBe(1990);
    expect(toPaise('1.15')).toBe(115);
  });

  it('rejects anything that is not an exact positive amount', () => {
    for (const text of ['', '0', '-1', '1.005', '1,000', 'abc', '1e3', '99999999999999']) {
      expect(toPaise(text)).toBeNull();
    }
  });
});
