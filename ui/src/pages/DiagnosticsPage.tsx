import { useEffect, useMemo, useState, type ReactNode } from 'react'
import { Activity, AlertCircle, ChevronRight, Clipboard, Cpu, Download, Mouse, RefreshCw, Search, Volume2 } from 'lucide-react'
import { callBackend } from '../lib/bridge'
import { diagnosticCategory, diagnosticLevel, filterDiagnosticLogs, formatUptime } from '../lib/diagnostics'
import { batteryDisplay, connectionLabels, timeLabel } from '../lib/deviceEvidence'
import type { DeviceReadingDto, DiagnosticLogDto, DiagnosticsRuntimeDto, EngineStateDto } from '../types/driver'
import { Button, ObsidianInput, RadixSelect } from '../components/ui/Controls'
import { DeviceConnectionDetails } from '../components/DeviceConnectionDetails'
import './diagnostics.css'

const probeLabels: Record<NonNullable<DeviceReadingDto['probe']>['result'], string> = {
  Success: '参数读取成功',
  ReceiverOffline: '接收器存在，鼠标未响应',
  NotDetected: '未发现配置接口',
  Ambiguous: '检测到多个配置接口',
  Timeout: '设备回复超时',
  IoError: '设备通信中断',
  InvalidReply: '设备配置回复无效',
  Interrupted: '读取期间连接发生变化',
  Unexpected: '读取失败',
}

const batteryLabels: Record<DeviceReadingDto['batteryStatus'], string> = {
  NotRead: '无数据',
  Reported: '设备原始百分比',
  Timeout: '查询超时',
  InvalidReply: '回复格式异常',
  IoError: '通信失败',
}

const severityOptions = [
  { value: 'all', label: '全部级别' },
  { value: 'info', label: '信息' },
  { value: 'warn', label: '警告' },
  { value: 'error', label: '错误' },
]

function hexByte(value: number | null) {
  return value === null ? '—' : '0x' + value.toString(16).toUpperCase().padStart(2, '0')
}

function DiagnosticRow({ label, children }: { label: string; children: ReactNode }) {
  return <div className="diag-detail"><dt>{label}</dt><dd>{children}</dd></div>
}

