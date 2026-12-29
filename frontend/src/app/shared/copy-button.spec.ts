import { TestBed } from '@angular/core/testing';
import { CopyButton } from './copy-button';

describe('CopyButton', () => {
  async function render() {
    const fixture = TestBed.createComponent(CopyButton);
    fixture.componentRef.setInput('value', 'full-id');
    fixture.componentRef.setInput('label', 'payment ID');
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    return { fixture, element, button: element.querySelector('button')! };
  }

  it('copies the full value and says so', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    const { fixture, element, button } = await render();

    button.click();
    await fixture.whenStable();

    expect(button.getAttribute('aria-label')).toBe('Copy payment ID');
    expect(writeText).toHaveBeenCalledWith('full-id');
    expect(element.textContent).toContain('Copied');
  });

  it('does not claim success when the clipboard is refused', async () => {
    const writeText = vi.fn().mockRejectedValue(new Error('denied'));
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    const { fixture, element, button } = await render();

    button.click();
    await fixture.whenStable();

    expect(element.textContent).not.toContain('Copied');
  });
});
