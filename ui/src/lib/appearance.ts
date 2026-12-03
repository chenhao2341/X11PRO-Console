export const appearances = [
  { id: 'black', label: '曜石黑' },
  { id: 'light', label: '白色' },
  { id: 'graphite', label: '石墨绿' },
] as const

export type Appearance = (typeof appearances)[number]['id']

const storageKey = 'x11pro.appearance'
let paletteFrame = 0

export function isAppearance(value: unknown): value is Appearance {
  return appearances.some((appearance) => appearance.id === value)
}

export function readAppearance(): Appearance {
  try {
    const saved = localStorage.getItem(storageKey)
    if (isAppearance(saved)) return saved
  } catch {
    // The window can still be themed when browser storage is unavailable.
  }
  return 'black'
}

export function applyAppearance(appearance: Appearance, persist = false) {
  const root = document.documentElement
  if (persist && root.dataset.theme !== appearance) {
    root.dataset.applyingTheme = ''
    cancelAnimationFrame(paletteFrame)
    paletteFrame = requestAnimationFrame(() => {
      paletteFrame = requestAnimationFrame(() => { delete root.dataset.applyingTheme })
    })
  }
  root.dataset.theme = appearance
  root.classList.toggle('dark', appearance !== 'light')
  if (persist) {
    try { localStorage.setItem(storageKey, appearance) }
    catch { /* Apply the theme for this window even without storage. */ }
  }
}
