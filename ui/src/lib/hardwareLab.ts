import type { DeviceProbeDto, MouseConnection } from '../types/driver'

export const labModes = { rate: '回报率与间隔', stroke: '位移与 CPI', health: '按键与滚轮' } as const
export type LabMode = keyof typeof labModes
export interface LabPoint { x: number; y: number; ms: number }
export interface LabRate {
  activeMs: number; hz: number | null; meanMs: number | null; medianMs: number | null
  p95Ms: number | null; p99Ms: number | null; maxMs: number | null; variationPercent: number | null
  intervals: number; intervalBins: number[]; trendWindowMs: number; trendHz: number[]
}
export interface LabStroke {
  axis: 'X' | 'Y'; distanceMm: number; x: number; y: number; cpi: number | null; differencePercent: number | null
  largestStep: number; largestStepAtMs: number; unusualStepThreshold: number | null; unusualSteps: number; trace: LabPoint[]
}
export interface LabHealth {
  buttons: { name: string; down: boolean | null; presses: number; releases: number; clicks: number; shortRepeats: number; mismatches: number; combined: number; lastIntervalMs: number | null }[]
  up: number; down: number; reversals: number; rapidReversals: number; upDelta: number; downDelta: number
  lastWheelIntervalMs: number | null; recent: { label: string; ms: number; intervalMs: number | null }[]; eventCount: number
}
export interface LabReport {
  id: string; version: string; startedAt: string; connection: MouseConnection; deviceSession: string;
  firmware: string | null; mode: LabMode; method: string; limitations: string; configuredHz: number | null
  configuredDpi: number | null; packets: number; movingReports: number; durationMs: number; packetLimit: boolean
  rate: LabRate | null; stroke: LabStroke | null; health: LabHealth | null; lastProbe: DeviceProbeDto | null
}

export function strokeGroup(current: LabReport, reports: LabReport[]) {
  const stroke = current.stroke
  if (!stroke || !current.deviceSession || current.configuredDpi == null) return []
  return reports.filter(item => item.deviceSession === current.deviceSession && item.connection === current.connection &&
    item.configuredDpi === current.configuredDpi && item.stroke?.axis === stroke.axis &&
    item.stroke.distanceMm === stroke.distanceMm && item.stroke.cpi != null)
}

export function rateComparison(current: LabReport, reports: LabReport[]) {
  if (!current.rate || !current.deviceSession) return []
  return reports.filter(item => item.deviceSession === current.deviceSession && item.connection === current.connection &&
    item.rate?.hz != null && item.configuredHz != null)
}
