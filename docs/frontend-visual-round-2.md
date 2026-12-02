# 前端视觉与交互升级 · 第二轮

这轮界面更新随 v1.1.0 发布。 [发行说明](release-v1.1.0.md)

## 首页

设备总览占据页面主要空间。连接状态、型号和固件靠近主图，当前 DPI、回报率和电量集中在底部读数区。右侧卡片显示生效方案、映射状态和三个按键的当前分配。下方保留宏工作台、按键绑定和配置方案三个入口，短窗口可以滚动。

主图入场时做一次约 4.7 秒的轻微上浮，悬停时略微放大。光晕、点阵和环线由 CSS 绘制。系统启用「减少动态效果」时，主图静止。

## 按键绑定和产品图

「棚拍」以正俯视图对齐坐标热区，可在图上或右侧列表选择中键与侧键。「产品图」以三分之四视角展示滚轮、侧键和机身，打开时显示全貌。用加减按钮或 Ctrl + 滚轮缩放，放大后拖动或按方向键查看各处细节，点「复位」回到 100%。滚轮单独使用时可继续滚动外层页面。

默认图使用实拍的橙色款。首页和按键页共用黑、白、橙配色，选择记在本机的 WebView 存储中。配色独立于纯黑、浅色与石墨绿主题，也独立于设备配置和宏方案。

六张图统一存放在 [`ui/public/products/x11pro`](../ui/public/products/x11pro/)。透明 WebP 每色含 480 × 880 俯视图和 1024 × 704 斜视图。以用户提供的橙款顶视、侧视、前视和后视照片为形状与材质参考。黑、白图共用同一视角和取景，白壳单独处理边缘和细缝。主题底板、轮廓阴影和按键标线共用颜色变量。 [产品图来源与权利说明](../licenses/product-images-NOTICE.txt)

## 托盘和组件统一

Windows 原生系统托盘沿用白底黑蛇标志和当前主题，可以打开控制台、切换映射状态或退出。设备读数刷新时，顶部导航保持原有位置。两页共用颜色切换组件和面板样式。切换器、输入框、弹窗与工作台沿用现有主题，按钮禁用时保持静态，选中态、焦点和提醒使用同套配色。按键页样式随页面加载，缩放组件在打开「产品图」时加载。按键分配、实体键识别、宏搜索及测试区继续使用现有桌面桥接。

## GitHub 调研与选型

| 项目或组件 | 许可 | 调研结论 |
| --- | --- | --- |
| PowerToys Settings | MIT | 参考 Windows 桌面工具的信息层级和密度，把当前状态、操作和可编辑内容放在各自的区域。 [Settings 源码](https://github.com/microsoft/PowerToys/tree/main/src/settings-ui) |
| Piper 和 VIA | GPL-2.0、GPL-3.0 | 参考 Piper 的鼠标配置分区及 VIA 的外设图与分配列表联动。实现使用本项目的设备图、热区和桥接。 [Piper](https://github.com/libratbag/piper) · [VIA](https://github.com/the-via/app) |
| Cockpit 和 PatternFly React | LGPL-2.1-or-later、MIT | Cockpit 的实际页面把系统状态、配置表单和操作分组。参考它的信息组织，使设备读数集中、方案可快速定位。 [Cockpit 页面](https://github.com/cockpit-project/cockpit/tree/main/pkg/systemd) · [PatternFly React](https://github.com/patternfly/patternfly-react) |
| shadcn/ui 和 shadcn-admin | MIT | 对照 Vite 项目如何用主题变量、Radix 控件和 TanStack 管理设置与列表。继续用本项目现有控件，统一焦点、选中、空状态和禁用样式。 [shadcn/ui](https://github.com/shadcn-ui/ui) · [shadcn-admin 依赖](https://github.com/satnaing/shadcn-admin/blob/main/package.json) |
| Radix Primitives、TanStack Virtual、Motion | MIT | 用 Radix 实现可通过键盘切换的配色组，复用现有弹窗和进度条。宏列表继续虚拟渲染，分段控件继续沿用 Motion 的过渡。 [Radix](https://github.com/radix-ui/primitives) · [TanStack Virtual](https://github.com/TanStack/virtual) · [Motion](https://github.com/motiondivision/motion) |
| react-zoom-pan-pinch 4.2.0 | MIT | 唯一新增的运行时依赖。在按键页内嵌查看器，复用它的缩放、平移边界、双击和键盘导航。锁定版本，随包附许可。 [4.2.0 版本记录](https://github.com/BetterTyped/react-zoom-pan-pinch/releases/tag/v4.2.0) · [本项目依赖许可](../licenses/npm-licenses.txt) |
| Yet Another React Lightbox | MIT | 评估了其相册式灯箱与缩放插件，作为独立图库交互参考。 [项目源码](https://github.com/igordanchenko/yet-another-react-lightbox) |

## 验证

- 前端 5 项测试通过，覆盖宏时间轴、配色取值和六张透明 WebP 资产。TypeScript、Vite 与 Windows 应用构建通过。
- 用 Chromium 渲染实际界面并注入演示数据。完成三种主题、两种视图、配色跨页与重载、鼠标和键盘查看控制、热区选择、识别事件、宏分配、快捷键弹窗、空列表、断线读数、减少动态效果，以及 1600 × 900、960 × 620 和 760 × 620 布局检查。采集期间未发现页面错误或资源加载失败。
- 在 Windows 隔离桌面上用 125% 缩放检查 WebView2 宿主。六页视口、主题切换、宏保存与绑定、配置往返、托盘恢复、草稿保留和异常后恢复均通过。2.4G 接收器读回 1100 DPI 和 1000 Hz，并检查了 DPI 和回报率设置的待应用状态。私有桌面未获得前台焦点，实体键和剪贴板粘贴留到日常桌面验收。

## 截图和宣传图

界面截图以演示设备和办公方案渲染，分辨率为 1920 × 1080。

| 场景 | 截图 |
| --- | --- |
| 首页 | [纯黑](../screenshots/ui-round-2/home-dark.png) · [浅色](../screenshots/ui-round-2/home-light.png) · [石墨绿](../screenshots/ui-round-2/home-graphite.png) |
| 按键绑定棚拍 | [纯黑](../screenshots/ui-round-2/bindings-dark.png) · [浅色](../screenshots/ui-round-2/bindings-light.png) · [石墨绿](../screenshots/ui-round-2/bindings-graphite.png) |
| 产品图查看 | [100% 完整视图](../screenshots/ui-round-2/product-fit.png) · [放大并平移](../screenshots/ui-round-2/product-detail.png) |
| 设备展示 | [黑、白、橙三色](../screenshots/ui-round-2/product-colors.png) · [主图上浮中段](../screenshots/ui-round-2/home-motion.png) |
| 宏与设置 | [宏工作台](../screenshots/ui-round-2/macro-studio.png) · [高级时间轴](../screenshots/ui-round-2/macro-timeline.png) · [性能设置](../screenshots/ui-round-2/performance.png) · [配置管理](../screenshots/ui-round-2/profiles.png) |
| Windows 托盘 | [原生托盘菜单](../screenshots/ui-round-2/tray-menu.png) |
| 宣传素材 | [发布横幅](../media/x11pro-console-round-2-banner.png) · [社交预览](../media/x11pro-console-round-2-social.png) |

## 后续

建议用黑、白实物确认外壳色差，再在日常窗口缩放比例下用三颗实体键核对热区位置。设备协议若能稳定报告可信的配色标识，可据此给首次启动提供推荐配色，保留用户已选的颜色。
