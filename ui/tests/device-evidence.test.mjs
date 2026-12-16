import assert from 'node:assert/strict'
import { test } from 'node:test'
import { batteryDisplay, bluetoothConfigEvidence, describeConnection, hardwareMetrics } from '../src/lib/deviceEvidence.ts'

test('蓝牙当前值只接受带有来源和时间的硬件读回', () => {
  const device = { connected: true, connectionKind: 'Bluetooth', battery: 77, batteryStatus: 'WindowsCached',
    batteryReadAt: 'old', activeStage: 0, dpis: [1500], hertz: 1000,
    bluetooth: { state: 'Connected', measuredCpi: 800, measuredHz: 128, link: { intervalMs: 7.5 } } }
  const empty = { dpi: null, hz: null, percent: null }
  assert.deepEqual(hardwareMetrics(device), empty)
  device.batteryStatus = 'Reported'
  assert.deepEqual(hardwareMetrics(device), empty)
  device.bluetooth.batteryCharacteristic = '2BED'
  device.battery = 0
  assert.deepEqual(hardwareMetrics(device), { ...empty, percent: 0 })
  assert.deepEqual(hardwareMetrics({ ...device, batteryReadAt: null }), empty)
  assert.deepEqual(hardwareMetrics({ ...device, connected: false }), empty)
  assert.deepEqual(hardwareMetrics({ ...device, connectionKind: 'Receiver', bluetooth: null }),
    { dpi: 1500, hz: 1000, percent: 0 })
})

test('HID 集合未知、实际缺失与发现未验证接口分别呈现', () => {
  const ble = { state: 'Connected' }
  assert.match(bluetoothConfigEvidence(ble), /尚未确认/)
  ble.hid = [{ page: 1, usage: 2 }, { page: 1, usage: 6 }, { page: 12, usage: 1 }]
  assert.match(bluetoothConfigEvidence(ble), /未发现/)
  ble.hid.push({ page: 0xff01, usage: 0x10 })
  assert.match(bluetoothConfigEvidence(ble), /尚未验证/)
})

test('只在当前有效电量偏低时给出低电量提示', () => {
  assert.deepEqual(batteryDisplay({ connected: true, battery: 0, previousBattery: null }),
    { percent: 0, previous: false, cached: false, low: true })
  assert.deepEqual(batteryDisplay({ connected: true, battery: 15, previousBattery: null }),
    { percent: 15, previous: false, cached: false, low: true })
  assert.deepEqual(batteryDisplay({ connected: true, battery: 16, previousBattery: 10 }),
    { percent: 16, previous: false, cached: false, low: false })
  assert.deepEqual(batteryDisplay({ connected: true, battery: null, previousBattery: 7 }),
    { percent: 7, previous: true, cached: false, low: false })
  assert.deepEqual(batteryDisplay({ connected: false, battery: null, previousBattery: 7 }),
    { percent: null, previous: false, cached: false, low: false })
  assert.deepEqual(batteryDisplay({ connected: true, battery: 7, previousBattery: null, batteryStatus: 'WindowsCached' }),
    { percent: 7, previous: false, cached: true, low: false })
})

test('枚举、实际输入和配置权限独立呈现', () => {
  assert.deepEqual(describeConnection('Bluetooth', {
    connectionKind: 'ReceiverOffline', connected: false, canWrite: false,
    input: { interfaces: ['Receiver', 'Bluetooth'], recentKind: null, recentAt: null },
  }), { windows: '已枚举输入接口', configuration: '等待 Windows 确认' })
  assert.deepEqual(describeConnection('Bluetooth', {
    connectionKind: 'Bluetooth', connected: true, canWrite: false,
    bluetooth: { state: 'Connected', gattStatus: 'Success' },
    input: { interfaces: ['Receiver', 'Bluetooth'], recentKind: null, recentAt: null },
  }), { windows: '已枚举输入接口', configuration: '已连接 · 已读取服务' })
  assert.deepEqual(describeConnection('Receiver', {
    connectionKind: 'ReceiverOffline', connected: false, canWrite: false,
    input: { interfaces: ['Receiver'], recentKind: 'Receiver', recentAt: 'now' },
  }), { windows: '已枚举输入接口', configuration: '接收器在位，鼠标暂未响应' })
  assert.equal(describeConnection('Wired', {
    connectionKind: 'Wired', connected: true, canWrite: false,
    input: { interfaces: null, recentKind: null, recentAt: null },
  }).configuration, '参数已读回')
})
