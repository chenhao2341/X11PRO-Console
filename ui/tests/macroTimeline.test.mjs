import test from 'node:test'
import assert from 'node:assert/strict'
import { projectMacroTimeline, summarizeMacro } from '../src/types/driver.ts'

test('时间轴只累计显式有效等待，并保留实际动作顺序与索引', () => {
  const projection = projectMacroTimeline(['按下 Ctrl', '等待 30', '按键 C', '', '等待 +0020', '松开 Ctrl'])
  assert.equal(projection.explicitWaitMs, 50)
  assert.deepEqual(projection.items.map(({ index, elapsedMs, waitMs, lane }) => [index, elapsedMs, waitMs, lane]), [
    [0, 0, null, 'keyboard'],
    [1, 0, 30, 'wait'],
    [2, 30, null, 'keyboard'],
    [4, 30, 20, 'wait'],
    [5, 50, null, 'keyboard'],
  ])
})

test('无效及 JS 特有数字格式不会进入显式时间刻度', () => {
  const lines = ['等待 0', '等待 1e3', '等待 0x20', '等待 1.5', '等待 65536', '等待\u00a0200', '等待\t65535', '新种类 参数']
  const projection = projectMacroTimeline(lines)
  assert.equal(projection.explicitWaitMs, 65535)
  assert.deepEqual(projection.items.map(({ waitMs, lane }) => [waitMs, lane]), [
    [null, 'unknown'], [null, 'unknown'], [null, 'unknown'], [null, 'unknown'],
    [null, 'unknown'], [null, 'unknown'], [65535, 'wait'], [null, 'unknown'],
  ])
  assert.deepEqual(summarizeMacro(lines), { count: 8, totalDelayMs: 65535 })
})

test('点击、位移和动作密集的零等待序列按事件展示，运行时长仍未知', () => {
  const projection = projectMacroTimeline(['点击 左键', '移动 4 -2', '鼠标松开 左键', '按键 A'])
  assert.equal(projection.explicitWaitMs, 0)
  assert.deepEqual(projection.items.map(({ elapsedMs, waitMs, lane }) => [elapsedMs, waitMs, lane]), [
    [0, null, 'mouse'], [0, null, 'mouse'], [0, null, 'mouse'], [0, null, 'keyboard'],
  ])
  assert.deepEqual(projectMacroTimeline([]), { explicitWaitMs: 0, items: [] })
})
