import { useEffect, useMemo, useRef, useState } from 'react'
import {
  Activity,
  Battery,
  CircleAlert,
  CheckCircle2,
  Clock3,
  Crosshair,
  MoveHorizontal,
  RefreshCw,
  RotateCcw,
  Save,
  Wifi,
} from 'lucide-react'
import { callBackend } from '../lib/bridge'
import { batteryDisplay } from '../lib/deviceEvidence'
import type { DeviceReadingDto, MotionStateDto } from '../types/driver'
import { Button, DpiSlider, NumberStepper } from '../components/ui/Controls'
import './performance.css'

const STAGE_COLORS = ['#ef4444', '#ff6b2c', '#27d17f', '#f5b041', '#a78bfa', '#ec4899']
const POLLING_RATES = [125, 250, 500, 1000]
const MIN_DPI = 200
const MAX_DPI = 12000
const DPI_STEP = 100
const RATE_SAMPLE_MS = 10000

const dpiScale = (dpi: number) => Math.min(1, Math.max(0, (dpi - MIN_DPI) / (MAX_DPI - MIN_DPI)))

export function PerformancePage({
  device,
  motion,
  onNotify,
}: {
  device: DeviceReadingDto
  motion: MotionStateDto
  onNotify: (msg: string, isError?: boolean) => void
}) {
  const [draftDpis, setDraftDpis] = useState<number[]>([])
  const [draftHertz, setDraftHertz] = useState<number>(0)
  const [requestedStage, setRequestedStage] = useState<number | null>(null)
  const [applying, setApplying] = useState(false)
  const draftSource = useRef('')
  const battery = batteryDisplay(device)
  const readingKey = JSON.stringify([device.connected, device.connectionKind, device.hertz, device.stageCount, device.activeStage, device.dpis])

  const [rateSeries, setRateSeries] = useState<{ elapsed: number; hz: number }[]>([])
  const [applyError, setApplyError] = useState('')

  useEffect(() => {
    if (draftSource.current === readingKey) return
    draftSource.current = readingKey
    setRateSeries([])
    setApplyError('')
    setRequestedStage(null)
    if (!device.connected || device.dpis.length === 0) {
      setDraftDpis([])
      setDraftHertz(0)
      return
    }
    setDraftDpis([...device.dpis])
    setDraftHertz(device.hertz)
  }, [device, readingKey])

  useEffect(() => {
    if (motion.active && motion.measuringRate && motion.reports > 0 &&
        motion.estimatedHz !== null && Number.isFinite(motion.estimatedHz) && motion.estimatedHz >= 0) {
      const sample = { elapsed: motion.elapsedMs, hz: motion.estimatedHz }
      setRateSeries((previous) => previous.at(-1)?.elapsed === sample.elapsed
        ? [...previous.slice(0, -1), sample]
        : [...previous.slice(-79), sample])
    }
  }, [motion.active, motion.measuringRate, motion.estimatedHz, motion.reports, motion.elapsedMs])

  const pendingStage = device.connected && requestedStage !== null &&
    requestedStage < draftDpis.length && requestedStage < device.stageCount && requestedStage !== device.activeStage
    ? requestedStage
    : null
  const selectedStage = pendingStage ?? device.activeStage
  const dpiValuesChanged = draftDpis.some((value, index) => value !== device.dpis[index])
  const hertzChanged = draftHertz !== device.hertz
  const hasChanges = device.connected && draftDpis.length === device.dpis.length &&
    (pendingStage !== null || dpiValuesChanged || hertzChanged)
  const canEdit = device.canWrite && !device.busy && !applying
  const isMeasuringRate = motion.active && motion.measuringRate
  const isMeasuringDisplacement = motion.active && !motion.measuringRate

  function updateDpi(index: number, value: number) {
    setDraftDpis((previous) => previous.map((old, stage) => stage === index ? value : old))
  }

  const selectStage = (index: number) => {
    if (canEdit) setRequestedStage(index === device.activeStage ? null : index)
  }

  const applyEdits = async () => {
    if (!canEdit || !hasChanges) return
    setApplying(true)
    setApplyError('')
    try {
      const confirmed = await callBackend<DeviceReadingDto>('device/applyHardware', {
        ...(dpiValuesChanged && { dpis: draftDpis }),
        ...(hertzChanged && { hertz: draftHertz }),
        ...(pendingStage !== null && { activeStage: pendingStage }),
      })
      if (pendingStage !== null && confirmed.activeStage !== pendingStage) {
        throw new Error('档位读回与请求不一致，请刷新检查当前生效档位。')
      }
      if (hertzChanged && confirmed.hertz !== draftHertz) {
        throw new Error('回报率读回与请求不一致，请刷新检查设备设定。')
      }
      if (dpiValuesChanged && (confirmed.dpis.length !== draftDpis.length ||
          draftDpis.some((dpi, index) => dpi !== confirmed.dpis[index]))) {
        throw new Error('DPI 表读回与请求不一致，请刷新检查设备设定。')
      }
      setRequestedStage(null)
      onNotify(pendingStage === null
        ? hertzChanged ? `${confirmed.hertz} Hz 已由设备读回确认` : 'DPI 参数已由设备读回确认'
        : `已切换到第 ${pendingStage + 1} 档 · ${confirmed.dpis[pendingStage]} DPI`)
    } catch (err) {
      setApplyError((err as Error).message)
      onNotify((err as Error).message, true)
    } finally {
      setApplying(false)
    }
  }

  const restoreSnapshot = async () => {
    setApplying(true)
    setApplyError('')
    try {
      await callBackend('device/restoreBackup')
      onNotify('已恢复最近一次备份参数并核验')
    } catch (err) {
      setApplyError((err as Error).message)
      onNotify((err as Error).message, true)
    } finally {
      setApplying(false)
    }
  }

  const startRateSample = async () => {
    setRateSeries([])
    try {
      await callBackend('motion/startRateSample')
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  const toggleDisplacement = async () => {
    try {
      await callBackend('motion/toggleDisplacement')
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  async function refreshReading() {
    try {
      await callBackend('device/refresh')
      setApplyError('')
    } catch (err) { onNotify((err as Error).message, true) }
  }

  const activeRealDpi =
    device.connected && device.activeStage >= 0 && device.activeStage < device.dpis.length
      ? device.dpis[device.activeStage]
      : null

  const syncLabel = !device.connected
    ? device.statusText
    : pendingStage !== null
      ? `待切换到第 ${pendingStage + 1} 档 · ${draftDpis[pendingStage]} DPI`
      : hasChanges
        ? '有待写入鼠标的修改'
        : device.recoveryState === 'Confirmed'
          ? '已写入并核验一致'
          : device.recoveryState === 'Uncertain'
            ? '改动待核实'
            : '已与硬件同步'

  const syncClass = !device.connected
    ? 'bg-[var(--bg-control)] text-[var(--ink-2)]'
    : hasChanges
      ? 'bg-[var(--warn)]/16 text-[var(--warn)]'
      : device.recoveryState === 'Uncertain'
        ? 'bg-[var(--danger)]/16 text-[var(--danger)]'
        : 'bg-[var(--ok)]/14 text-[var(--ok)]'

  const ratePlot = useMemo(() => {
    if (rateSeries.length < 2) return null
    const ceiling = Math.max(250, Math.ceil(Math.max(...rateSeries.map(({ hz }) => hz)) / 250) * 250)
    const points = rateSeries.map(({ elapsed, hz }) => {
      const x = Math.min(1, Math.max(0, elapsed / RATE_SAMPLE_MS)) * 400
      return `${x.toFixed(1)},${(62 - (hz / ceiling) * 61).toFixed(1)}`
    }).join(' ')
    return { ceiling, points }
  }, [rateSeries])

  return (
    <div className="performance-root" aria-label="性能设置">
      <header className="performance-header">
        <div className="performance-title">
          <h1>性能设置</h1>
          <div className="performance-device">
            <Wifi size={15} aria-hidden="true" /><span>{device.statusText}</span>
            {battery.percent !== null && <span data-low={battery.low}><Battery size={15} aria-hidden="true" />
              {battery.previous && '上次 '}{battery.percent}%{battery.low && ' · 低电量'}</span>}
          </div>
        </div>
        <div className="performance-actions">
          {device.candidateCount > 1 && (
            <Button size="sm" variant="warn" onClick={() => void callBackend('device/startTargetPick').catch((err: Error) => onNotify(err.message, true))}>
              <Crosshair size={14} />{device.targetCaptureRunning ? '取消识别' : '识别目标鼠标'}
            </Button>
          )}
          <Button size="sm" onClick={() => void refreshReading()} disabled={device.busy || applying}>
            <RefreshCw size={14} className={device.busy ? 'animate-spin' : ''} /> {device.busy ? '正在读取' : '刷新'}
          </Button>
          <Button size="sm" disabled={!hasChanges || device.busy || applying} onClick={() => {
            setDraftDpis([...device.dpis])
            setDraftHertz(device.hertz)
            setRequestedStage(null)
            setApplyError('')
          }}>撤销更改</Button>
          <Button size="sm" variant="primary" data-dpi-apply aria-busy={applying}
            disabled={!canEdit || !hasChanges} onClick={() => void applyEdits()}>
            <Save size={14} /> {applying ? '写入中…' : '应用到鼠标'}
          </Button>
        </div>
      </header>
      <div className="performance-scroll">
        <section className="performance-telemetry" aria-label="设备配置读回">
          <div>
            <div className="text-[11.5px] text-[var(--ink-3)]">
              当前生效灵敏度{activeRealDpi !== null && ` · 第 ${device.activeStage + 1} 档`}
            </div>
            <div data-dpi-active={activeRealDpi !== null ? device.activeStage : undefined}
              className="text-[22px] font-bold font-mono-num text-[var(--accent)] leading-tight">
              {activeRealDpi !== null ? `${activeRealDpi} DPI` : '— DPI'}
            </div>
          </div>

          <div>
            <div className="text-[11.5px] text-[var(--ink-3)]">设备设定回报率</div>
            <div className="text-[19px] font-bold font-mono-num text-[var(--ink-1)] leading-tight">
              {device.connected && device.hertz > 0 ? `${device.hertz} Hz` : '— Hz'}
            </div>
          </div>

          <div className="performance-sync">
          <span role="status" data-dpi-pending={pendingStage ?? undefined}
            className={`performance-sync-label ${syncClass}`}>
            {hasChanges
              ? <Clock3 className="w-3.5 h-3.5" aria-hidden="true" />
              : device.connected && device.recoveryState !== 'Uncertain'
                ? <CheckCircle2 size={14} aria-hidden="true" />
                : <CircleAlert size={14} aria-hidden="true" />}
            {syncLabel}
          </span>
          {device.connected && device.lastReadAt && <time className="font-mono-num">读回于 {device.lastReadAt}</time>}
          </div>
        </section>
        {applyError && <div className="performance-error" role="alert"><CircleAlert size={16} /><span>{applyError}</span></div>}

      <div className="performance-split">
        <section className="performance-panel" aria-labelledby="dpi-title">
          <div className="performance-panel-heading">
            <div>
              <h2 id="dpi-title">板载 DPI 档位</h2>
              <div className="text-[12.5px] text-[var(--ink-2)] mt-0.5">
                200–12,000 DPI · 100 DPI 步进
              </div>
              {device.canWrite && (
                <p className="text-[12px] text-[var(--ink-3)] mt-1">选档或编辑数值后，使用「应用到鼠标」写入。</p>
              )}
            </div>
            {!device.canWrite && device.connected && (
              <span className="px-2.5 py-1 rounded-md bg-[var(--warn)]/14 border border-[var(--warn)]/35 text-[var(--warn)] text-[12px] shrink-0">
                当前连接只读（写入需 2.4G 模式）
              </span>
            )}
          </div>

          {device.connected && draftDpis.length > 0 && <div className="dpi-stage-overview" role="group" aria-label="选择 DPI 档位">
            {draftDpis.map((dpi, index) => <button type="button" key={index} aria-label={'选择第 ' + (index + 1) + ' 档，' + dpi + ' DPI'}
              aria-pressed={selectedStage === index} data-active={device.activeStage === index}
              data-dpi-stage={index} disabled={!canEdit} onClick={() => selectStage(index)}>
              <span className="dpi-track" style={{ '--point': Math.max(3, dpiScale(dpi) * 100) + '%' } as React.CSSProperties}>
                <strong>{dpi.toLocaleString('zh-CN')}</strong><i /></span>
              <span className="dpi-stage-label">{device.activeStage === index && <i aria-label="已生效" />}第 {index + 1} 档</span>
            </button>)}
          </div>}
          {!device.connected || draftDpis.length === 0 ? (
            <div className="dpi-unavailable">
              <span className="dpi-unavailable-icon"><Wifi size={22} aria-hidden="true" /></span>
              <div className="text-[15px] font-semibold text-[var(--ink-1)]">等待设备读回</div>
              <div className="text-[13px] text-[var(--ink-2)] max-w-md">{device.noteText}</div>
              {device.candidateCount > 1 && (
                <div className="mt-2 text-[12px] text-[var(--ink-3)] space-y-1 font-mono-num">
                  {device.candidateDescriptions.map((c) => (
                    <div key={c}>{c}</div>
                  ))}
                </div>
              )}
            </div>
          ) : (
            <div className="dpi-editor" aria-label="编辑各档 DPI">
              {draftDpis.map((dpi, i) => {
                const isHardwareActive = i === device.activeStage
                const isSelected = i === selectedStage
                const isPending = i === pendingStage
                const isModified = dpi !== device.dpis[i]
                const color = STAGE_COLORS[i % STAGE_COLORS.length]
                return (
                  <div
                    key={i}
                    className={`dpi-settings-row grid items-center border transition-colors whitespace-nowrap ${
                      isSelected
                        ? 'bg-[var(--accent-soft)]/70 border-[var(--accent)]/55'
                        : 'bg-transparent border-transparent border-b-[var(--hairline)] hover:bg-[var(--bg-hover)]/50'
                    }`}
                  >
                    <button type="button" aria-pressed={isSelected} disabled={!canEdit} onClick={() => selectStage(i)}
                      className="flex items-center gap-1.5 rounded-sm h-full text-left cursor-pointer disabled:cursor-default">
                      <span className="font-semibold text-[13.5px] text-[var(--ink-1)]">第 {i + 1} 档</span>
                      {isHardwareActive && (
                        <span className="px-1.5 py-0.5 rounded text-[11px] bg-[var(--ok)]/16 text-[var(--ok)] font-semibold">
                          生效
                        </span>
                      )}
                      {isPending && (
                        <span className="px-1 py-0.5 rounded text-[10.5px] bg-[var(--warn)]/16 text-[var(--warn)] font-semibold">
                          待切换
                        </span>
                      )}
                    </button>

                    <span
                      className="w-3 h-3 rounded-full shrink-0"
                      style={{ backgroundColor: color }}
                    />

                    <NumberStepper value={dpi} min={MIN_DPI} max={MAX_DPI} step={DPI_STEP}
                      label={'第 ' + (i + 1) + ' 档 DPI'} disabled={!canEdit}
                      onChange={(value) => updateDpi(i, value)} />

                    <DpiSlider
                      value={dpi}
                      label={'调整第 ' + (i + 1) + ' 档 DPI'}
                      min={MIN_DPI}
                      max={MAX_DPI}
                      step={DPI_STEP}
                      color={color}
                      disabled={!canEdit}
                      onValueChange={(value) => updateDpi(i, value)}
                    />

                    <div className="text-right font-mono-num text-[12px]">
                      {isModified ? (
                        <span className="text-[var(--warn)]">读回 {device.dpis[i]}</span>
                      ) : (
                        <span className="text-[var(--ink-3)]">数值一致</span>
                      )}
                    </div>
                  </div>
                )
              })}
            </div>
          )}

          <div className="performance-recovery">
            <p>{device.lastWriteStatus || '更改会在设备读回后核验。'}</p>
            <Button size="xs" variant="ghost" disabled={!canEdit || !device.hasRestoreSnapshot} onClick={() => void restoreSnapshot()}>
              <RotateCcw size={14} />恢复备份
            </Button>
          </div>
        </section>

        <div className="performance-measurements">
          <section className="performance-panel" aria-labelledby="device-rate-title">
            <div className="performance-panel-heading">
              <div>
                <h2 id="device-rate-title">回报率设定</h2>
                <p>当前选项以硬件读回为准</p>
              </div>
              {device.connected && draftHertz !== device.hertz && (
                <span className="font-mono-num text-[12px] text-[var(--warn)]">
                  {device.hertz} → {draftHertz} Hz
                </span>
              )}
            </div>

            <div className="polling-options" role="group" aria-label="设备设定回报率">
              {POLLING_RATES.map((hz) => {
                const selected = device.connected && draftHertz === hz
                const isReal = device.connected && device.hertz === hz
                return (
                  <button
                    key={hz}
                    type="button"
                    data-polling-rate={hz}
                    data-polling-confirmed={isReal}
                    aria-pressed={selected}
                    disabled={!canEdit}
                    onClick={() => setDraftHertz(hz)}
                  >
                    <strong className="font-mono-num">{hz}<small> Hz</small></strong>
                    <span>{isReal ? '生效' : selected ? '待应用' : `${1000 / hz} ms`}</span>
                  </button>
                )
              })}
            </div>
          </section>
          <section className="performance-panel measurements-panel" aria-label="主机测量">
            <div className="performance-panel-heading">
              <div>
                <h2><Activity size={16} aria-hidden="true" /> 主机回报率测量</h2>
                <div className="text-[12px] text-[var(--ink-3)] mt-0.5">按 Windows 收到的非零移动报告估算</div>
              </div>
              <div className="flex gap-1.5 shrink-0">
                <Button
                  size="xs"
                  variant={isMeasuringRate ? 'warn' : 'default'}
                  disabled={motion.active}
                  onClick={() => void startRateSample()}
                >
                  {isMeasuringRate ? '采样中…' : '测量回报率'}
                </Button>
                {isMeasuringRate && (
                  <Button size="xs" onClick={() => void callBackend('motion/cancel').catch((err: Error) => onNotify(err.message, true))}>取消</Button>
                )}
              </div>
            </div>

            <div className="measurement-inset">
              {ratePlot ? (
                <figure className="rate-chart" aria-label="主机移动报告采样曲线">
                <div className="chart-axis"><span>{ratePlot.ceiling} Hz</span><span>0</span></div>
                <div>
                <svg width="100%" height="64" viewBox="0 0 400 64" preserveAspectRatio="none" aria-hidden="true">
                  <line x1="0" y1="32" x2="400" y2="32" stroke="var(--hairline-strong)" strokeDasharray="4 4" />
                  <polyline
                    points={ratePlot.points}
                    fill="none"
                    stroke="var(--accent)"
                    strokeWidth="2.2"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                    vectorEffect="non-scaling-stroke"
                  />
                </svg>
                <div className="chart-axis chart-axis-time"><span>0</span><span>10 s</span></div>
                </div>
                </figure>
              ) : (
                <div className="measurement-empty">
                  {isMeasuringRate ? '请持续移动鼠标，等待 Windows 收到报告…' : '开始后持续移动鼠标 10 秒'}
                </div>
              )}

              <div className="flex items-center justify-between gap-2 text-[12.5px] font-mono-num text-[var(--ink-1)]">
                <span className="font-sans text-[var(--ink-2)]">{motion.rateText}</span>
                {isMeasuringRate && (
                  <span className="text-[var(--accent-hi)] shrink-0">
                    {motion.reports} 包 · {(motion.elapsedMs / 1000).toFixed(1)}s
                  </span>
                )}
              </div>
              {isMeasuringRate && <progress className="measurement-progress" aria-label="十秒采样进度" value={Math.min(motion.elapsedMs, RATE_SAMPLE_MS)} max={RATE_SAMPLE_MS} />}
            </div>
            <div className="performance-panel-heading displacement-heading">
              <div>
                <h2><MoveHorizontal size={16} aria-hidden="true" /> 水平位移对比</h2>
                <div className="text-[12px] text-[var(--ink-3)] mt-0.5">沿直尺水平移动对比不同灵敏度的实际光标行程</div>
              </div>
              <div className="flex gap-1.5 shrink-0">
                <Button
                  size="xs"
                  variant={isMeasuringDisplacement ? 'warn' : 'default'}
                  disabled={isMeasuringRate}
                  onClick={() => void toggleDisplacement()}
                >
                  {isMeasuringDisplacement ? '结束位移' : '测量位移'}
                </Button>
                {isMeasuringDisplacement && (
                  <Button size="xs" onClick={() => void callBackend('motion/cancel').catch((err: Error) => onNotify(err.message, true))}>取消</Button>
                )}
              </div>
            </div>

            <div className="measurement-inset">
              <span className="font-sans">{motion.displacementText}</span>
              {isMeasuringDisplacement && (
                <dl className="measurement-coordinates font-mono-num">
                  <div><dt>X</dt><dd>{motion.x}</dd></div>
                  <div><dt>Y</dt><dd>{motion.y}</dd></div>
                  <div><dt>时长</dt><dd>{(motion.elapsedMs / 1000).toFixed(1)} s</dd></div>
                </dl>
              )}
            </div>
          </section>
        </div>
      </div>
      </div>
    </div>
  )
}
