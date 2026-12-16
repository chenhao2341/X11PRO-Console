export type MacroMode = '单次' | '定次循环' | '按住执行' | '再次按下停止'

export type NavTab = 'home' | 'macro' | 'buttons' | 'performance' | 'profiles' | 'diagnostics'

export interface WindowStateDto {
  maximized: boolean
  width: number
  height: number
  dpiScale: number
}

export interface MacroDto {
  name: string
  category: string
  pack?: string
  favorite?: boolean
  note?: string | null
  source?: string | null
  sourceSlot?: number
  batch?: string | null
  edited?: boolean
  mode: string
  repeat: number
  sideSwitchTakeover: boolean
  switchDelayMs: number
  lines: string[]
}

export interface ProfileDto {
  name: string
  application: string
  bindings: string[]
  shortcuts: string[]
}

export interface EngineStateDto {
  ready: boolean
  paused: boolean
  pauseReason: string | null
  capturing: boolean
  recording: boolean
  runningName: string | null
  releasePending: boolean
  rawReady: boolean
  hotkeyText: string
  hotkeyRegistered: boolean
  hotkeyError: number
  activeProfileName: string
  selectedProfileName: string
  matchApp: boolean
  traceEnabled: boolean
  diskFolder: string
  macroPackFolder: string
}

export type MouseConnection = 'Receiver' | 'Wired' | 'Bluetooth'

export interface SensorReportFields {
  lightMode: number
  lod: number
  sensorFlags: number
  keyResponse: number
  sleep: number
  highSpeed: number
  scroll: number
  wakeAndLight: number
}

export interface DeviceReadingDto {
  busy: boolean
  connected: boolean
  statusText: string
  infoText: string
  noteText: string
  connectionKind: MouseConnection | 'None' | 'ReceiverOffline' | 'MultiCandidate'
  firmware: string | null
  battery: number | null
  batteryStatus: 'NotRead' | 'Reported' | 'Timeout' | 'InvalidReply' | 'IoError' | 'WindowsCached' |
    'NotExposed' | 'NotReadable' | 'Unavailable'
  batteryReadAt: string | null
  previousBattery: number | null
  previousBatteryAt: string | null
  batteryReplyLength: number | null
  batteryRawByte8: number | null
  batteryRawByte9: number | null
  input: {
    interfaces: MouseConnection[] | null
    recentKind: MouseConnection | null
    recentAt: string | null
  }
  probe: DeviceProbeDto | null
  bluetooth: BluetoothDetailsDto | null
  activeStage: number
  stageCount: number
  hertz: number
  dpis: number[]
  canWrite: boolean
  canCheckOnboard: boolean
  sensorFields: SensorReportFields | null
  hasPendingSnapshot: boolean
  hasRestoreSnapshot: boolean
  recoveryState: 'None' | 'Original' | 'Confirmed' | 'Uncertain'
  recoveryNote: string
  lastWriteStatus: string
  lastReadAt: string
  lastConfigSource?: MouseConnection | null
  lastConfigAt?: string | null
  candidateCount: number
  targetCaptureRunning: boolean
  candidateDescriptions: string[]
  onboardStatus: string
  onboardSlots: string[] | null
}

export interface DeviceProbeDto {
  result: 'Success' | 'ReceiverOffline' | 'NotDetected' | 'Ambiguous' | 'Timeout' | 'IoError' |
    'InvalidReply' | 'Interrupted' | 'Unexpected' | 'Deferred' | 'BluetoothConnected' | 'BluetoothPaired' |
    'BluetoothDetected' | 'BluetoothAmbiguous'
  transport?: 'USB' | 'Bluetooth' | null
  finishedAt: string
  elapsedMs: number
}

export interface BluetoothDetailsDto {
  state: 'Detected' | 'Paired' | 'Connected' | 'Ambiguous'
  gattStatus: string
  services: string[]
  firmware: string | null
  software: string | null
  hardware: string | null
  model: string | null
  manufacturer: string | null
  measuredCpi: number | null
  cpiMeasuredAt: string | null
  measuredHz: number | null
  hzMeasuredAt: string | null
  link: BluetoothLinkDto | null
  gattReadAt: string | null
  inputResumedAt?: string | null
  batteryProbe?: string | null
  batteryCharacteristic?: string | null
  preferred?: { minMs: number; maxMs: number; latencyEvents: number; supervisionTimeoutMs: number } | null
  hid?: { page: number; usage: number; inputBytes: number; outputBytes: number; featureBytes: number }[] | null
  connectedSince: string | null
  disconnectedAt: string | null
  reconnectedAt: string | null
}

