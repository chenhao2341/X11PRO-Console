import { useId, useState } from 'react'
import { Minus, Plus, RotateCcw } from 'lucide-react'
import { TransformComponent, TransformWrapper } from 'react-zoom-pan-pinch'
import { productImage, productImageAlt, type ProductColor, type ProductView } from '../lib/productImages'
import { useInterfaceMotion } from '../lib/interfaceMotion'
import { Button } from './ui/Controls'
import { ProductViewControl } from './ProductViewControl'
import './product-viewer.css'

const maxScale = 3
const zoomStep = 0.36
const fitStyle = { width: '100%', height: '100%' }

export default function ProductImageViewer({ color, initialView = 'angle' }: { color: ProductColor; initialView?: ProductView }) {
  const [percentage, setPercentage] = useState(100)
  const [view, setView] = useState(initialView)
  const motionEnabled = useInterfaceMotion()
  const helpId = useId()
  const duration = motionEnabled ? 140 : 0
  const portrait = view === 'top'

  return <div className="product-viewer" data-zoomed={percentage > 100}>
    <TransformWrapper minScale={1} maxScale={maxScale} disablePadding
      wheel={{ activationKeys: ['Control'], step: .13 }}
      panning={{ velocityDisabled: true, allowMiddleClickPan: false, allowRightClickPan: false }}
      trackPadPanning={{ disabled: true }}
      keyboard={{ disabled: false, panStep: 35, zoomStep: zoomStep, animationTime: duration }}
      doubleClick={{ mode: 'toggle', step: 0.7, animationTime: duration }}
      zoomAnimation={{ disabled: true }}
      onTransform={(_, { scale }) => setPercentage(Math.round(scale * 100))}>
      {({ zoomIn, zoomOut, resetTransform }) => <>
        <div className="product-viewer-surface">
          <TransformComponent wrapperClass="product-viewport" wrapperStyle={fitStyle} contentStyle={fitStyle}
            wrapperProps={{ tabIndex: 0, role: 'region', 'aria-label': '产品图画布', 'aria-describedby': helpId }}>
            <div className="product-detail-image" data-view={view}>
              <img src={productImage(color, view)} alt={productImageAlt(color, view)} draggable={false}
                width={portrait ? 480 : 1024} height={portrait ? 880 : 704} />
            </div>
          </TransformComponent>
        </div>
        <div className="product-viewer-bar">
          <ProductViewControl view={view} onChange={(next) => {
            void resetTransform(0)
            setView(next)
          }} />
          <div className="product-viewer-tools" role="group" aria-label="产品图查看控制">
            <Button type="button" variant="ghost" size="sm" aria-label="缩小产品图" title="缩小"
              disabled={percentage <= 100} onClick={() => void zoomOut(zoomStep, duration)}><Minus size={16} /></Button>
            <output className="font-mono-num" aria-label="缩放比例" aria-live="off">{percentage}%</output>
            <Button type="button" variant="ghost" size="sm" aria-label="放大产品图" title="放大"
              disabled={percentage >= maxScale * 100} onClick={() => void zoomIn(zoomStep, duration)}><Plus size={16} /></Button>
            <Button type="button" variant="ghost" size="sm" className="product-reset" aria-label="重置产品图" title="回到完整视图"
              disabled={percentage === 100} onClick={() => void resetTransform(duration)}><RotateCcw size={14} />复位</Button>
          </div>
        </div>
        <p className="product-viewer-help" id={helpId}>Ctrl + 滚轮缩放 · 放大后拖动或用方向键查看</p>
      </>}
    </TransformWrapper>
  </div>
}
