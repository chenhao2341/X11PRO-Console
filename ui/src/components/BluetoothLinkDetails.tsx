import type { BluetoothDetailsDto } from '../types/driver'
import { bluetoothConfigEvidence, timeLabel } from '../lib/deviceEvidence'

function collectionLabel(page: number, usage: number) {
  if (page === 1 && usage === 2) return '鼠标'
  if (page === 1 && usage === 6) return '键盘'
  if (page === 12 && usage === 1) return '多媒体'
  return [page, usage].map(n => n.toString(16).padStart(4, '0')).join(':').toUpperCase()
}

export function BluetoothLinkDetails({ details }: { details: BluetoothDetailsDto }) {
  const { link, preferred, hid } = details
  return <dl className="mt-2 grid grid-cols-2 gap-x-4 gap-y-2 text-[12px]" aria-label="蓝牙连接参数与时间">
    {link && <>
      <div><dt className="text-[var(--ink-2)]">协商连接间隔</dt><dd>{link.intervalMs} ms</dd></div>
      <div><dt className="text-[var(--ink-2)]">空闲可跳过连接事件</dt><dd>{link.latencyEvents} 次</dd></div>
      <div><dt className="text-[var(--ink-2)]">链路监督超时</dt><dd>{link.supervisionTimeoutMs} ms</dd></div>
      {link.txPhy && link.rxPhy && <div>
        <dt className="text-[var(--ink-2)]">物理层 · 发送 / 接收</dt><dd>{link.txPhy} / {link.rxPhy}</dd>
      </div>}
    </>}
    {preferred && <div className="col-span-2">
      <dt className="text-[var(--ink-2)]">鼠标首选连接参数 · GAP 2A04</dt>
      <dd>{preferred.minMs}–{preferred.maxMs} ms · 可跳过 {preferred.latencyEvents} 次 · 超时 {preferred.supervisionTimeoutMs} ms</dd>
    </div>}
    {details.batteryProbe && <div className="col-span-2"><dt className="text-[var(--ink-2)]">标准电量服务</dt><dd>{details.batteryProbe}</dd></div>}
    {details.state === 'Connected' && <div className="col-span-2">
      <dt className="text-[var(--ink-2)]">硬件 DPI 与设定回报率</dt>
      <dd>{bluetoothConfigEvidence(details)}</dd>
      {hid && hid.length > 0 && <details className="mt-1">
        <summary className="cursor-pointer text-[var(--ink-2)]">查看 {hid.length} 个 HID 集合的报告长度</summary>
        <table className="mt-1 w-full text-left">
          <thead><tr><th>集合</th><th>输入</th><th>输出</th><th>Feature</th></tr></thead>
          <tbody>{hid.map((c, i) => <tr key={i}><td>{collectionLabel(c.page, c.usage)}</td>
            <td>{c.inputBytes} B</td><td>{c.outputBytes} B</td><td>{c.featureBytes} B</td></tr>)}</tbody>
        </table>
      </details>}
    </div>}
    {([
      ['连接确认于', details.connectedSince], ['上次断开观测', details.disconnectedAt],
      ['上次重连观测', details.reconnectedAt], ['最近 GATT 查询', details.gattReadAt],
      ['空闲后首次输入', details.inputResumedAt ?? null],
    ] as const).filter(([, time]) => time).map(([label, time]) => <div key={label}>
      <dt className="text-[var(--ink-2)]">{label}</dt><dd><time dateTime={time ?? undefined}>{timeLabel(time)}</time></dd>
    </div>)}
  </dl>
}
