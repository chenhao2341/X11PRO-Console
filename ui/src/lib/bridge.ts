type RpcResponse = {
  id: string
  ok: boolean
  error?: string
  data?: unknown
}

export type HostPushMessage = {
  type: string
  payload: unknown
}

type WebViewHost = {
  postMessage: (msg: string) => void
  addEventListener: (type: 'message', listener: (ev: { data: unknown }) => void) => void
  removeEventListener: (type: 'message', listener: (ev: { data: unknown }) => void) => void
}

declare global {
  interface Window {
    chrome?: {
      webview?: WebViewHost
    }
  }
}

const pending = new Map<string, { resolve: (val: unknown) => void; reject: (err: Error) => void; timer: number }>()
const listeners = new Set<(msg: HostPushMessage) => void>()
let seq = 0
let initialized = false

export function isWebViewHosted(): boolean {
  return Boolean(window.chrome && window.chrome.webview)
}

function ensureListener() {
  if (initialized || !isWebViewHosted()) return
  initialized = true
  window.chrome!.webview!.addEventListener('message', (event) => {
    let parsed: Record<string, unknown>
    try {
      parsed = typeof event.data === 'string' ? JSON.parse(event.data) : (event.data as Record<string, unknown>)
    } catch {
      return
    }
    if (!parsed) return

    if (typeof parsed.id === 'string' && pending.has(parsed.id)) {
      const entry = pending.get(parsed.id)!
      pending.delete(parsed.id)
      window.clearTimeout(entry.timer)
      const res = parsed as unknown as RpcResponse
      if (res.ok) entry.resolve(res.data)
      else entry.reject(new Error(res.error || '操作失败'))
      return
    }

    if (typeof parsed.type === 'string') {
      const msg: HostPushMessage = { type: parsed.type, payload: parsed.payload }
      listeners.forEach((fn) => fn(msg))
    }
  })
}

export function subscribeHostEvents(cb: (msg: HostPushMessage) => void): () => void {
  ensureListener()
  listeners.add(cb)
  return () => listeners.delete(cb)
}

const LONG_DIALOG_ACTIONS = new Set([
  'profile/pickAppExe',
  'config/exportXml',
  'config/importXml',
  'legacy/pickAndParseG502',
  'packs/export',
  'diagnostics/exportReport',
  'diagnostics/exportIncident',
])

export function callBackend<T = unknown>(action: string, payload?: Record<string, unknown>, timeoutMs?: number): Promise<T> {
  ensureListener()
  if (!isWebViewHosted()) {
    return Promise.reject(new Error('当前未运行在 X11PRO 桌面宿主窗口中（实时硬件通信与系统引擎未接入浏览器调试页）。'))
  }
  const effectiveTimeoutMs = timeoutMs ?? (LONG_DIALOG_ACTIONS.has(action) ? 300000 : 20000)
  const id = `rpc_${++seq}_${Date.now()}`
  return new Promise<T>((resolve, reject) => {
    const timer = window.setTimeout(() => {
      pending.delete(id)
      reject(new Error(`操作超时：${action}`))
    }, effectiveTimeoutMs)

    pending.set(id, {
      resolve: (val) => resolve(val as T),
      reject,
      timer,
    })

    window.chrome!.webview!.postMessage(
      JSON.stringify({
        id,
        action,
        payload: payload ?? {},
      }),
    )
  })
}
