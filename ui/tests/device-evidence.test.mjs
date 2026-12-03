import assert from 'node:assert/strict'
import { test } from 'node:test'
import { batteryDisplay, describeConnection } from '../src/lib/deviceEvidence.ts'

test('只在当前有效电量偏低时给出低电量提示', () => {
  assert.deepEqual(batteryDisplay({ connected: true, battery: 0, previousBattery: null }),
    { percent: 0, previous: false, low: true })
  assert.deepEqual(batteryDisplay({ connected: true, battery: 15, previousBattery: null }),
    { percent: 15, previous: false, low: true })
  assert.deepEqual(batteryDisplay({ connected: true, battery: 16, previousBattery: 10 }),
    { percent: 16, previous: false, low: false })
  assert.deepEqual(batteryDisplay({ connected: true, battery: null, previousBattery: 7 }),
    { percent: 7, previous: true, low: false })
  assert.deepEqual(batteryDisplay({ connected: false, battery: null, previousBattery: 7 }),
    { percent: null, previous: false, low: false })
})

test('枚举、实际输入和配置权限独立呈现', () => {
  assert.deepEqual(describeConnection('Bluetooth', {
    connectionKind: 'ReceiverOffline', connected: false, canWrite: false,
    input: { interfaces: ['Receiver', 'Bluetooth'], recentKind: null, recentAt: null },
  }), { windows: '已枚举输入接口', configuration: '等待协议验证' })
  assert.deepEqual(describeConnection('Receiver', {
    connectionKind: 'ReceiverOffline', connected: false, canWrite: false,
    input: { interfaces: ['Receiver'], recentKind: 'Receiver', recentAt: 'now' },
  }), { windows: '已收到鼠标输入', configuration: '接收器在位，鼠标暂未响应' })
  assert.equal(describeConnection('Wired', {
    connectionKind: 'Wired', connected: true, canWrite: false,
    input: { interfaces: null, recentKind: null, recentAt: null },
  }).configuration, '参数已读回')
})
