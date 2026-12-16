import { useEffect, useRef, useState } from 'react'
import { Battery, List } from 'lucide-react'
import { callBackend } from '../lib/bridge'
import { connectionLabels, probeLabels } from '../lib/deviceEvidence'
import type { DeviceProbeDto, MouseConnection } from '../types/driver'
import { Button, ModalDialog, RadixSelect } from './ui/Controls'
import './device-history.css'

type Probe = DeviceProbeDto
type BatteryPoint = { timestamp: string; percent: number; lowEvent: boolean }
type BatteryTimeline = { mode: MouseConnection; current: boolean; points: BatteryPoint[] }
type BatteryHistory = { timelines: BatteryTimeline[]; notice: string | null }
type HistoryKind = 'link' | 'battery'

const timeFormatter = new Intl.DateTimeFormat('zh-CN', {
  month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', second: '2-digit',
})
function timeText(value: string) {
  const stamp = Date.parse(value)
  return Number.isFinite(stamp) ? timeFormatter.format(stamp) : '—'
}

function BatteryChart({ points }: { points: BatteryPoint[] }) {
  const ref = useRef<HTMLCanvasElement>(null)
  useEffect(() => {
    const canvas = ref.current
    const context = canvas?.getContext('2d')
    if (!canvas || !context) return
    function draw() {
      if (!canvas || !context) return
      const width = canvas.clientWidth
      const height = canvas.clientHeight
      if (!width || !height) return
      const scale = window.devicePixelRatio || 1
      canvas.width = Math.round(width * scale)
      canvas.height = Math.round(height * scale)
      context.setTransform(scale, 0, 0, scale, 0, 0)
      const styles = getComputedStyle(canvas)
      const color = (name: string) => styles.getPropertyValue(name).trim()
      const start = Date.parse(points[0].timestamp)
      const end = Date.parse(points[points.length - 1].timestamp)
      const left = 42
      const right = width - 14
      const bottom = height - 12
      const top = 13
      const x = (stamp: number) => start === end ? (left + right) / 2 : left + (right - left) * (stamp - start) / (end - start)
      const y = (percent: number) => bottom - (bottom - top) * percent / 100

      context.font = '11px "IBM Plex Mono", monospace'
      context.textAlign = 'right'
      context.textBaseline = 'middle'
      context.fillStyle = color('--ink-2')
      for (const tick of [0, 50, 100]) {
        context.strokeStyle = color('--hairline')
        context.beginPath()
        context.moveTo(left, y(tick))
        context.lineTo(right, y(tick))
        context.stroke()
        context.fillText(tick + '%', left - 6, y(tick))
      }
      context.strokeStyle = color('--warn')
      context.setLineDash([4, 4])
      context.beginPath()
      context.moveTo(left, y(15))
      context.lineTo(right, y(15))
      context.stroke()
      context.setLineDash([])

      context.strokeStyle = color('--accent')
      context.lineWidth = 1.5
      context.beginPath()
      let previous = Number.NEGATIVE_INFINITY
      for (const point of points) {
        const stamp = Date.parse(point.timestamp)
        if (stamp - previous > 6 * 3600000) context.moveTo(x(stamp), y(point.percent))
        else context.lineTo(x(stamp), y(point.percent))
        previous = stamp
      }
      context.stroke()
      for (const point of points) {
        context.fillStyle = color(point.lowEvent ? '--warn' : '--accent')
        context.beginPath()
        context.arc(x(Date.parse(point.timestamp)), y(point.percent), point.lowEvent ? 3.5 : 2, 0, 2 * Math.PI)
        context.fill()
      }
    }
    draw()
    const observer = new ResizeObserver(draw)
    observer.observe(canvas)
    return () => observer.disconnect()
  }, [points])

  return <figure className="device-history-chart">
    <canvas ref={ref} role="img" aria-label={`设备报告的电量趋势，共 ${points.length} 个原始读数`} />
    <figcaption><time dateTime={points[0].timestamp}>{timeText(points[0].timestamp)}</time>
      {points.length > 1 && <time dateTime={points[points.length - 1].timestamp}>{timeText(points[points.length - 1].timestamp)}</time>}</figcaption>
  </figure>
}

function BatteryHistoryBody({ history }: { history: BatteryHistory }) {
  const [selected, setSelected] = useState(String(Math.max(0, history.timelines.findIndex((timeline) => timeline.current))))
  const timeline = history.timelines[Number(selected)]
  const points = timeline?.points ?? []
  const last = points.at(-1)

  return <>
    {history.notice && <p role="status">{history.notice}</p>}
    {!last ? <p className="device-history-empty">收到第一条有效电量后，这里会显示历史。</p> : <>
      <div className="device-history-summary">
        <div><strong>{last.percent}%</strong><small>最近一次记录 · {timeText(last.timestamp)}</small></div>
        {history.timelines.length > 1 ? <RadixSelect label="电量记录接口" value={selected} onValueChange={setSelected}
          options={history.timelines.map((item, index) => ({
            value: String(index), label: `${connectionLabels[item.mode]} · 接口 ${index + 1}${item.current ? '（当前）' : ''}`,
          }))} /> : <span>{connectionLabels[timeline.mode]}{timeline.current ? ' · 当前接口' : ' · 历史接口'}</span>}
      </div>
      <BatteryChart points={points} />
      <div className="device-history-table" tabIndex={0} aria-label="电量读数">
        <table><thead><tr><th>读回时间</th><th>原始电量</th><th>事件</th></tr></thead>
          <tbody>{points.slice().reverse().map((point, index) => <tr key={point.timestamp + index}>
            <td><time dateTime={point.timestamp}>{timeText(point.timestamp)}</time></td>
            <td className="font-mono-num">{point.percent}%</td><td>{point.lowEvent ? '观察到低电量' : '—'}</td>
          </tr>)}</tbody>
        </table>
      </div>
      <p className="diag-note">虚线标出 15% 低电量阈值。当前读数见设备通信页，充电状态与剩余续航有待实测。</p>
    </>}
  </>
}

