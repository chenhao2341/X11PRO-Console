import { useRef, useState } from 'react'
import { Bluetooth, ChevronDown, Radio, Usb } from 'lucide-react'
import { advancedReadings, batteryDisplay, batteryLabels, bluetoothGattLabel, bluetoothServiceLabel, connectionLabels, connectionLimits, describeConnection, timeLabel } from '../lib/deviceEvidence'
import type { DeviceReadingDto } from '../types/driver'
import { BluetoothLinkDetails } from './BluetoothLinkDetails'
import { Button, ModalDialog } from './ui/Controls'

const connections = [
  { kind: 'Receiver', Icon: Radio },
  { kind: 'Wired', Icon: Usb },
  { kind: 'Bluetooth', Icon: Bluetooth },
] as const

export function DeviceConnectionDetails({ device, home = false }: { device: DeviceReadingDto; home?: boolean }) {
  const [open, setOpen] = useState(false)
  const trigger = useRef<HTMLButtonElement>(null)
  const battery = batteryDisplay(device)
  const fields = advancedReadings(device)
  const ble = device.bluetooth
  const ConnectionIcon = connections.find(({ kind }) => kind === device.connectionKind)?.Icon ?? Radio
  const triggerProps = { ref: trigger, 'aria-haspopup': 'dialog' as const, onClick: () => setOpen(true) }

  return <>
    {home ? <button type="button" className="home-connection" data-connected={device.connected}
      aria-label={`连接详情 · ${device.statusText}`} {...triggerProps}>
      <ConnectionIcon size={15} aria-hidden="true" />
      <span role="status">{device.statusText}</span>
      <ChevronDown size={13} aria-hidden="true" />
    </button> : <Button type="button" size="xs" variant="ghost" {...triggerProps}>连接详情</Button>}
    <ModalDialog open={open} onOpenChange={setOpen} title="连接详情"
      description="查看 Windows 的鼠标识别结果和设备参数读回状态。"
      maxWidthClass="max-w-lg max-h-[calc(100dvh-2rem)] overflow-y-auto"
      onCloseAutoFocus={(event) => { event.preventDefault(); trigger.current?.focus() }}>
      <dl data-connection-details className="grid gap-2">
        {connections.map(({ kind, Icon }) => {
          const { windows, configuration } = describeConnection(kind, device)
          const active = device.connected && device.connectionKind === kind
          return <div key={kind} className="rounded-lg border border-[var(--hairline)] bg-[var(--bg-rail)] px-3 py-2.5">
            <dt className="flex items-center gap-2 text-[13px] font-semibold">
              <Icon size={15} aria-hidden="true" className={active ? 'text-[var(--ok)]' : 'text-[var(--ink-2)]'} />
              {connectionLabels[kind]}
            </dt>
            <dd className="mt-1 pl-[23px] text-[12px] text-[var(--ink-2)]">
              <p>Windows · {windows}</p>
              {device.input.recentKind === kind && <p>最近实体输入 · {timeLabel(device.input.recentAt)}</p>}
              <p className="text-[var(--ink-1)]">{kind === 'Bluetooth' ? '蓝牙服务' : '配置通道'} · {configuration}</p>
              {device.lastConfigSource === kind && device.lastConfigAt && <p>
                {active ? '配置读回' : '上次配置读回'} · <time dateTime={device.lastConfigAt}>{timeLabel(device.lastConfigAt)}</time>
              </p>}
              <p className="mt-1">{connectionLimits[kind]}</p>
            </dd>
          </div>
        })}
      </dl>
      {device.noteText && <p className="mt-3 text-[12px] text-[var(--ink-2)]">{device.noteText}</p>}
      {ble && <div className="mt-3 border-t border-[var(--hairline)] pt-3 text-[12px]">
        <h3 className="text-[13px] font-semibold">蓝牙设备信息</h3>
        <dl className="mt-2 grid grid-cols-2 gap-x-4 gap-y-2">
          {([
            ['厂商', ble.manufacturer], ['蓝牙型号', ble.model], ['蓝牙固件', ble.firmware],
            ['设备软件', ble.software], ['硬件版本', ble.hardware],
          ] as const).filter(([, value]) => value).map(([label, value]) => <div key={label}>
            <dt className="text-[var(--ink-2)]">{label}</dt><dd className="break-words">{value}</dd>
          </div>)}
        </dl>
        <p className="mt-2">GATT · {bluetoothGattLabel(ble.gattStatus)}</p>
        {ble.services.length > 0 && <ul className="mt-1.5 flex flex-wrap gap-x-3 gap-y-1 text-[var(--ink-2)]">
          {ble.services.map(uuid => <li className="break-all" key={uuid} title={uuid}>{bluetoothServiceLabel(uuid)}</li>)}
        </ul>}
        {battery.percent === null && <p className="mt-2 text-[var(--ink-2)]">{batteryLabels[device.batteryStatus]}</p>}
        {(ble.link || ble.disconnectedAt || ble.connectedSince) && <BluetoothLinkDetails details={ble} />}
      </div>}
      {battery.percent !== null && <p className={battery.low ? 'mt-2 text-[12px] text-[var(--warn)]' : 'mt-2 text-[12px]'}>
        {battery.previous ? '上次电量' : battery.cached ? 'Windows 缓存电量' : '设备报告电量'} {battery.percent}%
        {!battery.cached && ' · ' + timeLabel(battery.previous ? device.previousBatteryAt : device.batteryReadAt)}
        {battery.low ? ' · 低电量' : ''}
      </p>}
      {fields.length > 0 && <details className="mt-3 border-t border-[var(--hairline)] pt-3">
        <summary className="cursor-pointer text-[13px] font-semibold">高级参数原始读数</summary>
        <p className="my-2 text-[12px] text-[var(--ink-2)]">
          字段名来自原厂 X11 协议。当前固件中这些字节的单位、有效取值和可调范围仍待验证。
        </p>
        <dl className="grid grid-cols-2 gap-x-4 gap-y-1.5 text-[12px]">
          {fields.map(({ label, raw }) => <div key={label} className="flex items-baseline justify-between gap-1">
            <dt className="text-[var(--ink-2)]">{label}</dt>
            <dd className="font-mono-num">{raw}</dd>
          </div>)}
        </dl>
      </details>}
    </ModalDialog>
  </>
}
