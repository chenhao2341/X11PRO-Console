export const productColors = [
  { id: 'black', label: '黑色' },
  { id: 'white', label: '白色' },
  { id: 'orange', label: '橙色' },
] as const

export type ProductColor = (typeof productColors)[number]['id']
export type ProductView = 'top' | 'angle'
const storageKey = 'x11pro.productColor'

export function resolveProductColor(value: unknown): ProductColor {
  return productColors.find(({ id }) => id === value)?.id ?? 'orange'
}

export function readProductColor(): ProductColor {
  try { return resolveProductColor(localStorage.getItem(storageKey)) }
  catch { return resolveProductColor(null) }
}

export function saveProductColor(value: ProductColor) {
  try { localStorage.setItem(storageKey, value) }
  catch { /* The in-window selection still works without persistent storage. */ }
}

export function productImage(color: ProductColor, view: ProductView) {
  return '/products/x11pro/' + color + '-' + view + '.webp'
}

export function productImageAlt(color: ProductColor, view: ProductView) {
  const label = productColors.find(({ id }) => id === color)?.label
  return 'X11PRO ' + label + '款' + (view === 'top' ? '俯视实物图' : '斜视实物图')
}
