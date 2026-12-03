import assert from 'node:assert/strict'
import { test } from 'node:test'
import { filterDiagnosticLogs, formatUptime } from '../src/lib/diagnostics.ts'

test('日志按最新事件排列，等级与关键词同时生效', () => {
  const logs = [
    { id: 1, level: 'warn', category: 'hid', time: '14:00:01', message: '设备回复超时' },
    { id: 3, level: 'info', category: 'battery', time: '14:00:03', message: '电量 60%' },
    { id: 2, level: 'warn', category: 'battery', time: '14:00:02', message: '电量回复格式异常' },
  ]
  assert.deepEqual(filterDiagnosticLogs(logs, 'all', '').map(({ id }) => id), [3, 2, 1])
  assert.deepEqual(filterDiagnosticLogs(logs, 'warn', ' 电量 ').map(({ id }) => id), [2])
  assert.deepEqual(filterDiagnosticLogs(logs, 'all', 'HiD').map(({ id }) => id), [1])
  assert.deepEqual(filterDiagnosticLogs(logs, 'error', '').map(({ id }) => id), [])
  assert.deepEqual(logs.map(({ id }) => id), [1, 3, 2])
})

test('本机运行时间跨过一小时和一天时仍可读', () => {
  assert.equal(formatUptime(0), '0 秒')
  assert.equal(formatUptime(3671), '1 小时 1 分 11 秒')
  assert.equal(formatUptime(90120), '1 天 1 小时 2 分')
})