export interface BluetoothLinkDto {
  intervalMs: number
  latencyEvents: number
  supervisionTimeoutMs: number
  txPhy: string | null
  rxPhy: string | null
}

export interface DiagnosticsRuntimeDto {
  sourceRevision: string | null
  uptimeSeconds: number
}

export interface MotionStateDto {
  active: boolean
  measuringRate: boolean
  rateText: string
  displacementText: string
  estimatedHz: number | null
  reports: number
  x: number
  y: number
  elapsedMs: number
}

export interface DiagnosticLogDto {
  id: number
  time: string
  timestamp: string
  level: 'info' | 'warn' | 'error'
  category: string
  message: string
}

export interface LegacyPreviewRowDto {
  rowIndex: number
  file: string
  name: string
  problem: string | null
  isExtra: boolean
  slot: number
  macro: MacroDto | null
}

export interface MacroFolder { name: string; pinned: boolean; location: string | null }
export interface ImportBatch { Id: string; Pack: string; ImportedAt: string; Added: number; Reverted: number }

export interface MacroPackPreviewDto {
  token: string
  relocating?: boolean
  packName: string
  rows: LegacyPreviewRowDto[]
}

export interface MacroPackImportResult {
  addedCount: number
  skippedCount: number
  packName: string
}

export interface SessionSnapshotDto {
  appVersion: string
  buildChannel: string
  recoveryNotice: string | null
  window?: WindowStateDto
  engine: EngineStateDto
  device: DeviceReadingDto
  motion: MotionStateDto
  macros: MacroDto[]
  macroFolders: MacroFolder[]
  importHistory: ImportBatch[]
  libraryRevision: number
  profiles: ProfileDto[]
  diagnostics: DiagnosticLogDto[]
  uiDraftJson: string | null
}

export interface ParsedStepView {
  raw: string
  kind: '按键' | '按下' | '松开' | '点击' | '鼠标按下' | '鼠标松开' | '移动' | '等待' | '未知'
  value: string
  delayMs: number
  valid: boolean
}

export function parseStepDisplay(line: string): ParsedStepView {
  const trimmed = line.trim()
  const match = /^([^ \t]+)[ \t]+(.+)$/.exec(trimmed)
  if (!match) return { raw: line, kind: '未知', value: trimmed, delayMs: 0, valid: false }
  const k = match[1]
  const v = match[2].trim()
  if (k === '等待') {
    const ms = /^\+?[0-9]+$/.test(v) ? Number(v) : NaN
    const valid = Number.isInteger(ms) && ms >= 1 && ms <= 65535
    return { raw: line, kind: '等待', value: `${v} ms`, delayMs: valid ? ms : 0, valid }
  }
  if (k === '按键' || k === '按下' || k === '松开' || k === '点击' || k === '鼠标按下' || k === '鼠标松开' || k === '移动') {
    return { raw: line, kind: k, value: v, delayMs: 0, valid: true }
  }
  return { raw: line, kind: '未知', value: trimmed, delayMs: 0, valid: false }
}

export function summarizeMacro(lines: string[]): { count: number; totalDelayMs: number } {
  let totalDelayMs = 0
  let count = 0
  for (const line of lines) {
    if (!line.trim()) continue
    count++
    const parsed = parseStepDisplay(line)
    if (parsed.kind === '等待') totalDelayMs += parsed.delayMs
  }
  return { count, totalDelayMs }
}

export interface MacroTimelineItem {
  index: number
  elapsedMs: number
  waitMs: number | null
  lane: 'wait' | 'keyboard' | 'mouse' | 'unknown'
  label: string
}

export function projectMacroTimeline(lines: string[]): { items: MacroTimelineItem[]; explicitWaitMs: number } {
  let explicitWaitMs = 0
  const items: MacroTimelineItem[] = []
  lines.forEach((line, index) => {
    if (!line.trim()) return
    const step = parseStepDisplay(line)
    let lane: MacroTimelineItem['lane'] = 'unknown'
    let waitMs: number | null = null
    if (step.valid && step.kind === '等待') {
      lane = 'wait'
      waitMs = step.delayMs
    } else if (step.kind === '按键' || step.kind === '按下' || step.kind === '松开') {
      lane = 'keyboard'
    } else if (step.kind === '点击' || step.kind === '鼠标按下' || step.kind === '鼠标松开' || step.kind === '移动') {
      lane = 'mouse'
    }
    items.push({ index, elapsedMs: explicitWaitMs, waitMs, lane, label: line.trim() })
    explicitWaitMs += waitMs ?? 0
  })
  return { items, explicitWaitMs }
}
