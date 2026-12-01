import { useEffect, useMemo, useRef, useState } from 'react'
import {
  Activity,
  BatteryCharging,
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
import type { DeviceReadingDto, MotionStateDto } from '../types/driver'
import { Button, DpiSlider, NumberStepper } from '../components/ui/Controls'

const STAGE_COLORS = ['#ef4444', '#ff6b2c', '#27d17f', '#f5b041', '#a78bfa', '#ec4899']
const POLLING_RATES = [125, 250, 500, 1000]
const MIN_DPI = 200
const MAX_DPI = 12000

const snapDpi = (val: number) => {
  const clamped = Math.max(MIN_DPI, Math.min(MAX_DPI, val))
  return Math.round(clamped / 100) * 100
}

const dpiToSlider = (dpi: number) => Math.log(Math.max(MIN_DPI, dpi) / MIN_DPI) / Math.log(MAX_DPI / MIN_DPI)
const sliderToDpi = (t: number) => snapDpi(MIN_DPI * Math.pow(MAX_DPI / MIN_DPI, t))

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
  const readingKey = JSON.stringify([device.connected, device.connectionKind, device.hertz, device.stageCount, device.activeStage, device.dpis])

  // Real sampled polling rate series recorded solely from genuine MotionCapture pushes (never fabricated)
  const [rateSeries, setRateSeries] = useState<number[]>([])

  useEffect(() => {
    if (draftSource.current === readingKey) return
    draftSource.current = readingKey
    setRateSeries([])
    setRequestedStage(null)
    if (!device.connected || device.dpis.length === 0) {
      setDraftDpis([])
      setDraftHertz(0)
      return
    }
    setDraftDpis([...device.dpis])
    setDraftHertz(device.hertz)
  }, [device, readingKey])

  // Record authentic rate samples during real measurement
  useEffect(() => {
    if (motion.active && motion.measuringRate && motion.estimatedHz !== null) {
      const hz = Math.round(motion.estimatedHz)
      setRateSeries((prev) => [...prev.slice(-45), hz])
    }
  }, [motion.active, motion.measuringRate, motion.estimatedHz, motion.reports])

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

  const selectStage = (index: number) => {
    if (canEdit) setRequestedStage(index === device.activeStage ? null : index)
  }

  const applyEdits = async () => {
    if (!canEdit || !hasChanges) return
    setApplying(true)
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
      onNotify((err as Error).message, true)
    } finally {
      setApplying(false)
    }
  }

  const restoreSnapshot = async () => {
    setApplying(true)
    try {
      await callBackend('device/restoreBackup')
      onNotify('已恢复最近一次备份参数并核验')
    } catch (err) {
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

  const ratePolylinePoints = useMemo(() => {
    if (rateSeries.length < 2) return ''
    const maxHz = Math.max(1100, ...rateSeries)
    return rateSeries
      .map((v, i) => {
        const x = 10 + (i / (rateSeries.length - 1)) * 400
        const y = 58 - Math.min(50, Math.max(6, (v / maxHz) * 48))
        return `${x.toFixed(1)},${y.toFixed(1)}`
      })
      .join(' ')
  }, [rateSeries])

  return (
    <div className="performance-root h-full grid grid-rows-[auto_1fr] min-h-0 bg-[var(--bg-canvas)]">
      {/* Unified Hardware Telemetry & Sync Control Strip (Replaces 3 Debug Cards) */}
      <div className="px-4 py-2.5 bg-[var(--bg-rail)] border-b border-[var(--hairline)] flex items-center justify-between gap-4 flex-wrap">
        <div className="flex items-center gap-6 flex-wrap">
          <div>
            <div className="text-[11.5px] text-[var(--ink-3)]">
              当前生效灵敏度{activeRealDpi !== null && ` · 第 ${device.activeStage + 1} 档`}
            </div>
            <div data-dpi-active={activeRealDpi !== null ? device.activeStage : undefined}
              className="text-[22px] font-bold font-mono-num text-[var(--accent)] leading-tight">
              {activeRealDpi !== null ? `${activeRealDpi} DPI` : '— DPI'}
            </div>
          </div>

          <span className="w-px h-8 bg-[var(--hairline)]" />

          <div>
            <div className="text-[11.5px] text-[var(--ink-3)]">回报率</div>
            <div className="text-[19px] font-bold font-mono-num text-[var(--ink-1)] leading-tight">
              {device.connected ? `${device.hertz} Hz` : '— Hz'}
            </div>
          </div>

          <span className="w-px h-8 bg-[var(--hairline)]" />

          <div>
            <div className="text-[11.5px] text-[var(--ink-3)]">连接与电量</div>
            <div className="text-[14px] font-semibold font-mono-num text-[var(--ink-1)] flex items-center gap-2 mt-0.5">
              <span>{device.statusText}</span>
              {device.battery !== null && (
                <span className="text-[var(--ok)] flex items-center gap-1">
                  <BatteryCharging className="w-4 h-4" />
                  {device.battery}%
                </span>
              )}
            </div>
          </div>

          <span role="status" data-dpi-pending={pendingStage ?? undefined}
            className={`px-2.5 py-1 rounded-md text-[12px] font-semibold flex items-center gap-1.5 border border-[var(--hairline)] ${syncClass}`}>
            {hasChanges
              ? <Clock3 className="w-3.5 h-3.5" aria-hidden="true" />
              : <CheckCircle2 className="w-3.5 h-3.5" aria-hidden="true" />}
            {syncLabel}
          </span>
        </div>

        <div className="flex items-center gap-2 flex-wrap">
          {device.candidateCount > 1 && (
            <Button size="sm" variant="warn" onClick={() => void callBackend('device/startTargetPick').catch((err: Error) => onNotify(err.message, true))}>
              <Crosshair className="w-3.5 h-3.5" />
              {device.targetCaptureRunning ? '取消识别' : '识别目标鼠标'}
            </Button>
          )}
          <Button size="sm" onClick={() => void callBackend('device/refresh').catch((err: Error) => onNotify(err.message, true))} disabled={device.busy || applying}>
            <RefreshCw className={`w-3.5 h-3.5 ${device.busy ? 'animate-spin' : ''}`} /> 刷新
          </Button>
          <Button
            size="sm"
            disabled={!hasChanges || device.busy || applying}
            onClick={() => {
              setDraftDpis([...device.dpis])
              setDraftHertz(device.hertz)
              setRequestedStage(null)
            }}
          >
            撤销更改
          </Button>
          <Button
            size="sm"
            variant="primary"
            data-dpi-apply
            disabled={!canEdit || !hasChanges}
            onClick={() => void applyEdits()}
          >
            <Save className="w-3.5 h-3.5" /> {applying ? '写入中…' : '应用到鼠标'}
          </Button>
          <Button
            size="sm"
            disabled={!device.canWrite || !device.hasRestoreSnapshot || device.busy || applying}
            onClick={() => void restoreSnapshot()}
          >
            <RotateCcw className="w-3.5 h-3.5" /> 恢复备份
          </Button>
        </div>
      </div>

      {/* Main Split Workspace */}
      <div className="performance-split">
        {/* Left: 6-Stage DPI Configuration */}
        <div className="px-4 py-3.5 border-r border-[var(--hairline)] flex flex-col min-h-0 overflow-y-auto">
          <div className="flex items-start justify-between gap-3 mb-4">
            <div>
              <div className="text-[15px] font-bold text-[var(--ink-1)]">DPI 档位</div>
              <div className="text-[12.5px] text-[var(--ink-2)] mt-0.5">
                200–12,000 DPI · 100 DPI 步进
              </div>
              {device.canWrite && (
                <p className="text-[12px] text-[var(--ink-3)] mt-1">选档后点击「应用到鼠标」切换生效档位。</p>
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
              <span className="dpi-track" style={{ '--point': Math.max(12, dpiToSlider(dpi) * 92) + '%' } as React.CSSProperties}>
                <i /><strong>{dpi.toLocaleString('zh-CN')}</strong></span>
              <span>{String(index + 1).padStart(2, '0')}</span>
            </button>)}
          </div>}
          {!device.connected || draftDpis.length === 0 ? (
            <div className="flex-1 flex flex-col items-center justify-center rounded-xl bg-[var(--bg-rail)] border border-dashed border-[var(--hairline-strong)] text-center p-8 gap-2.5">
              <Wifi className="w-9 h-9 text-[var(--ink-3)]" />
              <div className="text-[15px] font-semibold text-[var(--ink-1)]">{device.statusText}</div>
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
            <div className="space-y-1 flex-1 overflow-y-auto pr-1">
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

                    <NumberStepper value={dpi} min={MIN_DPI} max={MAX_DPI} step={100}
                      label={'第 ' + (i + 1) + ' 档 DPI'} disabled={!canEdit}
                      onChange={(value) => setDraftDpis((prev) => prev.map((old, index) => index === i ? value : old))} />

                    <DpiSlider
                      value={dpiToSlider(dpi)}
                      color={color}
                      disabled={!canEdit}
                      onValueChange={(t) => {
                        const v = sliderToDpi(t)
                        setDraftDpis((prev) => prev.map((x, idx) => (idx === i ? v : x)))
                      }}
                    />

                    <div className="text-right font-mono-num text-[12px]">
                      {isModified ? (
                        <span className="text-[var(--warn)]">原 {device.dpis[i]}</span>
                      ) : (
                        <span className="text-[var(--ink-3)]">数值一致</span>
                      )}
                    </div>
                  </div>
                )
              })}
            </div>
          )}

          {device.lastWriteStatus && device.lastWriteStatus !== '尚未执行硬件写入' && (
            <div className="mt-3 pt-3 border-t border-[var(--hairline)] text-[12px] text-[var(--ink-2)] flex items-center justify-between">
              <span>{device.lastWriteStatus}</span>
              <span className="font-mono-num text-[var(--ink-3)]">读回于 {device.lastReadAt}</span>
            </div>
          )}
        </div>

        {/* Right: Polling Rate & Authentic Motion Sampling Lab */}
        <div className="px-4 py-3.5 flex flex-col gap-5 min-h-0 overflow-y-auto bg-[var(--bg-chrome)]/40">
          <div>
            <div className="flex items-center justify-between mb-3">
              <div>
                <div className="text-[15px] font-bold text-[var(--ink-1)]">设备设定回报率</div>
                <div className="text-[12.5px] text-[var(--ink-2)] mt-0.5">当前档位以配置通道读回为准</div>
              </div>
              {device.connected && draftHertz !== device.hertz && (
                <span className="font-mono-num text-[12px] text-[var(--warn)]">
                  {device.hertz} → {draftHertz} Hz
                </span>
              )}
            </div>

            <div className="grid grid-cols-4 gap-2">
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
                    className={`py-2 px-2 rounded-md border text-center cursor-pointer transition-colors disabled:opacity-40 shadow-[inset_0_1px_0_var(--surface-sheen)] ${
                      selected
                        ? 'bg-[var(--accent-soft)] border-[var(--accent)] text-[var(--ink-1)]'
                        : 'bg-[var(--bg-control)] border-[var(--hairline)] hover:border-[var(--hairline-strong)] text-[var(--ink-2)]'
                    }`}
                  >
                    <div className="font-mono-num text-[16px] font-bold">{hz}</div>
                    <div className={`text-[11.5px] mt-0.5 ${selected ? 'text-[var(--accent-hi)]' : 'text-[var(--ink-3)]'}`}>
                      {(1000 / hz).toFixed(0)} ms{isReal ? ' · 当前' : ''}
                    </div>
                  </button>
                )
              })}
            </div>
          </div>

          <div className="h-px bg-[var(--hairline)]" />

          {/* Live Polling Rate Measurement (Strictly Real Data — No Fake Waves) */}
          <div className="space-y-2.5">
            <div className="flex items-center justify-between gap-2">
              <div>
                <div className="text-[14px] font-semibold text-[var(--ink-1)] flex items-center gap-1.5">
                  <Activity className="w-4 h-4 text-[var(--accent)]" /> 主机移动报告采样（10 秒）
                </div>
                <div className="text-[12px] text-[var(--ink-3)] mt-0.5">按 Windows 收到的非零移动报告估算</div>
              </div>
              <div className="flex gap-1.5 shrink-0">
                <Button
                  size="xs"
                  variant={motion.active && motion.measuringRate ? 'warn' : 'default'}
                  disabled={motion.active}
                  onClick={() => void startRateSample()}
                >
                  {motion.active && motion.measuringRate ? '采样进行中…' : '测量回报率'}
                </Button>
                {motion.active && motion.measuringRate && (
                  <Button size="xs" onClick={() => void callBackend('motion/cancel').catch((err: Error) => onNotify(err.message, true))}>取消</Button>
                )}
              </div>
            </div>

            <div className="rounded-lg bg-[var(--bg-rail)] border border-[var(--hairline)] shadow-[inset_0_1px_0_var(--surface-sheen)] p-3 space-y-2">
              {ratePolylinePoints ? (
                <svg width="100%" height="64" viewBox="0 0 420 64" className="overflow-visible">
                  <line x1="0" y1="32" x2="420" y2="32" stroke="var(--hairline)" strokeDasharray="4 4" />
                  <polyline
                    points={ratePolylinePoints}
                    fill="none"
                    stroke="var(--accent)"
                    strokeWidth="2.2"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                  />
                </svg>
              ) : (
                <div className="h-16 flex items-center justify-center border border-dashed border-[var(--hairline-strong)] rounded-md text-[12px] text-[var(--ink-3)]">
                  {motion.active && motion.measuringRate
                    ? '正在快速移动采样，请持续划圈…'
                    : '等待采样'}
                </div>
              )}

              <div className="flex items-center justify-between gap-2 text-[12.5px] font-mono-num text-[var(--ink-1)]">
                <span className="truncate font-sans text-[var(--ink-2)]">{motion.rateText}</span>
                {motion.active && motion.measuringRate && (
                  <span className="text-[var(--accent-hi)] shrink-0">
                    {motion.reports} 包 · {(motion.elapsedMs / 1000).toFixed(1)}s
                  </span>
                )}
              </div>
            </div>
          </div>

          <div className="h-px bg-[var(--hairline)]" />

          {/* Horizontal 5cm Displacement Check */}
          <div className="space-y-2.5">
            <div className="flex items-center justify-between gap-2">
              <div>
                <div className="text-[14px] font-semibold text-[var(--ink-1)] flex items-center gap-1.5">
                  <MoveHorizontal className="w-4 h-4 text-[var(--ok)]" /> 水平移动对比测量 (5 cm)
                </div>
                <div className="text-[12px] text-[var(--ink-3)] mt-0.5">沿直尺水平移动对比不同灵敏度的实际光标行程</div>
              </div>
              <div className="flex gap-1.5 shrink-0">
                <Button
                  size="xs"
                  variant={motion.active && !motion.measuringRate ? 'warn' : 'default'}
                  disabled={motion.active && motion.measuringRate}
                  onClick={() => void toggleDisplacement()}
                >
                  {motion.active && !motion.measuringRate ? '结束位移' : '测量位移'}
                </Button>
                {motion.active && (
                  <Button size="xs" onClick={() => void callBackend('motion/cancel').catch((err: Error) => onNotify(err.message, true))}>取消</Button>
                )}
              </div>
            </div>

            <div className="rounded-lg bg-[var(--bg-rail)] border border-[var(--hairline)] shadow-[inset_0_1px_0_var(--surface-sheen)] p-3 text-[12.5px] text-[var(--ink-2)] font-mono-num">
              <span className="font-sans">{motion.displacementText}</span>
              {motion.active && !motion.measuringRate && (
                <span className="ml-2 text-[var(--ok)]">
                  (实时 X {motion.x} / Y {motion.y})
                </span>
              )}
            </div>
          </div>
        </div>
      </div>
    </div>
  )
}
