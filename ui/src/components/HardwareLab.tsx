import { useEffect, useRef, useState } from 'react'
import { Activity, ArrowLeft, Download, Mouse, Move, Play } from 'lucide-react'
import { Button } from './ui/Controls'
import { callBackend } from '../lib/bridge'
import { connectionLabels } from '../lib/deviceEvidence'
import { labModes, rateComparison, strokeGroup, type LabMode, type LabReport } from '../lib/hardwareLab'
import type { DeviceReadingDto } from '../types/driver'
import './hardware-lab.css'

const icons = { rate: Activity, stroke: Move, health: Mouse }
const instructions = {
  rate: '按空格开始，在鼠标垫上连续快速画圈 10 秒。停顿也会计入主机报告间隔。',
  stroke: '用直尺标出起点和终点。摆正鼠标后按空格开始，沿指定轴单向移动，在终点按空格结束。',
  health: '把指针放在采样窗口的空白处。按空格开始，逐个按下并松开五个键，再沿一个方向滚动后换向。按空格结束。',
}
const metric = (value: number | null, unit = '', digits = 1) => value == null ? '—' : value.toLocaleString('zh-CN', {
  maximumFractionDigits: digits,
}) + (unit ? ' ' + unit : '')
const dateLabel = (value: string) => new Date(value).toLocaleString('zh-CN', { hour12: false })
const dtLabels = ['≤1.5', '1.5–2.5', '2.5–4.5', '4.5–8.5', '8.5–16', '>16']

function Stats({ rows }: { rows: [string, string][] }) {
  return <dl className="lab-stats">{rows.map(([label, value]) => <div key={label}><dt>{label}</dt><dd>{value}</dd></div>)}</dl>
}

