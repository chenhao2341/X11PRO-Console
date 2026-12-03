# X11PRO Console V1.4.0 前端调研与复用

GitHub Star 为 2026 年 12 月 3 日检索时的近似显示值。落地版本来自本工程锁文件，许可证随完整程序分发。GitHub 的发布记录和源码用于核对维护与实现细节。

## 落地组件

| 项目 | 本机版本与维护线索 | 许可 | 具体落地 |
| --- | --- | --- | --- |
| cmdk | 1.1.1，13.3k Stars，独立版本与主分支可查 | MIT | 阅读选中项与输入过滤，将命令面板改为按需加载，为设备、DPI、XML、日志和偏好添加搜索关键词。工作区与宏共用原来的键盘选择和焦点返回。 [仓库](https://github.com/dip/cmdk) · [发布](https://github.com/dip/cmdk/releases/tag/v1.1.1) · [实现](https://github.com/dip/cmdk/blob/main/cmdk/src/index.tsx) |
| Radix Primitives | Slider 1.6.1、Dialog 1.3.1、Toggle Group 1.2.1、Progress 1.2.1，19.8k Stars，分包持续维护 | MIT | 阅读 Slider 的方向键、Home/End 和步进逻辑。DPI 控件直接使用 200–12,000 的数值域和 100 DPI 步进。Dialog 和 Toggle Group 负责实物查看、软件偏好和拍摄角度，Progress 保留硬件电量语义。 [仓库](https://github.com/radix-ui/primitives) · [Slider 实现](https://github.com/radix-ui/primitives/blob/main/packages/react/slider/src/slider.tsx) · [发布](https://github.com/radix-ui/primitives/releases) |
| TanStack Virtual | 3.14.31，7.2k Stars，React 适配器持续更新 | MIT | 阅读虚拟窗口滚动和测量接口。在按键分配列表复用 `scrollToIndex` 定位已绑宏，宏库继续按可见范围渲染。 [仓库](https://github.com/TanStack/virtual) · [React 实现](https://github.com/TanStack/virtual/blob/main/packages/react-virtual/src/index.tsx) · [发布](https://github.com/TanStack/virtual/releases) |
| dnd-kit | core 6.3.1、sortable 10.0.0，17.9k Stars，维护线含新一代包与当前兼容包 | MIT | 阅读 `useSortable` 和键盘坐标策略，使用其拖动状态强化移动中的行。焦点在拖动把手时可用空格拾取和方向键重排，焦点在动作类型时可用方向键浏览。动作查找定位原行，动作序号、拖动顺序和时间轴光标使用同一索引。 [仓库](https://github.com/clauderic/dnd-kit) · [坐标策略](https://github.com/clauderic/dnd-kit/blob/master/packages/sortable/src/sensors/keyboard/sortableKeyboardCoordinates.ts) · [排序实现](https://github.com/clauderic/dnd-kit/blob/master/packages/sortable/src/hooks/useSortable.ts) |
| Motion | 14.14.0，约 36k Stars，GitHub 组织页显示 2026 年 11 月 30 日更新 | MIT | 复用弹簧值和直接渲染绑定，分别驱动实物照片倾斜、舞台光照和投影位移。窗口失焦、隐藏、预览对话框打开或减少动态效果时清除弹簧运动。 [仓库](https://github.com/motiondivision/motion) · [发布记录](https://github.com/motiondivision/motion/releases) · [弹簧实现](https://github.com/motiondivision/motion/blob/main/packages/framer-motion/src/value/use-spring.ts) |
| react-zoom-pan-pinch | 4.2.0，约 1.9k Stars，2026 年 9 月发布 | MIT | 读取变换容器的尺寸与事件绑定。把已有观察器抽成首页实物细节和绑定页共用的 100–300% 缩放、平移、方向键和复位；更换外壳保持缩放，切换视角复位。 [仓库](https://github.com/BetterTyped/react-zoom-pan-pinch) · [版本](https://github.com/BetterTyped/react-zoom-pan-pinch/releases/tag/v4.2.0) · [变换容器](https://github.com/BetterTyped/react-zoom-pan-pinch/blob/v4.2.0/src/components/transform-component/transform-component.tsx) |

## 对照方案

| 项目 | 维护与许可 | 阅读内容与取舍 |
| --- | --- | --- |
| Microsoft PowerToys | 0.102.3290.0，约 141.7k Stars，MIT | 查阅 Command Palette 模块和设置说明。把查找入口留在窗口顶层，命令按目的分类，激活由当前窗口接收。 [源码目录](https://github.com/microsoft/PowerToys/tree/main/src/modules/cmdpal) · [发布记录](https://github.com/microsoft/PowerToys/releases/tag/v0.102.3290) · [交互说明](https://learn.microsoft.com/en-us/windows/powertoys/command-palette/overview) |
| VS Code | 1.149.0，约 196k Stars，仓库 MIT | 对照 Settings Tree 的选择状态、配置来源与筛选树。工作台保留资料列表、编辑器、动作属性及独立搜索，配置页并列显示编辑对象与生效方案。 [设置树实现](https://github.com/microsoft/vscode/blob/main/src/vs/workbench/contrib/preferences/browser/settingsTree.ts) · [发布记录](https://github.com/microsoft/vscode/releases/tag/1.149.0) |
| OpenPointer | 0.9.1，12 Stars，MIT | Windows 同类产品示例。对照设备、按键和应用方案的职责，以及原生托盘打开配置的路径。 [仓库和操作说明](https://github.com/Manan-Santoki/openpointer) · [发布记录](https://github.com/Manan-Santoki/openpointer/releases/tag/v0.9.1) |
| Base UI | 1.x，约 11.6k Stars，MIT，维护中的组件 | 对照 Number Field 的可访问名称、键盘步进和失焦处理。继续使用既有 Radix Slider 与本机数值框，共用同一显示值和待应用值。 [仓库](https://github.com/mui/base-ui) · [Number Field](https://base-ui.com/react/components/number-field) · [发布记录](https://base-ui.com/react/overview/releases) |
| React Aria | React Spectrum 仓库约 16.1k Stars，Apache-2.0，持续发布 | 阅读 Slider 可访问标签、键盘和数值格式化接口。X11PRO 的滑块与数值框都带档位名称，滑块读作 DPI。 [仓库](https://github.com/adobe/react-spectrum) · [Slider](https://react-spectrum.adobe.com/react-aria/Slider.html) |
| Sonner | 2.0.8，约 13.4k Stars，MIT | 对照通知显示时长、关闭按钮和文档可见性。借鉴反馈语义，用独立 live region 告知成功或错误，需处理的错误保留关闭入口。 [实现](https://github.com/emilkowalski/sonner/blob/main/src/index.tsx) · [发布记录](https://github.com/emilkowalski/sonner/releases/tag/v2.0.8) |
| model-viewer | 4.4.0，Apache-2.0，维护中的 glTF/GLB 查看器 | 对照模型载入、视角轨道和模型交互文档。X11PRO 现有资产是三色两角度的六张真实照片，因此实现可辨认的俯视和斜视切换。运动只改变照片层、灯光层和投影层。 [仓库](https://github.com/google/model-viewer) · [发布记录](https://github.com/google/model-viewer/releases/tag/v4.4.0) |

本次使用 V1.3.0 已锁定的运行依赖，重新组合上述组件。二次开发集中在原有展示层，发行目录沿用 MIT 主许可和各组件已有许可文件。

## 商业界面对照

- Logitech G HUB 把设备入口与 DPI、分配、方案分层。X11PRO 在总览保留通往性能和按键工作区的直达链接。 [官方图文](https://www.logitechg.com/en-sg/software/guides/g-hub-basics)
- Razer Synapse 的鼠标性能和电源设置分别呈现档位、回报率与电量。X11PRO 的板载已生效档和待应用档各有独立标识。 [官方手册](https://dl.razerzone.com/master-guides/RazerSynapse3/VIPERMINISIGNATUREEDITION-000000158-en.pdf)
- Corsair iCUE 的按键分配和可选 DPI 档位以当前设备为中心。X11PRO 的实物热区与可编辑的三键列表联动。 [官方图文](https://help.corsair.com/hc/en-us/articles/360060129832-How-to-Set-up-your-gaming-mouse-in-iCUE-4-or-newer)
- SteelSeries GG Engine 按外设展示配置入口。X11PRO 保持连接状态可见，配置能力取自现有设备读回。 [官方 Engine 介绍](https://steelseries.com/gg/engine)
- Linear 和 Raycast 体现了工作区查找、视图内查找和键盘即时反馈。X11PRO 按层保留命令面板，宏编辑器新增只定位当前动作的查找。 [Linear Search](https://linear.app/docs/search) · [Raycast Manual](https://manual.raycast.com/)
