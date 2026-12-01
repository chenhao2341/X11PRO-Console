import { useState } from 'react'
import { Camera, Eye, Lock } from 'lucide-react'
import type { ProfileDto } from '../types/driver'
import { SegmentedControl } from './ui/SegmentedControl'

const DEVICE_VIEWS = [
  { value: 'studio', label: '棚拍', icon: Eye },
  { value: 'photo', label: '产品图', icon: Camera },
] as const

type Callout = {
  slot: number
  side: 'left' | 'right'
  top: number
  points: readonly [readonly [number, number], readonly [number, number], readonly [number, number]]
  title: string
  fixed?: string
}

// Coordinates match the 720 × 560 crop frozen with the studio asset.
// The drawing is a guide. The host's capture event supplies the actual slot.
const callouts: Callout[] = [
  { slot: -1, side: 'left', top: 28.6, points: [[152, 160], [216, 160], [302, 174]], title: '左键', fixed: '系统直通' },
  { slot: 2, side: 'left', top: 41.2, points: [[152, 231], [214, 231], [256, 230]], title: '前进侧键' },
  { slot: 1, side: 'left', top: 52.8, points: [[152, 296], [214, 296], [258, 276]], title: '后退侧键' },
  { slot: 0, side: 'right', top: 27, points: [[568, 151], [452, 151], [360, 157]], title: '滚轮中键' },
  { slot: -2, side: 'right', top: 39.2, points: [[568, 220], [478, 220], [418, 174]], title: '右键', fixed: '系统直通' },
  { slot: -3, side: 'right', top: 50.8, points: [[568, 284], [460, 284], [360, 247]], title: 'DPI 键', fixed: '板载档位' },
]

function assignment(profile: ProfileDto | undefined, slot: number) {
  const shortcut = profile?.shortcuts[slot]
  return shortcut || profile?.bindings[slot] || '原功能'
}

export function X11ProMouseVisual({
  selectedSlot,
  onSelectSlot,
  profile,
  activeStage = -1,
  connected = false,
  capturing = false,
  interactive = true,
}: {
  selectedSlot: number
  onSelectSlot: (slot: number) => void
  profile?: ProfileDto
  activeStage?: number
  connected?: boolean
  capturing?: boolean
  interactive?: boolean
}) {
  const [view, setView] = useState<'studio' | 'photo'>('studio')
  const slotLabel = (callout: Callout) => <><strong>{callout.title}</strong>
    <span title={callout.fixed || assignment(profile, callout.slot)}>{callout.fixed || assignment(profile, callout.slot)}</span></>

  return <figure className="hardware-stage" aria-label="X11PRO 棚拍及按键热区">
    <div className="hardware-heading">
      <div><h2>设备视图</h2><p>{capturing ? '等待按下中键或侧键…' : '选择热区或从右侧列表配置按键'}</p></div>
      <SegmentedControl label="鼠标图片视角" value={view} options={DEVICE_VIEWS} onValueChange={setView} />
    </div>
    <div className="hardware-picture-space">
      {view === 'studio'
        ? <div className="hardware-studio-art">
            <div className="hardware-studio-product">
              <img src="/x11pro-studio-dark.jpg" alt="X11PRO 鼠标棚拍顶视图" draggable={false} onError={() => setView('photo')} />
            </div>
            <svg viewBox="0 0 720 560" className="hardware-callout-lines" aria-hidden="true">
              {callouts.map(({ slot, points, fixed }) => {
                const target = points[2]
                return <g key={slot} data-selected={slot === selectedSlot} data-protected={!!fixed}>
                  <polyline points={points.map((point) => point.join(',')).join(' ')} fill="none" />
                  <circle cx={target[0]} cy={target[1]} r={fixed ? 3.5 : 5} />
                </g>
              })}
            </svg>
            {callouts.map((callout) => {
              const [x, y] = callout.points[2]
              const active = selectedSlot === callout.slot
              const className = 'hardware-label hardware-label-' + callout.side
              const style = { top: callout.top + '%' }
              if (callout.fixed) return <div key={callout.slot} className={className} style={style} data-protected="true">{slotLabel(callout)}</div>
              return <div key={callout.slot}>
                <button type="button" className={className} style={style} aria-pressed={active}
                  disabled={!interactive} onClick={() => onSelectSlot(callout.slot)}>{slotLabel(callout)}</button>
                <button type="button" className="hardware-pin" aria-label={'热区 ' + callout.title}
                  tabIndex={-1} aria-pressed={active} disabled={!interactive} onClick={() => onSelectSlot(callout.slot)}
                  style={{ left: x / 720 * 100 + '%', top: y / 560 * 100 + '%' }} />
              </div>
            })}
          </div>
        : <img className="hardware-source-photo" src="/x11-real.png" alt="X11PRO 产品原图" draggable={false} />}
    </div>
    <figcaption className="hardware-footnote">
      <span><Lock size={13} />主键和 DPI 由系统与固件管理</span>
      <span>{connected && activeStage >= 0 ? '当前 DPI 档位 ' + (activeStage + 1) + ' · ' : ''}侧键位置待实物核对</span>
    </figcaption>
  </figure>
}
