import { Activity, AlertCircle, Cpu, PauseCircle, PlayCircle, ShieldAlert, Square } from 'lucide-react'
import { callBackend } from '../lib/bridge'
import type { DeviceReadingDto, DiagnosticLogDto, EngineStateDto } from '../types/driver'
import { Button } from '../components/ui/Controls'

export function DiagnosticsPage({
  appVersion,
  buildChannel,
  engine,
  device,
  logs,
  onNotify,
}: {
  appVersion: string
  buildChannel: string
  engine: EngineStateDto
  device: DeviceReadingDto
  logs: DiagnosticLogDto[]
  onNotify: (message: string, isError?: boolean) => void
}) {
  return (
    <div className="diagnostics-workspace grid grid-cols-[1fr_1.15fr] h-full min-h-0 bg-[var(--bg-canvas)]">
      {/* Engine telemetry, compatibility, and attribution */}
      <div className="px-4 py-3.5 border-r border-[var(--hairline)] flex flex-col gap-5 min-h-0 overflow-y-auto">
        <div className="space-y-3">
          <div className="flex items-center justify-between gap-2">
            <div className="text-[15px] font-bold text-[var(--ink-1)] flex items-center gap-2">
              <Cpu className="w-4 h-4 text-[var(--accent)]" /> 底层输入引擎与安全状态
            </div>
            <div className="flex gap-2">
              <Button
                size="xs"
                variant={engine.paused ? 'ok' : 'warn'}
                onClick={() => void callBackend('engine/togglePause').catch((err: Error) => onNotify(err.message, true))}
              >
                {engine.paused ? <PlayCircle className="w-3.5 h-3.5" /> : <PauseCircle className="w-3.5 h-3.5" />}
                {engine.paused ? '启用映射' : '安全暂停'}
              </Button>
              <Button size="xs" variant="danger" onClick={() => void callBackend('engine/emergencyStop').catch((err: Error) => onNotify(err.message, true))}>
                <Square className="w-3 h-3" /> 紧急停止
              </Button>
            </div>
          </div>

          <div className="diagnostics-workspace grid grid-cols-2 gap-2.5 text-[12.5px]">
            <div className="p-3 rounded-lg bg-[var(--bg-rail)] border border-[var(--hairline)] shadow-[inset_0_1px_0_var(--surface-sheen)]">
              <div className="text-[var(--ink-3)] text-[12px]">独立鼠标钩子线程 (WH_MOUSE_LL)</div>
              <div className={`font-semibold mt-1 ${engine.ready ? 'text-[var(--ok)]' : 'text-[var(--danger)]'}`}>
                {engine.ready ? '独立消息线程就绪' : '钩子不可用'}
              </div>
            </div>
            <div className="p-3 rounded-lg bg-[var(--bg-rail)] border border-[var(--hairline)] shadow-[inset_0_1px_0_var(--surface-sheen)]">
              <div className="text-[var(--ink-3)] text-[12px]">映射总控与全局热键</div>
              <div className="font-semibold mt-1 text-[var(--ink-1)]">
                {engine.paused ? '已暂停' : '映射开启'} ·{' '}
                <span className="font-mono-num text-[12px] text-[var(--ink-2)]">{engine.hotkeyText}</span>
              </div>
            </div>
            <div className="p-3 rounded-lg bg-[var(--bg-rail)] border border-[var(--hairline)] shadow-[inset_0_1px_0_var(--surface-sheen)]">
              <div className="text-[var(--ink-3)] text-[12px]">原始输入 (Raw Input) / 释放账本</div>
              <div className="font-mono-num text-[12px] mt-1 text-[var(--ink-1)]">
                Raw={engine.rawReady ? 'Ready' : 'Off'} · 待释放={engine.releasePending ? 'Pending' : 'Clean'}
              </div>
            </div>
            <div className="p-3 rounded-lg bg-[var(--bg-rail)] border border-[var(--hairline)] shadow-[inset_0_1px_0_var(--surface-sheen)]">
              <div className="text-[var(--ink-3)] text-[12px]">配置目录与输入跟踪</div>
              <div className="font-mono-num text-[12px] mt-1 text-[var(--ink-2)] truncate" title={engine.diskFolder}>
                {engine.diskFolder} ({engine.traceEnabled ? '本地日志开启' : '本地日志不可用'})
              </div>
            </div>
          </div>

          {engine.pauseReason && (
            <div className="p-3 rounded-lg bg-[var(--warn)]/12 border border-[var(--warn)]/38 text-[var(--warn)] text-[12.5px] flex items-start gap-2">
              <AlertCircle className="w-4 h-4 shrink-0 mt-0.5" />
              <span>最近安全暂停原因：{engine.pauseReason}</span>
            </div>
          )}
        </div>

        <div className="h-px bg-[var(--hairline)]" />

        <div className="space-y-2 text-[12.5px] text-[var(--ink-2)]">
          <div className="text-[14px] font-bold text-[var(--ink-1)] flex items-center gap-2">
            <ShieldAlert className="w-4 h-4 text-[var(--warn)]" /> 关于 X11PRO Console
          </div>
          <div>
            版本 <span className="text-[var(--ink-1)] font-mono-num">{appVersion}</span>
            <span className="ml-2 px-1.5 py-0.5 rounded bg-[var(--bg-control)] border border-[var(--hairline)] text-[11px] text-[var(--ink-2)] whitespace-nowrap inline-block">{buildChannel}</span>
          </div>
          <div>
            蛙蛇 X11PRO 非官方开源鼠标配置软件。
          </div>
          <ul className="list-disc pl-5 space-y-1 text-[12px] text-[var(--ink-2)]">
            <li>侧键映射与通用宏由本机 Windows 软件执行。</li>
            <li>多键重叠、部分系统提示音及长时间运行仍需更多实机验证。</li>
            <li>设备状态 {device.connected ? `${device.statusText} (FW ${device.firmware ?? '未知'})` : device.statusText}</li>
          </ul>
        </div>

        <div className="h-px bg-[var(--hairline)]" />

        <div className="space-y-1.5 text-[12px] text-[var(--ink-3)] leading-relaxed">
          <div className="text-[13.5px] font-bold text-[var(--ink-1)]">第三方组件</div>
          <p className="text-[var(--ink-2)]">
            本软件使用 Microsoft WebView2、React、Radix UI、Motion、Lucide 和其他开源组件。完整许可随软件附带。
          </p>
        </div>
      </div>

      {/* Right: Real-Time Event & Error Diagnostic Stream */}
      <div className="px-4 py-3.5 flex flex-col min-h-0 bg-[var(--bg-chrome)]/40">
        <div className="flex items-center justify-between mb-3 shrink-0">
          <div className="text-[15px] font-bold text-[var(--ink-1)] flex items-center gap-2">
            <Activity className="w-4 h-4 text-[var(--accent)]" /> 实时诊断与运行日志
          </div>
          <Button
            size="xs"
            title="为诊断日志记下当前时间"
            onClick={() => void callBackend('diagnostics/markSystemBeep')
              .catch((error: Error) => onNotify(error.message, true))}
          >
            标记刚听到提示音
          </Button>
        </div>

        <div className="flex-1 overflow-y-auto space-y-1.5 font-mono-num text-[12px] pr-1">
          {logs.length === 0 ? (
            <div className="py-12 text-center text-[var(--ink-3)]">暂无诊断日志</div>
          ) : (
            [...logs].reverse().map((log, i) => (
              <div
                key={`${log.time}-${i}`}
                className={`px-3 py-2 rounded-lg border flex items-start gap-2.5 ${
                  log.level === 'error'
                    ? 'bg-[var(--danger)]/12 border-[var(--danger)]/32 text-[var(--danger)]'
                    : log.level === 'warn'
                      ? 'bg-[var(--warn)]/10 border-[var(--warn)]/30 text-[var(--warn)]'
                      : 'bg-[var(--bg-rail)] border-[var(--hairline)] text-[var(--ink-1)]'
                }`}
              >
                <span className="text-[var(--ink-3)] shrink-0">{log.time}</span>
                <span className="px-1.5 py-0.5 rounded bg-[var(--bg-control)] border border-[var(--hairline)] text-[var(--ink-2)] uppercase text-[10.5px] shrink-0">
                  {log.category}
                </span>
                <span className="break-all select-text font-sans">{log.message}</span>
              </div>
            ))
          )}
        </div>
      </div>
    </div>
  )
}
