import * as Progress from '@radix-ui/react-progress'
import { ArrowRight, ArrowUpRight, Battery, FolderCog, Mouse, RefreshCw, Radio, Zap } from 'lucide-react'
import { Button } from '../components/ui/Controls'
import type { NavTab, SessionSnapshotDto } from '../types/driver'
import './home.css'

const slotNames = ['滚轮中键', '后退侧键', '前进侧键']

interface HomeProps {
  snapshot: SessionSnapshotDto
  onNavigate: (tab: NavTab, pointer: boolean) => void
  onOpenBinding: (slot: number, pointer: boolean) => void
  onRefresh: () => void
}

export function HomePage({ snapshot, onNavigate, onOpenBinding, onRefresh }: HomeProps) {
  const { device, engine, macros, profiles } = snapshot
  const profile = profiles.find(({ name }) => name === engine.activeProfileName)
  const dpi = device.connected ? device.dpis[device.activeStage] : undefined
  const battery = device.connected ? device.battery : null
  const mappings = profile ? slotNames.filter((_, index) => profile.bindings[index] || profile.shortcuts[index]).length : 0
  const mappingStatus = !engine.ready ? '未就绪' : engine.paused ? '映射已暂停' : '映射已启用'

  return (
    <section className="device-home" aria-label="设备主界面">
      <div className="home-inner">
        <div className="home-title">
          <div className="home-title-lockup">
            <span className="home-title-mark"><Mouse size={15} aria-hidden="true" /></span>
            <h1>设备总览</h1>
            <span className="home-title-sub font-mono-num">HARDWARE CONSOLE</span>
          </div>
          <Button type="button" size="xs" variant="default" onClick={onRefresh} disabled={device.busy}>
            <RefreshCw size={13} className={device.busy ? 'animate-spin' : undefined} />{device.busy ? '正在读取' : '刷新设备'}
          </Button>
        </div>

        <div className="home-grid">
          <section className="home-device obsidian-reticle-bg" aria-label="X11PRO 设备状态">
            <div className="home-device-copy">
              <div className="home-device-eyebrow font-mono-num">
                <span>X11PRO SERIES</span>
                {device.connected && device.firmware && <span className="home-fw-badge">FW {device.firmware}</span>}
              </div>
              <h2>X11PRO</h2>
              <div className="home-connection" data-connected={device.connected}>
                <Radio size={14} aria-hidden="true" /><span>{device.busy ? '正在读取设备' : device.statusText}</span>
              </div>
              <div className="home-metrics">
                <div><span>当前 DPI</span><strong className="font-mono-num">{dpi ?? '—'}</strong></div>
                <div><span>回报率</span><strong className="font-mono-num">{device.connected && device.hertz > 0 ? device.hertz : '—'}{device.connected && device.hertz > 0 && <small> Hz</small>}</strong></div>
              </div>
              {battery !== null && (
                <div className="home-battery">
                  <Battery size={15} aria-hidden="true" />
                  <Progress.Root value={battery} aria-label="设备电量" className="home-battery-track">
                    <Progress.Indicator className="home-battery-fill" style={{ width: `${battery}%` }} />
                  </Progress.Root>
                  <span className="font-mono-num">{battery}%</span>
                </div>
              )}
              <button type="button" className="home-text-button" onClick={(event) => onNavigate('performance', event.detail > 0)}>
                性能设置 <ArrowUpRight size={13} />
              </button>
            </div>
            <div className="home-device-figure">
              <img src="/x11-real.png" alt="X11PRO 鼠标俯视图" width={297} height={525} draggable={false} />
            </div>
          </section>

          <section className="home-profile" aria-label="当前生效方案">
            <div className="home-profile-heading">
              <span>当前方案</span>
              <button type="button" className="home-text-button" onClick={(event) => onNavigate('profiles', event.detail > 0)}>
                配置管理 <ArrowUpRight size={13} />
              </button>
            </div>
            <h2 title={engine.activeProfileName}>{engine.activeProfileName || '未激活'}</h2>
            <div className="home-map-state" data-paused={engine.paused || !engine.ready}>
              <i className="state-led" data-state={!engine.ready ? 'danger' : engine.paused ? 'warn' : 'ok'} />
              {mappingStatus}
            </div>
            <div className="home-bindings">
              {slotNames.map((label, index) => {
                const assignment = profile?.shortcuts[index] || profile?.bindings[index] || '原功能'
                return <button type="button" key={label} onClick={(event) => onOpenBinding(index, event.detail > 0)}>
                  <span>{label}</span><strong title={assignment}>{assignment}</strong><ArrowRight size={13} aria-hidden="true" />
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
