import { useEffect, useRef, useState } from 'react'
import {
  Activity,
  Battery,
  Bluetooth,
  CircleAlert,
  CheckCircle2,
  Clock3,
  Crosshair,
  RefreshCw,
  RotateCcw,
  Save,
  Wifi,
} from 'lucide-react'
import { callBackend } from '../lib/bridge'
import { batteryDisplay, batteryLabels, hardwareMetrics, timeLabel } from '../lib/deviceEvidence'
import type { DeviceReadingDto, MotionStateDto } from '../types/driver'
import { Button, DpiSlider, NumberStepper } from '../components/ui/Controls'
import { HardwareLab } from '../components/HardwareLab'
import { BluetoothLinkDetails } from '../components/BluetoothLinkDetails'
import { labModes, type LabMode } from '../lib/hardwareLab'
import './performance.css'

const STAGE_COLORS = ['#ef4444', '#ff6b2c', '#27d17f', '#f5b041', '#a78bfa', '#ec4899']
const POLLING_RATES = [125, 250, 500, 1000]
const MIN_DPI = 200
const MAX_DPI = 12000
const DPI_STEP = 100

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

  const [labMode, setLabMode] = useState<LabMode | null>(null)
  const [applyError, setApplyError] = useState('')

  useEffect(() => {
    if (draftSource.current === readingKey) return
    draftSource.current = readingKey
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

  if (labMode) return <HardwareLab initialMode={labMode} device={device} onBack={() => setLabMode(null)} />

  if (device.connectionKind === 'Bluetooth') {
    const ble = device.bluetooth
    const { percent } = hardwareMetrics(device)
    const sampleReady = device.connected && device.input.recentKind === 'Bluetooth' && !device.busy && !motion.active
    return (
      <div className="performance-root" aria-label="蓝牙性能设置" data-bluetooth-performance>
        <header className="performance-header">
          <div className="performance-title">
            <h1>蓝牙性能</h1>
            <div className="performance-device"><Bluetooth size={15} aria-hidden="true" />{device.statusText}</div>
          </div>
          <Button size="sm" onClick={() => void refreshReading()} disabled={device.busy}>
            <RefreshCw size={14} className={device.busy ? 'animate-spin' : ''} />{device.busy ? '正在读取' : '刷新'}
          </Button>
        </header>
        <div className="performance-scroll">
          <section className="performance-telemetry" aria-label="蓝牙硬件读回">
            {['当前 DPI', '设定回报率'].map(label => <div key={label}>
              <div className="text-[12px] text-[var(--ink-2)]">{label}</div>
              <strong className="text-[16px]">{device.connected ? '未读回' : '等待连接'}</strong>
            </div>)}
            <div>
              <div className="text-[12px] text-[var(--ink-2)]">硬件电量</div>
              <strong className="text-[14px]">{percent !== null ? `${percent}%` :
                device.batteryStatus === 'WindowsCached' ? '仅有系统缓存' : batteryLabels[device.batteryStatus]}</strong>
              {percent !== null && <small>{ble?.batteryCharacteristic} · {timeLabel(device.batteryReadAt)}</small>}
            </div>
          </section>
          {ble && (ble.link || ble.disconnectedAt || ble.connectedSince) &&
            <section className="performance-panel mt-3" aria-labelledby="ble-link-title">
              <h2 id="ble-link-title"><Bluetooth size={16} aria-hidden="true" /> 蓝牙链路</h2>
              <BluetoothLinkDetails details={ble} />
              <p className="text-[12px] text-[var(--ink-2)] mt-3">连接间隔描述蓝牙通信时序，无法据此确定鼠标设定回报率。</p>
            </section>}
          {device.recoveryState === 'Uncertain' && <p className="performance-error" role="status">{device.recoveryNote}</p>}
          <section className="performance-panel measurements-panel mt-3" aria-labelledby="ble-lab-title">
            <div className="performance-panel-heading"><div>
              <h2 id="ble-lab-title"><Activity size={16} aria-hidden="true" /> 硬件实验室 · 软件实测</h2>
              <p className="text-[12px] text-[var(--ink-2)] mt-1">
                {device.connected && device.input.recentKind === 'Bluetooth' ? '用直尺量取移动距离可估算 CPI。连续移动可测主机收到的报告频率。'
                  : '请先移动蓝牙鼠标，确认检测目标。'}
              </p>
            </div></div>
            <div className="lab-links">{(Object.keys(labModes) as LabMode[]).map(mode =>
              <Button key={mode} data-open-lab={mode} disabled={!sampleReady} onClick={() => setLabMode(mode)}>{labModes[mode]}</Button>)}</div>
            {ble?.measuredCpi != null && <p className="mt-2 text-[13px]">估算灵敏度 · {Math.round(ble.measuredCpi)} CPI · {timeLabel(ble.cpiMeasuredAt)}</p>}
            {ble?.measuredHz != null && <p className="mt-2 text-[13px]">主机收到的报告 · {ble.measuredHz.toFixed(1)} Hz · {timeLabel(ble.hzMeasuredAt)}</p>}
            <p className="text-[12px] text-[var(--ink-2)] mt-3">
              可用鼠标的 DPI 键切换档位。要读取或调整板载参数，请切换至 2.4G。
            </p>
          </section>
        </div>
      </div>
    )
  }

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
          <section className="performance-panel measurements-panel" aria-label="硬件实验室">
            <div className="performance-panel-heading"><div>
              <h2><Activity size={16} aria-hidden="true" /> 硬件实验室</h2>
              <p className="text-[12px] text-[var(--ink-3)] mt-1">在前台测量目标鼠标，查看或导出本地检测报告。</p>
            </div></div>
            <div className="lab-links">{(Object.keys(labModes) as LabMode[]).map(mode =>
              <Button key={mode} data-open-lab={mode} disabled={motion.active} onClick={() => setLabMode(mode)}>{labModes[mode]}</Button>)}</div>
          </section>
        </div>
      </div>
      </div>
    </div>
  )
}