export function DiagnosticsPage({ appVersion, buildChannel, engine, device, logs, onNotify }: {
  appVersion: string
  buildChannel: string
  engine: EngineStateDto
  device: DeviceReadingDto
  logs: DiagnosticLogDto[]
  onNotify: (message: string, isError?: boolean) => void
}) {
  const [runtime, setRuntime] = useState<DiagnosticsRuntimeDto | null>(null)
  const [level, setLevel] = useState('all')
  const [query, setQuery] = useState('')
  const [exporting, setExporting] = useState(false)
  const visibleLogs = useMemo(() => filterDiagnosticLogs(logs, level, query), [logs, level, query])

  useEffect(() => {
    let active = true
    function updateRuntime() {
      void callBackend<DiagnosticsRuntimeDto>('diagnostics/getRuntime', undefined, 4000)
        .then((current) => { if (active) setRuntime(current) }, () => {})
    }
    updateRuntime()
    const timer = window.setInterval(updateRuntime, 5000)
    return () => { active = false; window.clearInterval(timer) }
  }, [])

  async function execute(action: string, success?: string) {
    try {
      const result = await callBackend(action)
      if (success && result !== false) onNotify(success)
    } catch (error) {
      onNotify((error as Error).message, true)
    }
  }

  async function exportReport() {
    setExporting(true)
    try { await execute('diagnostics/exportReport', '已导出诊断报告') }
    finally { setExporting(false) }
  }

  const probe = device.probe
  const battery = batteryDisplay(device)
  const version = appVersion.match(/\(([^)]+)\)$/)?.[1] ?? appVersion
  const hasDpi = device.connected && device.activeStage >= 0 && device.activeStage < device.dpis.length

  return (
    <div className="diag-page">
      <header className="diag-header">
        <div className="diag-heading">
          <Activity size={21} aria-hidden="true" />
          <h1>运行诊断</h1>
        </div>
        <div className="diag-actions">
          <Button size="xs" onClick={() => void execute('diagnostics/copyReport', '已复制诊断报告')}>
            <Clipboard size={14} aria-hidden="true" />复制报告
          </Button>
          <Button size="xs" disabled={exporting} onClick={() => void exportReport()}>
            <Download size={14} aria-hidden="true" />导出报告
          </Button>
        </div>
      </header>

      <div className="diag-body">
        <div className="diag-overview">
          <section className="diag-section" aria-labelledby="diag-engine-title">
            <h2 id="diag-engine-title"><Cpu size={16} aria-hidden="true" />输入与安全</h2>
            <dl>
              <DiagnosticRow label="鼠标钩子"><span data-tone={engine.ready ? 'ok' : 'danger'}>{engine.ready ? '已安装' : '不可用'}</span></DiagnosticRow>
              <DiagnosticRow label="原始输入">{engine.rawReady ? '已注册' : '未注册'}</DiagnosticRow>
              <DiagnosticRow label="按键映射"><span data-tone={engine.paused ? 'warn' : 'ok'}>{engine.paused ? '已暂停' : '已启用'}</span></DiagnosticRow>
              <DiagnosticRow label="释放账本">{engine.releasePending ? '有输入待释放' : '已清空'}</DiagnosticRow>
              <DiagnosticRow label="紧急停止快捷键">
                <span data-tone={engine.hotkeyRegistered ? undefined : 'warn'}>{engine.hotkeyText}</span>
                {!!engine.hotkeyError && <small>Windows 错误 {engine.hotkeyError}</small>}
              </DiagnosticRow>
            </dl>
            {engine.pauseReason && <p className="diag-callout"><AlertCircle size={14} aria-hidden="true" />{engine.pauseReason}</p>}
            <div className="diag-actions diag-section-actions">
              <Button size="xs" variant={engine.paused ? 'ok' : 'warn'} onClick={() => void execute('engine/togglePause')}>
                {engine.paused ? '启用映射' : '安全暂停'}
              </Button>
              <Button size="xs" variant="danger" onClick={() => void execute('engine/emergencyStop')}>紧急停止</Button>
              {!engine.hotkeyRegistered && <Button size="xs" onClick={() => void execute('diagnostics/retryHotkey')}>重试注册</Button>}
            </div>
          </section>

          <section className="diag-section" aria-labelledby="diag-device-title">
            <div className="diag-section-head">
              <h2 id="diag-device-title"><Mouse size={16} aria-hidden="true" />设备通信</h2>
              <div className="diag-actions">
                <DeviceConnectionDetails device={device} />
                <Button size="xs" variant="ghost" disabled={device.busy} onClick={() => void execute('device/refresh')}>
                  <RefreshCw size={13} aria-hidden="true" />刷新
                </Button>
              </div>
            </div>
            <dl>
              <DiagnosticRow label="连接">{device.statusText}</DiagnosticRow>
              <DiagnosticRow label="Windows 输入接口">
                {device.input.interfaces === null ? '未取得枚举结果' :
                  device.input.interfaces.map((mode) => connectionLabels[mode]).join('、') || '未枚举到已识别接口'}
                {device.input.recentKind && <small title={device.input.recentAt ?? undefined}>
                  {connectionLabels[device.input.recentKind]} · 输入识别于 {timeLabel(device.input.recentAt)}
                </small>}
              </DiagnosticRow>
              <DiagnosticRow label="固件">{device.firmware ?? '未知'}</DiagnosticRow>
              <DiagnosticRow label="参数读回">{hasDpi ? `${device.dpis[device.activeStage]} DPI · ${device.hertz} Hz` : '—'}</DiagnosticRow>
              <DiagnosticRow label="设备电量">
                <span data-tone={battery.low ? 'warn' : undefined}>
                  {device.battery === null ? batteryLabels[device.batteryStatus] ?? '无数据' :
                    `${device.battery}%${battery.low ? ' · 低电量' : ''}`}
                </span>
                {device.batteryReadAt && <small title={device.batteryReadAt}>
                  {device.battery !== null ? '原始读数 · ' : ''}{timeLabel(device.batteryReadAt)}
                </small>}
                {battery.previous && <small title={device.previousBatteryAt ?? undefined}>
                  上次电量 {battery.percent}% · {timeLabel(device.previousBatteryAt)}
                </small>}
              </DiagnosticRow>
              {device.batteryReplyLength !== null && <DiagnosticRow label="电量原始回复">
                {device.batteryReplyLength} 字节
                <small>[8] {hexByte(device.batteryRawByte8)} · [9] {hexByte(device.batteryRawByte9)}</small>
              </DiagnosticRow>}
              <DiagnosticRow label="最近读取">
                {probe ? probeLabels[probe.result] : '尚未读取'}
                {probe && <small title={probe.finishedAt}>{timeLabel(probe.finishedAt)} · {probe.elapsedMs} ms</small>}
              </DiagnosticRow>
            </dl>
          </section>

          <section className="diag-section" aria-labelledby="diag-app-title">
            <h2 id="diag-app-title">关于 X11PRO Console</h2>
            <dl>
              <DiagnosticRow label="版本">{version}</DiagnosticRow>
              {buildChannel !== 'Desktop Console' && <DiagnosticRow label="构建渠道">{buildChannel}</DiagnosticRow>}
              <DiagnosticRow label="源码提交">
                <span className="font-mono-num" title={runtime?.sourceRevision ?? undefined}>
                  {runtime ? runtime.sourceRevision?.slice(0, 12) ?? '未知' : '—'}
                </span>
              </DiagnosticRow>
              <DiagnosticRow label="运行时间"><span data-diagnostics-uptime>{runtime ? formatUptime(runtime.uptimeSeconds) : '—'}</span></DiagnosticRow>
              <DiagnosticRow label="本地日志">{engine.traceEnabled ? '可写入' : '不可用'}</DiagnosticRow>
            </dl>
            <p className="diag-note">蛙蛇 X11PRO 非官方开源配置工具。组件许可随程序附带。</p>
          </section>
        </div>

        <section className="diag-event-panel" aria-labelledby="diag-events-title">
          <div className="diag-events-head">
            <h2 id="diag-events-title">会话日志 <span>{visibleLogs.length} / {logs.length}</span></h2>
            <Button size="xs" variant="ghost" onClick={() => void execute('diagnostics/markSystemBeep', '已记下提示音时间')}>
              <Volume2 size={14} aria-hidden="true" />标记提示音
            </Button>
          </div>
          <div className="diag-filters">
            <div className="diag-search">
              <Search size={15} aria-hidden="true" />
              <ObsidianInput type="search" aria-label="搜索日志" placeholder="搜索消息、类别或时间" value={query} onChange={(event) => setQuery(event.target.value)} />
            </div>
            <RadixSelect label="日志级别" value={level} onValueChange={setLevel} options={severityOptions} />
          </div>
          <div className="diag-log-viewport" tabIndex={0} aria-label="本次会话的日志列表">
            {visibleLogs.length === 0 ? <p className="diag-empty">{logs.length ? '没有符合条件的事件' : '暂无会话事件'}</p> :
              <ol className="diag-logs">
                {visibleLogs.map((log) => <li className="diag-event" data-level={log.level} key={log.id}>
                  <details>
                    <summary className="diag-event-summary">
                      <ChevronRight size={14} aria-hidden="true" />
                      <time className="font-mono-num" dateTime={log.timestamp}>{log.time}</time>
                      <span className="diag-level">{diagnosticLevel[log.level]}</span>
                      <span className="diag-category">{diagnosticCategory(log.category)}</span>
                      <span className="diag-event-preview">{log.message}</span>
                    </summary>
                    <div className="diag-event-detail">
                      <p>{log.message}</p>
                      <div>
                        <time className="font-mono-num" dateTime={log.timestamp}>{log.timestamp}</time>
                        <Button size="xs" variant="ghost" onClick={() => {
                          void callBackend('diagnostics/copyLog', { id: log.id })
                            .then(() => onNotify('已复制该条日志'), (error: Error) => onNotify(error.message, true))
                        }}><Clipboard size={13} />复制此条</Button>
                      </div>
                    </div>
                  </details>
                </li>)}
              </ol>}
          </div>
          <p className="diag-note diag-report-note">报告包含设备状态和事件摘要。详细日志留在此页和本机日志目录。</p>
        </section>
      </div>
    </div>
  )
}
