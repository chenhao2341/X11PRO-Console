import type { DeviceReadingDto, MouseConnection } from '../types/driver'

export const connectionLabels = {
  Receiver: '2.4G 接收器',
  Wired: 'USB 有线',
  Bluetooth: '蓝牙 HID',
} satisfies Record<MouseConnection, string>

type BatteryReading = Pick<DeviceReadingDto, 'connected' | 'battery' | 'previousBattery'>

export function batteryDisplay(device: BatteryReading) {
  const current = device.connected ? device.battery : null
  const previous = device.connected && current === null ? device.previousBattery : null
  return { percent: current ?? previous, previous: previous !== null, low: current !== null && current <= 15 }
}

type ConnectionReading = Pick<DeviceReadingDto, 'connected' | 'connectionKind' | 'canWrite' | 'input'>

export function describeConnection(kind: MouseConnection, device: ConnectionReading) {
  const { interfaces, recentKind } = device.input
  const windows = recentKind === kind ? '已收到鼠标输入' :
    interfaces === null ? '等待 Windows 枚举' : interfaces.includes(kind) ? '已枚举输入接口' : '未枚举到输入接口'
  let configuration = '当前无参数读回'
  if (device.connected && device.connectionKind === kind) {
    configuration = device.canWrite ? '参数已读回，可写入' : '参数已读回'
  } else if (kind === 'Receiver' && device.connectionKind === 'ReceiverOffline') {
    configuration = '接收器在位，鼠标暂未响应'
  } else if (kind === 'Bluetooth') {
    configuration = '等待协议验证'
  }
  return { windows, configuration }
}

const localClock = new Intl.DateTimeFormat('zh-CN', { hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false })

export function timeLabel(timestamp: string | null | undefined) {
  const value = timestamp ? Date.parse(timestamp) : NaN
  return Number.isFinite(value) ? localClock.format(value) : '—'
}
