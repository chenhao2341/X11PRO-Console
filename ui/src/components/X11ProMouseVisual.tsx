import { lazy, Suspense, useEffect, useState } from 'react'
import { Camera, Eye, Lock } from 'lucide-react'
import { productImage, productImageAlt, type ProductColor } from '../lib/productImages'
import type { ProfileDto } from '../types/driver'
import { ProductColorPicker } from './ProductColorPicker'
import { SegmentedControl } from './ui/SegmentedControl'

const ProductImageViewer = lazy(() => import('./ProductImageViewer'))

const DEVICE_VIEWS = [
  { value: 'studio', label: '按键图', icon: Eye },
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

// Leader lines and product share the same 720 × 560 stage. The physical
// capture event remains the source of truth for which slot was pressed.
const callouts: Callout[] = [
  { slot: -1, side: 'left', top: 23.3, points: [[153, 130], [214, 130], [294, 140]], title: '左键', fixed: '系统直通' },
  { slot: 2, side: 'left', top: 37, points: [[153, 207], [216, 207], [240, 199]], title: '前进侧键' },
  { slot: 1, side: 'left', top: 52, points: [[153, 291], [207, 291], [240, 267]], title: '后退侧键' },
  { slot: 0, side: 'right', top: 20, points: [[567, 112], [482, 112], [364, 117]], title: '滚轮中键' },
  { slot: -2, side: 'right', top: 32.5, points: [[567, 182], [493, 182], [429, 140]], title: '右键', fixed: '系统直通' },
  { slot: -3, side: 'right', top: 46.5, points: [[567, 260], [487, 260], [364, 199]], title: 'DPI 键', fixed: '板载档位' },
]

function assignment(profile: ProfileDto | undefined, slot: number) {
  const shortcut = profile?.shortcuts[slot]
  return shortcut || profile?.bindings[slot] || '原功能'
}

export function X11ProMouseVisual({
  selectedSlot,
  onSelectSlot,
  profile,
  productColor,
  onProductColorChange,
  activeStage = -1,
  connected = false,
  capturing = false,
  physicalSlot,
  highlightedSlot,
  onHighlightSlot,
}: {
  selectedSlot: number
  onSelectSlot: (slot: number) => void
  profile?: ProfileDto
  productColor: ProductColor
  onProductColorChange: (color: ProductColor) => void
  activeStage?: number
  connected?: boolean
  capturing?: boolean
  physicalSlot: { slot: number } | null
  highlightedSlot: number | null
  onHighlightSlot: (slot: number | null) => void
}) {
  const [view, setView] = useState<'studio' | 'photo'>('studio')
  useEffect(() => {
    if (physicalSlot) setView('studio')
  }, [physicalSlot])
  const physicalTitle = callouts.find(({ slot }) => slot === physicalSlot?.slot)?.title
  const slotLabel = (callout: Callout) => <><strong>{callout.title}</strong>
    <span title={callout.fixed || assignment(profile, callout.slot)}>{callout.fixed || assignment(profile, callout.slot)}</span></>

  return <figure className="hardware-stage" aria-label="X11PRO 设备视图">
    <div className="hardware-heading">
      <div><h2>设备视图</h2><p aria-live="polite" data-captured={Boolean(physicalTitle)}>{capturing ? '等待按下中键或侧键…' :
        physicalTitle ? '已识别 · ' + physicalTitle :
          view === 'studio' ? '选择热区以配置按键' : '放大查看侧键与机身细节'}</p></div>
      <SegmentedControl label="设备视图模式" value={view} options={DEVICE_VIEWS} onValueChange={setView} />
    </div>
    <div className="hardware-picture-space">
      {view === 'studio'
        ? <div className="hardware-studio-art">
            <div className="hardware-studio-product">
              <img src={productImage(productColor, 'top')} alt={productImageAlt(productColor, 'top')}
                width={480} height={880} draggable={false} />
            </div>
            <svg viewBox="0 0 720 560" className="hardware-callout-lines" aria-hidden="true">
              {callouts.map(({ slot, points, fixed }) => {
                const target = points[2]
                return <g key={slot} data-selected={slot === selectedSlot} data-protected={!!fixed}
                  data-highlighted={highlightedSlot === slot} data-physical={physicalSlot?.slot === slot}>
                  <polyline points={points.map((point) => point.join(',')).join(' ')} fill="none" pathLength="1" />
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
              return <div key={callout.slot} data-highlighted={highlightedSlot === callout.slot}
                onPointerEnter={() => onHighlightSlot(callout.slot)} onPointerLeave={() => onHighlightSlot(null)}>
                <button type="button" className={className} style={style} aria-pressed={active}
                  aria-controls="binding-selected" onFocus={() => onHighlightSlot(callout.slot)} onBlur={() => onHighlightSlot(null)}
                  onClick={() => onSelectSlot(callout.slot)}>{slotLabel(callout)}</button>
                <button type="button" className="hardware-pin" aria-label={'热区 ' + callout.title}
                  tabIndex={-1} aria-pressed={active} data-physical={physicalSlot?.slot === callout.slot} onClick={() => onSelectSlot(callout.slot)}
                  style={{ left: x / 720 * 100 + '%', top: y / 560 * 100 + '%' }} />
              </div>
            })}
          </div>
        : <Suspense fallback={<span className="hardware-loading" role="status">正在加载产品图…</span>}>
            <ProductImageViewer color={productColor} />
          </Suspense>}
    </div>
    <figcaption className="hardware-footnote">
      <ProductColorPicker value={productColor} onChange={onProductColorChange} />
      <div className="hardware-footnote-notes">
        <span><Lock size={13} aria-hidden="true" />主键和 DPI 由系统与固件管理</span>
        {connected && activeStage >= 0 && <span>当前 DPI 档位 {activeStage + 1}</span>}
      </div>
    </figcaption>
  </figure>
}
