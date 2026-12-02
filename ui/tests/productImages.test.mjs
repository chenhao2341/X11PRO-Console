import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import test from 'node:test'
import { productColors, productImage, resolveProductColor } from '../src/lib/productImages.ts'

test('颜色偏好接受三种外壳颜色，旧值或无存储时选用橙色', () => {
  assert.deepEqual(productColors.map(({ id }) => id), ['black', 'white', 'orange'])
  for (const { id } of productColors) assert.equal(resolveProductColor(id), id)
  for (const invalid of [null, undefined, 'graphite', '', 'ORANGE']) {
    assert.equal(resolveProductColor(invalid), 'orange')
  }
})

test('三款颜色各提供独立的俯视图和斜视图，且可随发布包离线使用', () => {
  const images = productColors.flatMap(({ id }) => [productImage(id, 'top'), productImage(id, 'angle')])
  assert.equal(new Set(images).size, 6)
  for (const src of images) {
    assert.match(src, /^\/products\/x11pro\/[a-z]+-(?:top|angle)\.webp$/)
    const file = readFileSync(new URL('../public' + src, import.meta.url))
    assert.equal(file.toString('ascii', 8, 12), 'WEBP')
    assert.equal(file.toString('ascii', 12, 16), 'VP8X')
    assert.ok(file[20] & 0x10, src + ' includes an alpha channel')
  }
})
