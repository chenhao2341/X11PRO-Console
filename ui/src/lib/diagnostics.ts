import type { DiagnosticLogDto } from '../types/driver'

const categories: Record<string, string> = {
  settings: '配置', engine: '输入引擎', hook: '鼠标钩子', raw: '原始输入', hotkey: '快捷键',
  pause: '安全暂停', hid: 'HID 读取', bluetooth: '蓝牙读取', battery: '电量', device: '设备参数', recovery: '硬件恢复',
  onboard: '板载检测', motion: '移动采样', system: '提示音', power: '系统电源', tray: '托盘',
  exit: '退出', webview: 'WebView2', screenshot: '截屏', macro: '宏', profile: '方案',
  backup: '配置备份', binding: '绑定', record: '录制',
}

export const diagnosticLevel = { info: '信息', warn: '警告', error: '错误' } as const

export function diagnosticCategory(category: string): string {
  return categories[category] ?? category
}

export function filterDiagnosticLogs(logs: DiagnosticLogDto[], level: string, query: string): DiagnosticLogDto[] {
  const keyword = query.trim().toLowerCase()
  return logs
    .filter((log) => (level === 'all' || log.level === level) &&
      (!keyword || `${log.category} ${diagnosticCategory(log.category)} ${log.message} ${log.time} ${log.timestamp}`.toLowerCase().includes(keyword)))
    .sort((first, second) => second.id - first.id)
}

export function formatUptime(seconds: number): string {
  const day = Math.floor(seconds / 86400)
  const hour = Math.floor((seconds % 86400) / 3600)
  const minute = Math.floor((seconds % 3600) / 60)
  if (day > 0) return `${day} 天 ${hour} 小时 ${minute} 分`
  if (hour > 0) return `${hour} 小时 ${minute} 分 ${seconds % 60} 秒`
  if (minute > 0) return `${minute} 分 ${seconds % 60} 秒`
  return `${seconds} 秒`
}
