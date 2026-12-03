import { createContext, useContext, useEffect, useState, type ReactNode } from 'react'

export type MotionPreference = 'system' | 'reduce'
const motionKey = 'x11pro.motion'

export function readMotionPreference(): MotionPreference {
  try { return localStorage.getItem(motionKey) === 'reduce' ? 'reduce' : 'system' }
  catch { return 'system' }
}

export function saveMotionPreference(preference: MotionPreference) {
  try { localStorage.setItem(motionKey, preference) }
  catch { /* The preference still applies to this window. */ }
}

const MotionContext = createContext(false)

export function InterfaceMotion({ preference, children }: {
  preference: MotionPreference
  children: ReactNode
}) {
  const [available, setAvailable] = useState(false)

  useEffect(() => {
    const system = window.matchMedia('(prefers-reduced-motion: reduce)')
    function sync() {
      const enabled = !system.matches && !document.hidden && document.hasFocus()
      document.documentElement.dataset.uiMotion = enabled && preference === 'system' ? 'on' : 'off'
      setAvailable(enabled)
    }
    sync()
    system.addEventListener('change', sync)
    window.addEventListener('focus', sync)
    window.addEventListener('blur', sync)
    document.addEventListener('visibilitychange', sync)
    return () => {
      system.removeEventListener('change', sync)
      window.removeEventListener('focus', sync)
      window.removeEventListener('blur', sync)
      document.removeEventListener('visibilitychange', sync)
    }
  }, [preference])

  return <MotionContext.Provider value={available && preference === 'system'}>{children}</MotionContext.Provider>
}

export function useInterfaceMotion() {
  return useContext(MotionContext)
}
