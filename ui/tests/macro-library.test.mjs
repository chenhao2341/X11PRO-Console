import assert from 'node:assert/strict'
import { test } from 'node:test'
import { macroLibraryRows, versionFamily, bindingLabels } from '../src/lib/macroLibrary.ts'

test('空文件夹与自定义排序保留，搜索备注只显示匹配分组', () => {
  const macros = [{ name: 'A', pack: 'B', note: '临时' }, { name: 'C', pack: 'D' }]
  const folders = [{ name: 'E', pinned: true }, { name: 'B' }, { name: 'D' }]
  const rows = (q, flat = false) => macroLibraryRows(macros, q, '__all__', new Set(), folders, flat)
  assert.deepEqual(rows('').map(r => r.name), ['E', 'B', 'D'])
  assert.deepEqual(rows('临时').map(r => r.name), ['B'])
  assert.deepEqual(rows('', true).map(r => r.macro.name), ['A', 'C'])
})

test('只识别已知的版本后缀，并核对每个方案的绑定', () => {
  assert.equal(versionFamily('Ctrl (导入 12)'), versionFamily('Ctrl'))
  assert.notEqual(versionFamily('Ctrl (测试 12)'), versionFamily('Ctrl'))
  assert.deepEqual(bindingLabels('A', [{ name: '默认', bindings: [] }, { name: '工作', bindings: ['', 'A'] }]), ['工作 · 后退侧键'])
})

test('宏包初始收起，展开后按导入时间倒序显示单条宏', () => {
  const macros = [
    { name: '复制', category: '' },
    { name: '旧宏', category: 'CF', pack: 'CF鼠标宏2' },
    { name: '新宏', category: 'CF', pack: 'CF鼠标宏2' },
  ]
  assert.deepEqual(macroLibraryRows(macros, '', '__all__', new Set()).map(row => row.key), [
    'pack:CF鼠标宏2', 'macro:复制',
  ])
  assert.deepEqual(macroLibraryRows(macros, '', '__all__', new Set(['CF鼠标宏2'])).map(row => row.key), [
    'pack:CF鼠标宏2', 'macro:新宏', 'macro:旧宏', 'macro:复制',
  ])
  assert.equal(macroLibraryRows(macros, '新宏', 'CF', new Set())[0].count, 1)
})
