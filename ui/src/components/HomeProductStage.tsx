import { lazy, Suspense, useEffect, useLayoutEffect, useRef, useState, type PointerEvent } from 'react'
import { useSpring, useTransform } from 'motion/react'
import * as m from 'motion/react-m'
import { Expand } from 'lucide-react'
import { productImage, productImageAlt, type ProductColor, type ProductView } from '../lib/productImages'
import { useInterfaceMotion } from '../lib/interfaceMotion'
import { Button, ModalDialog } from './ui/Controls'
import { ProductViewControl } from './ProductViewControl'

const ProductImageViewer = lazy(() => import('./ProductImageViewer'))
const spring = { stiffness: 180, damping: 24, mass: .78 }

export function HomeProductStage({ color }: { color: ProductColor }) {
  const [view, setView] = useState<ProductView>('angle')
  const [inspecting, setInspecting] = useState(false)
  const [frame, setFrame] = useState({ color, view })
  const [outgoing, setOutgoing] = useState<typeof frame | null>(null)
  const expand = useRef<HTMLButtonElement>(null)
  const motionEnabled = useInterfaceMotion() && !inspecting
  const tiltX = useSpring(0, spring)
  const tiltY = useSpring(0, spring)
  const lightX = useTransform(tiltY, [-6, 6], [-31, 31])
  const lightY = useTransform(tiltX, [-4.5, 4.5], [20, -20])
  const shadowX = useTransform(tiltY, [-6, 6], [8, -8])
  const shadowY = useTransform(tiltX, [-4.5, 4.5], [-5, 5])

  useLayoutEffect(() => {
    if (!motionEnabled) {
      tiltX.jump(0)
      tiltY.jump(0)
    }
    return () => { tiltX.jump(0); tiltY.jump(0) }
  }, [motionEnabled, tiltX, tiltY])

  useEffect(() => {
    if (frame.color === color && frame.view === view) return
    let current = true
    const next = new Image()
    next.src = productImage(color, view)
    void next.decode().then(() => {
      if (current) {
        setOutgoing(motionEnabled ? frame : null)
        setFrame({ color, view })
      }
    }).catch(() => {})
    return () => { current = false }
  }, [color, view, frame, motionEnabled])

  useEffect(() => {
    if (!outgoing) return
    const timer = window.setTimeout(() => setOutgoing(null), 220)
    return () => window.clearTimeout(timer)
  }, [outgoing])

  function followPointer(event: PointerEvent<HTMLDivElement>) {
    if (!motionEnabled || event.pointerType !== 'mouse') return
    const bounds = event.currentTarget.getBoundingClientRect()
    if (!bounds.width || !bounds.height) return
    tiltX.set((.5 - (event.clientY - bounds.top) / bounds.height) * 9)
    tiltY.set(((event.clientX - bounds.left) / bounds.width - .5) * 12)
  }

  function resetTilt() {
    tiltX.set(0)
    tiltY.set(0)
  }

  const src = productImage(frame.color, frame.view)
  const portrait = frame.view === 'top'
  const showCrossfade = motionEnabled && outgoing !== null

  return <div className="home-product-preview">
    <div className="home-device-figure" data-motion={motionEnabled} data-product-view={frame.view}
      onPointerMove={followPointer} onPointerLeave={resetTilt} onPointerCancel={resetTilt}>
      <m.div className="home-stage-light" aria-hidden="true" style={{ x: lightX, y: lightY }} />
      <div className="home-stage-rings" aria-hidden="true" />
      <m.div className="home-stage-shadow" aria-hidden="true" style={{ x: shadowX, y: shadowY }} />
      <m.img key={src} className="home-stage-image" src={src} alt={productImageAlt(frame.color, frame.view)}
        data-crossfade={showCrossfade} data-view={frame.view} width={portrait ? 480 : 1024} height={portrait ? 880 : 704}
        draggable={false} style={{ rotateX: tiltX, rotateY: tiltY }} />
      {showCrossfade && <img key={'outgoing-' + productImage(outgoing.color, outgoing.view)} className="home-stage-outgoing"
        src={productImage(outgoing.color, outgoing.view)} data-view={outgoing.view} alt="" draggable={false} aria-hidden="true" />}
    </div>
    <div className="home-stage-controls">
      <ProductViewControl view={view} onChange={setView} />
      <Button ref={expand} type="button" variant="ghost" size="xs" aria-label="查看实物细节" onClick={() => setInspecting(true)}>
        <Expand size={14} aria-hidden="true" />查看细节
      </Button>
    </div>
    <ModalDialog open={inspecting} onOpenChange={setInspecting} title="X11PRO 实物细节"
      description="切换拍摄角度，放大检查滚轮、侧键与外壳。"
      onCloseAutoFocus={(event) => { event.preventDefault(); expand.current?.focus() }}
      maxWidthClass="max-w-3xl" panelClass="product-inspection-dialog">
      <Suspense fallback={<p className="workbench-empty" role="status">正在打开实物图…</p>}>
        <ProductImageViewer color={color} initialView={view} />
      </Suspense>
    </ModalDialog>
  </div>
}