function ProbeHistoryBody({ probes }: { probes: Probe[] }) {
  return probes.length === 0 ? <p className="device-history-empty">暂无本次会话的读取记录。</p> :
    <div className="device-history-table" tabIndex={0} aria-label="设备读取记录">
      <table><thead><tr><th>时间</th><th>连接</th><th>结果</th><th>整次耗时</th></tr></thead>
        <tbody>{probes.slice().reverse().map((probe, index) => <tr key={probe.finishedAt + index}>
          <td><time dateTime={probe.finishedAt}>{timeText(probe.finishedAt)}</time></td>
          <td>{probe.transport === 'Bluetooth' ? '蓝牙' : probe.transport === 'USB' ? 'USB' : '—'}</td>
          <td>{probeLabels[probe.result]}</td><td className="font-mono-num">{probe.elapsedMs} ms</td>
        </tr>)}</tbody>
      </table>
    </div>
}

type Incident = { markedAt: string | null; remaining: number; lines: string[] }

function IncidentPanel() {
  const [data, setData] = useState<Incident | null>(null)
  const [message, setMessage] = useState('')
  const request = useRef(0)
  async function load(mark = false) {
    const seq = ++request.current
    try {
      const snapshot = await callBackend<Incident>('diagnostics/incident', { mark })
      if (request.current === seq) setData(snapshot)
      if (mark) setMessage('')
    } catch (e) { setMessage((e as Error).message) }
  }
  useEffect(() => { void load() }, [])
  useEffect(() => {
    if (!data?.remaining) return
    const timer = window.setTimeout(() => void load(), 1000)
    return () => window.clearTimeout(timer)
  }, [data])
  return <div className="mb-3 text-xs">
    <div className="flex items-center gap-2 mb-2">
      <Button size="xs" onClick={() => void load(true)}>标记刚才的异常</Button>
      <Button size="xs" disabled={!data?.markedAt} onClick={() => {
        callBackend<boolean>('diagnostics/exportIncident').then(ok => { if (ok) setMessage('已导出当前片段') }).catch(e => setMessage(e.message))
      }}>导出脱敏片段</Button>
    </div>
    <p>保留最近一次标记前 60 秒、后 15 秒内的事件。仅记录类型和时间。</p>
    {data?.markedAt && <details className="mt-2">
      <summary className="cursor-pointer">{data.markedAt} · {data.remaining ? '采集中，剩余 ' + data.remaining + ' 秒' : '查看时间线'} · {data.lines.length} 条</summary>
      <div className="overflow-y-auto max-h-44 my-2 font-mono">{data.lines.map((line, i) => <p key={i}>{line}</p>)}</div>
    </details>}
    {message && <p role="status">{message}</p>}
  </div>
}

export function DeviceHistory() {
  const [kind, setKind] = useState<HistoryKind | null>(null)
  const [battery, setBattery] = useState<BatteryHistory | null>(null)
  const [probes, setProbes] = useState<Probe[] | null>(null)
  const [failure, setFailure] = useState('')
  const trigger = useRef<HTMLButtonElement | null>(null)

  useEffect(() => {
    if (!kind) return
    let active = true
    const onFail = (error: Error) => { if (active) setFailure(error.message) }
    if (kind === 'battery') {
      void callBackend<BatteryHistory>('device/getBatteryHistory').then((data) => { if (active) setBattery(data) }, onFail)
    } else {
      void callBackend<Probe[]>('diagnostics/getProbeHistory').then((data) => { if (active) setProbes(data) }, onFail)
    }
    return () => { active = false }
  }, [kind])

  function open(next: HistoryKind, button: HTMLButtonElement) {
    trigger.current = button
    setBattery(null)
    setProbes(null)
    setFailure('')
    setKind(next)
  }

  return <>
    <div className="diag-actions diag-section-actions">
      <Button size="xs" onClick={(event) => open('link', event.currentTarget)}><List size={14} aria-hidden="true" />通信记录</Button>
      <Button size="xs" onClick={(event) => open('battery', event.currentTarget)}><Battery size={14} aria-hidden="true" />电量历史</Button>
    </div>
    <ModalDialog open={kind !== null} onOpenChange={(value) => { if (!value) setKind(null) }}
      title={kind === 'battery' ? '电量历史' : '通信记录'}
      description={kind === 'battery'
        ? '按连接接口保存最近 60 天的设备原始百分比，共最多 512 条。'
        : '本次会话最近 64 次 HID 读取。耗时涵盖完整查询过程。'}
      maxWidthClass="max-w-lg max-h-[calc(100dvh-2rem)] overflow-y-auto" panelClass="device-history-dialog"
      onCloseAutoFocus={(event) => {
        if (!trigger.current) return
        event.preventDefault()
        trigger.current.focus()
      }}>
      {kind === 'link' && <IncidentPanel />}
      {failure ? <p role="alert">{failure}</p> :
        kind === 'battery' && battery ? <BatteryHistoryBody history={battery} /> :
        kind === 'link' && probes ? <ProbeHistoryBody probes={probes} /> :
        <p role="status" className="device-history-empty">正在读取本机记录…</p>}
    </ModalDialog>
  </>
}
