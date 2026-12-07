import overview from '../../../screenshots/v1.4.0/home-dark.png';
import light from '../../../screenshots/v1.4.0/home-light.png';
import graphite from '../../../screenshots/v1.4.0/home-graphite.png';
import performance from '../../../screenshots/v1.4.0/performance.png';
import bindings from '../../../screenshots/v1.4.0/bindings.png';
import macros from '../../../screenshots/v1.4.0/macro-studio.png';
import timeline from '../../../screenshots/v1.4.0/macro-timeline.png';
import profiles from '../../../screenshots/v1.4.0/profiles.png';
import diagnostics from '../../../screenshots/v1.4.0/diagnostics.png';
import tray from '../../../screenshots/ui-round-2/tray-menu.png';

export const features = [
  {
    id: 'overview', image: overview, guide: 'connection-battery',
    zh: { label: '设备总览', title: '一眼看清连接和电量', text: '在设备总览查看实际连接、最近一次电量、当前 DPI 档位、回报率与生效方案。失去读数时，界面会注明电量是上次成功读取的数值。', alt: '设备总览显示橙色鼠标、2.4G 连接、电量、DPI 与回报率' },
    en: { label: 'Overview', title: 'See your connection and battery at a glance', text: 'The overview shows the connection, last battery reading, current DPI stage, polling rate, and active profile. If the new battery reading fails, the Console labels the last known value.', alt: 'Overview with the orange mouse, receiver connection, battery, DPI, and polling rate' }
  },
  {
    id: 'performance', image: performance, guide: 'dpi-polling',
    zh: { label: 'DPI 与性能', title: '调好 DPI 与回报率，再从设备读回', text: '编辑 DPI 档位和回报率后，应用到已验证的接收器，再刷新确认生效值。用前台采样图查看 Windows 实际收到的鼠标报告，排查设置值与实测值的差异。', alt: '性能设置分开显示已读回参数、待应用值与 Windows 回报率测量' },
    en: { label: 'DPI & performance', title: 'Set DPI and polling rate, then read them back', text: 'Edit DPI stages and polling rate, apply them on a verified receiver, and refresh to confirm. The foreground sampler shows the reports Windows actually receives.', alt: 'Performance panel with device readback, pending changes, and host polling measurement' }
  },
  {
    id: 'bindings', image: bindings, guide: 'buttons-macros',
    zh: { label: '按键绑定', title: '把常用快捷键放到侧键', text: '用「识别实体键」找到对应位置，把鼠标侧键或中键设为复制、粘贴等桌面快捷键，也可以绑定自己保存的宏。在测试区先确认触发效果。', alt: '按键绑定页联动鼠标按键热区和绑定列表' },
    en: { label: 'Button mapping', title: 'Put everyday shortcuts on your mouse', text: 'Identify the physical button, then assign a keyboard shortcut such as Copy or Paste to a side button or the wheel click. You can also bind a saved macro and try it in the test area.', alt: 'Button mapping screen with highlighted mouse hotspots and assignment list' }
  },
  {
    id: 'macros', image: macros, guide: 'buttons-macros',
    zh: { label: '宏工作台', title: '录下一组动作，再按需要修改', text: '用通用宏记录键盘、鼠标动作和等待时间。可以在快速编辑中查找或修改步骤、试运行，再绑定按键。旧 DAT 文件支持预览后选中条目导入。', alt: '宏工作台展示操作列表、步骤查找和试运行区' },
    en: { label: 'Macro editor', title: 'Record a sequence and refine it', text: 'Capture ordinary keyboard and mouse actions with delays. Search, edit, and test the steps before assigning them to a button. Preview legacy DAT files and choose which entries to import.', alt: 'Macro editor with action list, step search, and test area' }
  },
  {
    id: 'timeline', image: timeline, guide: 'buttons-macros',
    zh: { label: '高级时间轴', title: '把动作和等待时间放到时间轴上', text: '需要仔细调整时，打开高级时间轴查看每一步的时序。在属性区修改动作与等待时间，先试跑，再把结果保存到宏库。', alt: '高级时间轴展示动作段、时间标尺和编辑属性' },
    en: { label: 'Timeline', title: 'Inspect the timing between actions', text: 'Open the advanced timeline to see when each action runs. Adjust actions and delays in the inspector, then test the sequence before saving it to your library.', alt: 'Advanced macro timeline with action segments, time ruler, and inspector' }
  },
  {
    id: 'profiles', image: profiles, guide: 'backup',
    zh: { label: '配置与备份', title: '给不同应用保存各自的方案', text: '为常用应用保留不同的本地方案。配置管理支持按应用查找，按前台应用切换方案，并导出包含宏库的 XML 备份。', alt: '配置管理页列出本地方案和 XML 迁移入口' },
    en: { label: 'Profiles', title: 'Keep a separate profile for each workflow', text: 'Save profiles locally, search by application, or associate a profile with the foreground app. Export your profiles and macro library as an XML backup.', alt: 'Profile manager showing local profiles and XML migration controls' }
  },
  {
    id: 'diagnostics', image: diagnostics, guide: 'connection-battery',
    zh: { label: '诊断', title: '遇到异常时，先看程序读到了什么', text: '在诊断页查看连接识别、设备读回、原始电量字段和本次运行事件。可以展开长消息，复制所需记录后再反馈。', alt: '运行诊断显示连接状态、设备读回和可展开的事件列表' },
    en: { label: 'Diagnostics', title: 'See what the app read when something goes wrong', text: 'Inspect connection detection, device readback, raw battery fields, and events from the current session. Expand long messages and copy the details you want to share.', alt: 'Diagnostics showing connection detection, readback, and expandable events' }
  }
];
export const themes = [
  { image: overview, zh: '曜石黑', en: 'Obsidian' },
  { image: light, zh: '白色', en: 'Light' },
  { image: graphite, zh: '石墨绿', en: 'Graphite' }
];
export const trayImage = tray;