function ReportView({ report, history }: { report: LabReport; history: LabReport[] }) {
  const { rate, stroke, health } = report
  const group = strokeGroup(report, history)
  const rates = rateComparison(report, history)
  const trendMax = rate ? Math.max(1, ...rate.trendHz) : 1
  const trace = stroke?.trace ?? []
  const xs = trace.map(p => p.x), ys = trace.map(p => p.y)
  const minX = Math.min(0, ...xs), minY = Math.min(0, ...ys)
  const spanX = Math.max(0, ...xs) - minX, spanY = Math.max(0, ...ys) - minY
  const scale = Math.min(304 / Math.max(1, spanX), 93 / Math.max(1, spanY))
  const tracePoints = trace.map(p => [156 + (p.x - minX - spanX / 2) * scale, 52 + (p.y - minY - spanY / 2) * scale].join(',')).join(' ')
  return <article className="lab-report" aria-label="硬件检测报告">
    <h3>{labModes[report.mode]} <small>{dateLabel(report.startedAt)}</small></h3>
    <p>V{report.version} · {connectionLabels[report.connection]} · 固件 {report.firmware || '未知'} · 设备设定 {metric(report.configuredDpi, 'DPI')} / {metric(report.configuredHz, 'Hz')}</p>
    <p>采样 {metric(report.durationMs / 1000, 's', 2)} · 目标鼠标 {report.packets} 份报告 · 其中 {report.movingReports} 份非零相对移动{report.packetLimit && ' · 已达样本上限'}</p>
    {rate && <>
      <Stats rows={[
        ['主机移动报告频率', metric(rate.hz, 'Hz')], ['首末移动跨度', metric(rate.activeMs / 1000, 's', 3)],
        ['有效间隔', metric(rate.intervals, '个')], ['平均间隔', metric(rate.meanMs, 'ms', 3)],
        ['中位间隔', metric(rate.medianMs, 'ms', 3)], ['P95 / P99', metric(rate.p95Ms, '', 3) + ' / ' + metric(rate.p99Ms, 'ms', 3)],
        ['最大间隔', metric(rate.maxMs, 'ms', 3)], ['间隔变异系数', metric(rate.variationPercent, '%')],
      ]} />
      {rate.hz == null && <p>频率估算需至少 20 份移动报告，首末移动跨度需达到 1 秒。</p>}
      {rate.trendHz.length > 1 && <figure><figcaption>主机移动报告趋势 · 每 {rate.trendWindowMs} ms 一点</figcaption>
        <svg viewBox="0 0 320 65" preserveAspectRatio="none" aria-label="主机报告频率趋势">
          <polyline points={rate.trendHz.map((hz, index) => (2 + index * 316 / (rate.trendHz.length - 1)) + ',' + (62 - hz * 59 / trendMax)).join(' ')} />
        </svg><div className="lab-scale"><span>0 s</span><span>纵轴 0–{trendMax} Hz</span><span>{metric(rate.trendHz.length * rate.trendWindowMs / 1000, 's', 2)}</span></div>
      </figure>}
      <details><summary>间隔分布与设定对照</summary>
        <div className="lab-distribution">{rate.intervalBins.map((count, i) => <div key={dtLabels[i]}><span>{dtLabels[i]} ms</span>
          <meter min="0" max={Math.max(1, rate.intervals)} value={count} /><b>{count}</b></div>)}</div>
        {rates.length > 0 && <div className="lab-table"><table><caption>同一设备连接期间的测量</caption><thead><tr><th>开始时间</th><th>设备设定</th><th>主机实测</th><th>P95 间隔</th></tr></thead>
          <tbody>{rates.map(item => <tr key={item.id}><td>{dateLabel(item.startedAt)}</td><td>{metric(item.configuredHz, 'Hz')}</td><td>{metric(item.rate!.hz, 'Hz')}</td><td>{metric(item.rate!.p95Ms, 'ms', 3)}</td></tr>)}</tbody></table></div>}
      </details>
    </>}
    {stroke && <>
      <Stats rows={[
        ['测量轴与距离', stroke.axis + ' · ' + stroke.distanceMm + ' mm'], ['轴向实测', metric(stroke.cpi, 'CPI')],
        ['相对设定 DPI', metric(stroke.differencePercent, '%')], ['X / Y 净计数', stroke.x + ' / ' + stroke.y],
        ['最大单报告步长', metric(stroke.largestStep, '计数') + ' @ ' + metric(stroke.largestStepAtMs, 'ms')],
        ['较大步长记录', stroke.unusualStepThreshold == null ? '至少需 20 份移动报告' : stroke.unusualSteps + ' 次（>' + metric(stroke.unusualStepThreshold, '计数') + '）'],
      ]} />
      {trace.length > 1 && <figure><figcaption>移动轨迹 · X 向右，Y 向下 · 两轴等比例</figcaption>
        <svg viewBox="0 0 312 104" aria-label="原始相对移动轨迹"><polyline points={tracePoints} /></svg>
        <div className="lab-scale"><span>X 跨度 {metric(spanX, '计数')}</span><span>Y 跨度 {metric(spanY, '计数')}</span></div></figure>}
      <p>{group.length > 1 ? '同轴、同距离与相同设定的 ' + group.length + ' 次平均 ' +
        metric(group.reduce((sum, item) => sum + item.stroke!.cpi!, 0) / group.length, 'CPI') :
        '在同一设备连接期间，用相同的已读回 DPI、轴和距离重复测量后可查看平均值。'}</p>
    </>}
    {health && <>
      <div className="lab-table"><table><caption>按键边沿与配对点击</caption><thead><tr>{['按键','结束状态','按下 / 松开','配对点击','上次间隔','短重复','失配','同报双边沿'].map(h => <th key={h}>{h}</th>)}</tr></thead>
        <tbody>{health.buttons.map(b => <tr key={b.name}><th>{b.name}</th><td>{b.down === true ? '仍按下' : b.down === false ? '松开' : '未知'}</td><td>{b.presses} / {b.releases}</td><td>{b.clicks}</td><td>{metric(b.lastIntervalMs,'ms',2)}</td><td>{b.shortRepeats}</td><td>{b.mismatches}</td><td>{b.combined}</td></tr>)}</tbody></table></div>
      <Stats rows={[
        ['向上 / 向下事件', health.up + ' / ' + health.down], ['向上 / 向下增量绝对值', health.upDelta + ' / ' + health.downDelta],
        ['反向 / 100 ms 内反向', health.reversals + ' / ' + health.rapidReversals], ['最近滚动间隔', metric(health.lastWheelIntervalMs,'ms',2)],
      ]} />
      <details><summary>最近 {health.recent.length} 个边沿与滚动事件（共 {health.eventCount} 个）</summary>
        <ol className="lab-events">{health.recent.map((e, i) => <li key={i}><span>{metric(e.ms, 'ms', 2)}</span><b>{e.label}</b><span>同类间隔 {metric(e.intervalMs, 'ms', 2)}</span></li>)}</ol></details>
    </>}
    <p className="lab-method">{report.method}</p><p>{report.limitations}</p>
    {report.lastProbe && <p>最近一次控制台配置查询 · {dateLabel(report.lastProbe.finishedAt)} · {report.lastProbe.result} · {metric(report.lastProbe.elapsedMs, 'ms')}。该查询发生在采样之外。</p>}
  </article>
}

