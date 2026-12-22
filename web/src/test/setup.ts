import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterEach, vi } from 'vitest'

// Whole-app tests render Fluent UI in jsdom, which is slow on a busy CI runner: allow 3 s for things to appear.
configure({ asyncUtilTimeout: 3000 })

// jsdom lacks these browser features, which Fluent UI and the theme switch use.
if (!window.matchMedia) {
  Object.defineProperty(window, 'matchMedia', {
    writable: true,
    value: (query: string) => ({
      matches: false,
      media: query,
      onchange: null,
      addEventListener: () => {},
      removeEventListener: () => {},
      addListener: () => {},
      removeListener: () => {},
      dispatchEvent: () => false,
    }),
  })
}

if (!('ResizeObserver' in window)) {
  class ResizeObserverStub {
    observe() {}
    unobserve() {}
    disconnect() {}
  }
  Object.defineProperty(window, 'ResizeObserver', { writable: true, value: ResizeObserverStub })
}

afterEach(() => {
  cleanup()
  localStorage.clear()
  sessionStorage.clear()
  vi.restoreAllMocks()
})

// jsdom does no layout: every `offsetParent` is null and the body has no size, so Fluent takes every field for
// invisible. It then focuses a dialog itself instead of its first field, never treats the dialog as active, and hides
// it from screen readers 250 ms later. In a browser the first field gets the focus.
Object.defineProperty(HTMLElement.prototype, 'offsetParent', {
  configurable: true,
  get(this: HTMLElement) {
    return this.parentElement
  },
})
document.body.getBoundingClientRect = () => new DOMRect(0, 0, 1024, 768)
