import { useState } from 'react'
import * as Progress from '@radix-ui/react-progress'
import { ArrowRight, ArrowUpRight, Battery, FolderCog, Gauge, Mouse, Radio, RefreshCw, Waves, Zap } from 'lucide-react'
import { ProductColorPicker } from '../components/ProductColorPicker'
import { Button } from '../components/ui/Controls'
import { productImage, productImageAlt, type ProductColor } from '../lib/productImages'
import type { NavTab, SessionSnapshotDto } from '../types/driver'
import './home.css'

const slotNames = ['滚轮中键', '后退侧键', '前进侧键']

interface HomeProps {
  snapshot: SessionSnapshotDto
  productColor: ProductColor
  onProductColorChange: (value: ProductColor) => void
  onNavigate: (tab: NavTab, pointer: boolean) => void
  onOpenBinding: (slot: number, pointer: boolean) => void
  onRefresh: () => Promise<void>
}

export function HomePage({ snapshot, productColor, onProductColorChange, onNavigate, onOpenBinding, onRefresh }: HomeProps) {
  const [refreshing, setRefreshing] = useState(false)
  const { device, engine, macros, profiles } = snapshot
  const profile = profiles.find(({ name }) => name === engine.activeProfileName)
  const dpi = device.connected ? device.dpis[device.activeStage] : undefined
  const hertz = device.connected && device.hertz > 0 ? device.hertz : null
  const battery = device.connected ? device.battery : null
  const mappings = profile ? slotNames.filter((_, index) => profile.bindings[index] || profile.shortcuts[index]).length : 0
  const mappingStatus = !engine.ready ? '未就绪' : engine.paused ? '映射已暂停' : '映射已启用'

  async function refresh() {
    setRefreshing(true)
    try {
      await onRefresh()
    } finally {
      setRefreshing(false)
    }
  }

  return (
    <section className="device-home" aria-label="设备主界面">
      <div className="home-inner">
        <div className="home-title">
          <h1>设备总览</h1>
          <Button type="button" size="sm" onClick={() => void refresh()} disabled={refreshing} aria-busy={refreshing}>
            <RefreshCw size={13} className={refreshing ? 'animate-spin' : undefined} />{refreshing ? '正在读取' : '刷新设备'}
          </Button>
        </div>

        <div className="home-grid">
          <section className="home-device" aria-label="X11PRO 设备状态" data-product-color={productColor}>
            <div className="home-device-hero">
              <div className="home-device-copy">
                <div className="home-connection" data-connected={device.connected} aria-live="polite">
                  <Radio size={15} aria-hidden="true" />{device.statusText}
                </div>
                <h2>X11PRO</h2>
                {device.connected && device.firmware && <span className="home-fw font-mono-num">FW {device.firmware}</span>}
                <div className="home-product-options">
                  <span>外壳配色</span>
                  <ProductColorPicker value={productColor} onChange={onProductColorChange} />
                </div>
              </div>
              <div className="home-device-figure">
                <div className="home-stage-rings" aria-hidden="true" />
                <img src={productImage(productColor, 'angle')} alt={productImageAlt(productColor, 'angle')}
                  width={1024} height={704} draggable={false} />
              </div>
            </div>
            <div className="home-telemetry">
              <dl className="home-metrics">
                <div>
                  <dt><Gauge size={15} aria-hidden="true" />当前 DPI</dt>
                  <dd className="font-mono-num">{dpi ?? '—'}</dd>
                </div>
                <div>
                  <dt><Waves size={15} aria-hidden="true" />回报率</dt>
                  <dd className="font-mono-num">{hertz ?? '—'}{hertz !== null && <small> Hz</small>}</dd>
                </div>
                <div>
                  <dt><Battery size={16} aria-hidden="true" />电量</dt>
                  <dd className="home-battery font-mono-num">
                    <span>{battery ?? '—'}{battery !== null && <small>%</small>}</span>
                    {battery !== null && <Progress.Root value={battery} aria-label="设备电量" className="home-battery-track">
                      <Progress.Indicator className="home-battery-fill" style={{ width: `${battery}%` }} />
                    </Progress.Root>}
                  </dd>
                </div>
              </dl>
              <Button type="button" variant="ghost" size="sm" className="home-performance"
                onClick={(event) => onNavigate('performance', event.detail > 0)}>
                性能设置 <ArrowUpRight size={14} aria-hidden="true" />
              </Button>
            </div>
          </section>

          <section className="home-profile" aria-label="当前生效方案">
            <header>
              <div className="home-profile-heading">
                <span>当前方案</span>
                <Button type="button" variant="ghost" size="xs" onClick={(event) => onNavigate('profiles', event.detail > 0)}>
                  配置管理 <ArrowUpRight size={13} aria-hidden="true" />
                </Button>
              </div>
              <h2 title={engine.activeProfileName}>{engine.activeProfileName || '未激活'}</h2>
              <div className="home-map-state" data-paused={engine.paused || !engine.ready}>
                <i className="state-led" data-state={!engine.ready ? 'danger' : engine.paused ? 'warn' : 'ok'} />
                {mappingStatus}
              </div>
            </header>
            <div className="home-bindings">
              {slotNames.map((label, index) => {
                const assignment = profile?.shortcuts[index] || profile?.bindings[index] || '原功能'
                return <button type="button" key={label} onClick={(event) => onOpenBinding(index, event.detail > 0)}>
                  <span>{label}</span><strong title={assignment}>{assignment}</strong><ArrowRight size={15} aria-hidden="true" />
                </button>
              })}
            </div>
          </section>
        </div>

        <div className="home-entries" aria-label="工作区入口">
          <button type="button" className="home-entry" onClick={(event) => onNavigate('macro', event.detail > 0)}>
            <span className="home-entry-icon"><Zap size={18} /></span>
            <span><strong>宏工作台</strong><small>{macros.length} 条宏</small></span><ArrowUpRight size={16} />
          </button>
          <button type="button" className="home-entry" onClick={(event) => onNavigate('buttons', event.detail > 0)}>
            <span className="home-entry-icon"><Mouse size={18} /></span>
            <span><strong>按键绑定</strong><small>已配置 {mappings} 个按键</small></span><ArrowUpRight size={16} />
          </button>
          <button type="button" className="home-entry" onClick={(event) => onNavigate('profiles', event.detail > 0)}>
            <span className="home-entry-icon"><FolderCog size={18} /></span>
            <span><strong>配置方案</strong><small>{profiles.length} 套方案</small></span><ArrowUpRight size={16} />
          </button>
        </div>
      </div>
    </section>
  )
}
