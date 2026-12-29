/**
 * Reads what someone typed as rupees and returns whole paise, using no
 * fractions on the way. Returns null if it is not an exact, positive amount.
 */
export function toPaise(text: string): number | null {
  const match = /^(\d{1,13})(?:\.(\d{1,2}))?$/.exec(text.trim());
  if (!match) {
    return null;
  }
  const paise = Number(match[1]) * 100 + Number((match[2] ?? '').padEnd(2, '0'));

  return paise > 0 && Number.isSafeInteger(paise) ? paise : null;
}