export function HardwareLab({ initialMode, device, onBack }: {
  initialMode: LabMode; device: DeviceReadingDto; onBack: () => void
}) {
  const [mode, setMode] = useState<LabMode>(initialMode)
  const [axis, setAxis] = useState('X')
  const [distance, setDistance] = useState('50')
  const [busy, setBusy] = useState(false)
  const [history, setHistory] = useState<LabReport[]>([])
  const [selected, setSelected] = useState<string | null>(null)
  const [message, setMessage] = useState('')
  const running = useRef(false)
  useEffect(() => {
    let open = true
    void callBackend<LabReport[]>('lab/history').then(rows => {
      if (open) { setHistory(rows); setSelected(rows[0]?.id ?? null) }
    }).catch((err: Error) => { if (open) setMessage(err.message) })
    return () => { open = false; if (running.current) void callBackend('lab/cancel').catch(() => {}) }
  }, [])
  async function run() {
    if (running.current) return
    running.current = true
    setBusy(true); setMessage('')
    try {
      const result = await callBackend<{ report: LabReport | null; saved: boolean; message: string }>('lab/run', { mode, axis, distanceMm: mode === 'stroke' ? Number(distance) : 50 }, 110000)
      const item = result.report
      if (item) { setHistory(old => [item, ...old.filter(r => r.id !== item.id)].slice(0, 24)); setSelected(item.id) }
      setMessage(result.message)
    } catch (err) { setMessage((err as Error).message) }
    finally { running.current = false; setBusy(false) }
  }
  const report = history.find(item => item.id === selected)
  const invalid = mode === 'stroke' && (!Number.isInteger(Number(distance)) || Number(distance) < 10 || Number(distance) > 1000)
  return <div className="performance-root hardware-lab" aria-label="硬件实验室" data-hardware-lab>
    <header className="performance-header"><div className="performance-title"><h1>硬件实验室</h1></div>
      <Button disabled={busy} onClick={onBack}><ArrowLeft size={14} /> 返回性能设置</Button></header>
    <div className="performance-scroll lab-workspace">
      <section className="lab-setup performance-panel"><h2>前台检测</h2>
        <div className="lab-modes" role="group" aria-label="检测项目">{(Object.keys(labModes) as LabMode[]).map(key => {
          const Icon = icons[key]
          return <button key={key} type="button" aria-pressed={mode === key} disabled={busy} data-lab-mode={key} onClick={() => setMode(key)}><Icon size={16}/>{labModes[key]}</button>
        })}</div>
        <p>{instructions[mode]}</p>
        {mode === 'stroke' && <div className="lab-fields"><label>测量轴 <select aria-label="测量轴" value={axis} onChange={e => setAxis(e.target.value)} disabled={busy}><option>X</option><option>Y</option></select></label>
          <label>移动距离 <input aria-label="移动距离（毫米）" type="number" min={10} max={1000} step={1} value={distance} onChange={e => setDistance(e.target.value)} disabled={busy}/> mm</label>
          {invalid && <span>请输入 10–1000 mm 的整数。</span>}</div>}
        <div className="lab-run"><Button variant="primary" disabled={busy || device.busy || invalid} onClick={() => void run()} data-lab-run><Play size={14} />{busy ? '采样窗口已打开' : '打开采样窗口'}</Button>
          <span>切出窗口自动取消，测量期间暂停本程序的映射。</span></div>
        {message && <p role="status" className="lab-status">{message}</p>}
      </section>
      <section className="performance-panel lab-history"><div className="lab-history-heading"><h2>本地检测报告</h2>
        {report && <Button disabled={busy} onClick={() => void callBackend<boolean>('lab/export', {id:report.id}, 300000).then(done => { if (done) setMessage('报告已导出为 JSON。') }).catch((err: Error) => setMessage(err.message))}><Download size={14} />导出 JSON</Button>}</div>
        {report ? <><label className="lab-picker">查看报告 <select value={report.id} onChange={e => setSelected(e.target.value)}>
          {history.map(item => <option key={item.id} value={item.id}>{dateLabel(item.startedAt)} · {labModes[item.mode]} · {connectionLabels[item.connection]}</option>)}</select></label>
          <ReportView report={report} history={history}/></> : <p className="lab-empty">完成一次检测后，这里会显示报告。最近 24 份保存在本机。</p>}
      </section>
    </div>
  </div>
}
