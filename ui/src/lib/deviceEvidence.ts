import type { DeviceProbeDto, DeviceReadingDto, MouseConnection, SensorReportFields } from '../types/driver'

export const connectionLabels = {
  Receiver: '2.4G 接收器',
  Wired: 'USB 有线',
  Bluetooth: '低功耗蓝牙',
} satisfies Record<MouseConnection, string>

export const connectionLimits = {
  Receiver: '已验证的 2.1.7 接收器支持 DPI、回报率和电量读回。充电状态待实测。',
  Wired: '匹配的厂商接口可尝试只读固件与性能参数。有线电量和参数写入待实机验证。',
  Bluetooth: '标准电量取自 180F。板载 DPI 和设定回报率需要厂商配置通道。',
} satisfies Record<MouseConnection, string>

export const probeLabels: Record<DeviceProbeDto['result'], string> = {
  Success: '参数读取成功',
  ReceiverOffline: '接收器存在，鼠标未响应',
  NotDetected: '未发现配置接口',
  Ambiguous: '检测到多个配置接口',
  Timeout: '设备回复超时',
  IoError: '设备通信中断',
  InvalidReply: '设备配置回复无效',
  Interrupted: '读取期间连接发生变化',
  Deferred: '离开前台，读取已停止',
  Unexpected: '读取失败',
  BluetoothConnected: 'Windows 已确认蓝牙连接',
  BluetoothPaired: '蓝牙已配对，等待鼠标',
  BluetoothDetected: '已识别蓝牙输入，等待 Windows 确认',
  BluetoothAmbiguous: '检测到多个蓝牙接口',
}

export const batteryLabels: Record<DeviceReadingDto['batteryStatus'], string> = {
  NotRead: '暂无电量数据',
  Reported: '设备原始百分比',
  Timeout: '电量查询超时',
  InvalidReply: '电量回复格式异常',
  IoError: '电量查询通信失败',
  WindowsCached: 'Windows 缓存电量',
  NotExposed: '设备未公开蓝牙电量服务',
  NotReadable: '蓝牙电量服务不可读',
  Unavailable: '暂未取得蓝牙电量',
}

export function bluetoothGattLabel(status: string) {
  switch (status) {
    case 'Success': return '已读取服务'
    case 'AccessDenied': return 'Windows 拒绝访问'
    case 'Timeout': return '查询超时'
    case 'Unreachable': return '设备暂不可达'
    case 'ProtocolError': return '设备回复协议错误'
    case 'NotRead': return '等待读取'
    default: return '暂无法读取服务'
  }
}

const bluetoothServices: Record<string, string> = {
  '00001800-0000-1000-8000-00805f9b34fb': '通用访问',
  '00001801-0000-1000-8000-00805f9b34fb': '通用属性',
  '0000180a-0000-1000-8000-00805f9b34fb': '设备信息',
  '0000180f-0000-1000-8000-00805f9b34fb': '电量',
  '00001812-0000-1000-8000-00805f9b34fb': '鼠标输入',
  '02f00000-0000-0000-0000-00000000fe00': '富芮坤 OTA',
}

export function bluetoothServiceLabel(uuid: string) {
  return bluetoothServices[uuid.toLowerCase()] ?? uuid
}

const advancedFields = [
  ['lod', '抬升距离（LOD）'], ['lightMode', '灯效模式'], ['sleep', '休眠'],
  ['keyResponse', '按键响应'], ['sensorFlags', '传感器标志'], ['highSpeed', '高速模式'],
  ['scroll', '滚轮标志'], ['wakeAndLight', '唤醒与指示灯标志'],
] as const satisfies ReadonlyArray<readonly [keyof SensorReportFields, string]>

export function advancedReadings(device: Pick<DeviceReadingDto, 'connected' | 'sensorFields'>) {
  const fields = device.sensorFields
  if (!device.connected || !fields) return []
  return advancedFields.map(([key, label]) => ({
    label, raw: '0x' + fields[key].toString(16).padStart(2, '0').toUpperCase(),
  }))
}

type BatteryReading = Pick<DeviceReadingDto, 'connected' | 'battery' | 'previousBattery'> &
  Partial<Pick<DeviceReadingDto, 'batteryStatus'>>

export function batteryDisplay(device: BatteryReading) {
  const current = device.connected ? device.battery : null
  const previous = device.connected && current === null && device.previousBattery !== null
  const cached = current !== null && device.batteryStatus === 'WindowsCached'
  return { percent: current ?? (previous ? device.previousBattery : null), previous, cached, low: current !== null && !cached && current <= 15 }
}

// Home, title bar and the performance page share a strictly hardware-only view.
export function hardwareMetrics(device: Pick<DeviceReadingDto, 'connected' | 'connectionKind' | 'battery' |
  'batteryReadAt' | 'batteryStatus' | 'activeStage' | 'dpis' | 'hertz' | 'bluetooth'>) {
  const ble = device.connectionKind === 'Bluetooth'
  const hardware = device.connected && (device.connectionKind === 'Receiver' || device.connectionKind === 'Wired')
  const source = device.bluetooth?.batteryCharacteristic
  const direct = device.connected && device.batteryStatus === 'Reported' && device.batteryReadAt &&
    (hardware || (ble && device.bluetooth?.state === 'Connected' && (source === '2A19' || source === '2BED')))
  const dpi = hardware ? device.dpis[device.activeStage] : undefined
  return {
    dpi: dpi && dpi > 0 ? dpi : null,
    hz: hardware && device.hertz > 0 ? device.hertz : null,
    percent: direct && device.battery != null && device.battery >= 0 && device.battery <= 100 ? device.battery : null,
  }
}

export function bluetoothConfigEvidence(ble: DeviceReadingDto['bluetooth']) {
  if (ble?.state !== 'Connected') return '等待蓝牙连接'
  if (!ble.hid?.length) return '尚未确认蓝牙 HID 配置通道'
  if (ble.hid.some(c => c.page === 0xff01 && c.usage === 0x10)) return '发现 FF01:0010，配置协议尚未验证'
  return '未发现 X11 配置接口 FF01:0010'
}

type ConnectionReading = Pick<DeviceReadingDto, 'connected' | 'connectionKind' | 'canWrite' | 'input'> &
  Partial<Pick<DeviceReadingDto, 'bluetooth'>>

export function describeConnection(kind: MouseConnection, device: ConnectionReading) {
  const { interfaces } = device.input
  const windows = interfaces === null ? '等待 Windows 枚举' : interfaces.includes(kind) ? '已枚举输入接口' : '未枚举到输入接口'
  let configuration = '当前无参数读回'
  if (kind === 'Bluetooth') {
    const ble = device.bluetooth
    if (ble?.state === 'Connected') configuration = '已连接 · ' + bluetoothGattLabel(ble.gattStatus)
    else if (ble?.state === 'Paired') configuration = '已配对，等待鼠标'
    else if (ble?.state === 'Ambiguous') configuration = '有多个目标，移动要查看的鼠标'
    else configuration = '等待 Windows 确认'
  } else if (device.connected && device.connectionKind === kind) {
    configuration = device.canWrite ? '参数已读回，可写入' : '参数已读回'
  } else if (kind === 'Receiver' && device.connectionKind === 'ReceiverOffline') {
    configuration = '接收器在位，鼠标暂未响应'
  }
  return { windows, configuration }
}

const localClock = new Intl.DateTimeFormat('zh-CN', { hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false })

export function timeLabel(timestamp: string | null | undefined) {
  const value = timestamp ? Date.parse(timestamp) : NaN
  return Number.isFinite(value) ? localClock.format(value) : '—'
}
