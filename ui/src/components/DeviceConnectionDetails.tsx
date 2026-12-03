import { useRef, useState } from 'react'
import { ChevronDown, Mouse, Radio, Usb } from 'lucide-react'
import { batteryDisplay, connectionLabels, describeConnection, timeLabel } from '../lib/deviceEvidence'
import type { DeviceReadingDto } from '../types/driver'
import { Button, ModalDialog } from './ui/Controls'

const connections = [
  { kind: 'Receiver', Icon: Radio },
  { kind: 'Wired', Icon: Usb },
  { kind: 'Bluetooth', Icon: Mouse },
] as const

export function DeviceConnectionDetails({ device, home = false }: { device: DeviceReadingDto; home?: boolean }) {
  const [open, setOpen] = useState(false)
  const trigger = useRef<HTMLButtonElement>(null)
  const battery = batteryDisplay(device)
  const triggerProps = { ref: trigger, 'aria-haspopup': 'dialog' as const, onClick: () => setOpen(true) }

  return <>
    {home ? <button type="button" className="home-connection" data-connected={device.connected} {...triggerProps}>
      <Radio size={15} aria-hidden="true" />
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
              {windows}{device.input.recentKind === kind ? ' · ' + timeLabel(device.input.recentAt) : ''}
              <span className="ml-2 text-[var(--ink-1)]">{configuration}</span>
            </dd>
          </div>
        })}
      </dl>
      {device.noteText && <p className="mt-3 text-[12px] text-[var(--ink-2)]">{device.noteText}</p>}
      {battery.percent !== null && <p className={battery.low ? 'mt-2 text-[12px] text-[var(--warn)]' : 'mt-2 text-[12px]'}>
        {battery.previous ? '上次电量' : '设备报告电量'} {battery.percent}% · {timeLabel(battery.previous ? device.previousBatteryAt : device.batteryReadAt)}
        {battery.low ? ' · 低电量' : ''}
      </p>}
    </ModalDialog>
  </>
}
