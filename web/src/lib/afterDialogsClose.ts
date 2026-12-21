/**
 * Runs `then` once no modal dialog is left on the page and the page is visible to screen readers again (or after a
 * second at most). Leaving a page while a Fluent dialog is open, or still closing, leaves the next page hidden.
 */
export function afterDialogsClose(then: () => void, timeoutMs = 1000): void {
  const started = performance.now()
  const check = () => {
    const settled = !document.querySelector('[aria-modal="true"], body > [aria-hidden="true"]:not([data-tabster-dummy])')
    if (settled || performance.now() - started > timeoutMs) then()
    else requestAnimationFrame(check)
  }
  requestAnimationFrame(check)
}
