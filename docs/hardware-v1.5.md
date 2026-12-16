# X11PRO 硬件证据与三模能力

以日常版 `46d82d5` 的设备实践为起点。V1.5.0 在 Windows x64 上通过 VID/PID、USB 接口号、顶层 HID 用途、报告 ID 和长度确定配置集合。应用能力来自该集合实际回包。与 YJX 同族的其他型号可能使用相同 VID/PID。

## HW-01 传感器和灯光

下表为本机 2.4G 固件 2.1.7 的历史完整参数快照。偏移以去掉 Windows 报告 ID 的 64 字节回复为准。当前程序从已经执行的配置读回中显示原始字段。查看路径是「诊断与关于 → 连接详情 → 高级参数原始读数」。

| 字节 | 原厂 WebHID 命名或语义 | 历史实机值 | 工程结论 |
| --- | --- | --- | --- |
| 9 | 灯效模式 | `02` | 一个当前值，颜色、亮度、模式可调性及状态灯对应关系待实物验证 |
| 48 | 滚轮标志 | `00` | 保留原值，未确认该机型可调项目 |
| 49 | LOD | `FF` | 本机没有可确认的有效档位或毫米值 |
| 50 | 传感器标志 | `01` | Motion Sync、Angle Snapping、Ripple Control 的位语义待确认 |
| 51 | 按键响应候选字段 | `0A` | 去抖单位及生效行为待确认 |
| 52 | 睡眠字段 | `FF` | 本机没有可确认的可编辑休眠时长 |
| 53 | 高速模式字段 | `FF` | 本机没有可确认的可用数值 |
| 55 | 唤醒与移动灯复合字段 | `00` | 保留原值，设备提示行为待实物验证 |

原厂网页的 JavaScript 识别这组字段并包含通用面板默认值。实际报告值与网页默认值分开记录。V1.5 保持原有 DPI 和回报率写入路径，对上述字段只提供读回证据。DPI 档数来自报告，改变档数的能力尚待证实。厂商脚本样本 SHA-256 为 `A89666EEF4B6376C9FEE27ABF3ADBC3743EFC2C2B34416DA7CEA80592FFAFAF1`。 [原厂 X11 WebHID](https://x1a11.yjx2012.com/)

## HW-02 普通板载配置

- 既有 2.4G 实机记录已证实 DPI 从 1500 到 1600 再回 1500，以及回报率从 250 到 500 再回 250 的往返读回。最后一次恢复记录确认原值。现有应用通过临时待核实记录、恢复快照和两次独立 GET 保护设置。
- 2026-12-06 的实机单次固件读回返回 2.1.7。V1.5 将已有写入与板载查询限制在实际观测到的接收器版本回复。进入写入前会重新读回，并要求 `MI_02`、厂商配置集合与报告格式相匹配。旧快照可按原接口、固件及现有的实机资格读取。
- 「配置管理 → 检测板载按键」在同一合格接口上核对两份正常按键表。历史实机返回全 `FF`，表示没有可确认的键表。程序会报告读取结果，只展示两次一致的真实普通按键数据。
- Windows 配置保存在本机 XML。DPI 和回报率由设备提供独立读回。完全断电、换电脑和板载多槽位的持久性仍待核实。本机宏与映射继续由 Windows 用户态执行。

## HW-06 连接能力矩阵

| 核验项 | 2.4G 接收器 | 有线 USB | Bluetooth HID |
| --- | --- | --- | --- |
| Windows 接口枚举 | 实机见 `A8A5:2255` | 识别 `A8A4:2255`，待插线 | 实机见 BLE HID 服务 `1812`，设备对 `2717:32B0` |
| 设备识别 | 历史与当前接收器证据 | 需真实线缆和设备接口 | 已识别 Windows HID 标识，实际连接状态待测 |
| 实体移动 | 原有实机用例已有事件记录 | 待实机 | 待实机 |
| 实体按键与滚轮 | 原有侧键记录，V1.5 全键健康扫描待操作 | 待实机 | 五键与滚轮待实机 |
| 配置通道 | `MI_02`、厂商集合、报告 0 已观察 | 独立 USB 只读通道，需实机确认报告 | 当前提供 Windows 输入观测 |
| 固件读取 | V1.5 实机 2.1.7 | 只读，待验证 | 暂无已验证通道 |
| DPI 读取 | 当前六档实测 | 只读，待验证 | 暂无已验证通道 |
| DPI 写入 | 已有实机往返回读，V1.5 同版权限与草稿界面已核对 | 界面保持只读 | 暂不可用 |
| 回报率读取 | 当前实际设定可读 | 只读，待验证 | 暂无已验证通道 |
| 回报率写入 | 已有实机往返回读，V1.5 同版权限与草稿界面已核对 | 界面保持只读 | 暂不可用 |
| 电量读取 | V1.5 读到有效原始百分比 | 待验证，当前不发接收器电量协议 | 待确认可用电池服务和设备归属 |
| 充电状态 | 原始相邻字节已可查看，语义待同步充放电验证 | 待验证 | 待验证 |
| 板载普通能力 | 参数已独立读回，按键表未取得，跨电脑保持待验 | 待验证 | 待验证 |
| 休眠和唤醒 | Windows 通知后取消旧读回及前台重查已有回归，完整电源周期待实机 | 待实机 | 待实机 |
| 拔插和模式切换 | 接入、移除、挂起有状态门禁回归 | 待实机换线 | 待实机切换 |

## 协议源码对照

| 项目 | 快照与许可 | 阅读位置和使用 |
| --- | --- | --- |
| OpenMouse Mouse Protocol | `9ad3834`，2026-12-05，AGPL-3.0 | 核对 K-Snake 参数、配对查询和电量响应的布局。保留项目自己的 C# 编解码及实机模式门禁。 [编解码](https://github.com/OpenMouse-Project/mouse-protocol/blob/9ad3834ca081dc8a1d2547092c4ed44e482f3218/src/ksnake/index.ts) · [WebHID 驱动](https://github.com/OpenMouse-Project/mouse-protocol/blob/9ad3834ca081dc8a1d2547092c4ed44e482f3218/src/drivers/ksnake/hid.ts) |
| OpenMouse | `2341d43`，2026-12-05，AGPL-3.0 | 对照设备适配、读取状态与测试分层。源码仅作研究。 [设备控制器](https://github.com/OpenMouse-Project/openmouse/blob/2341d43d5cf947d25374d505cbc8fff17abf2205/src/device/controller.ts) |
| PeriHub | `aed910e`，2026-12-05，MIT | 研究 YJX 的集合识别、报告帧和带转录的测试，可解释其他同 VID/PID 型号的布局差异。 [YJX 协议](https://github.com/hex-dump/perihub/blob/aed910ed9fd0f21ade9900bb8060ab2a70130480/docs/protocols/yjx-mice.md) · [Rust 实现与测试](https://github.com/hex-dump/perihub/blob/aed910ed9fd0f21ade9900bb8060ab2a70130480/crates/perihub-core/src/peripheral/yjx.rs) |
| Claws Mouse Linux | `ed9e0e9`，2026-07-26，MIT | 对照同族 Linux/Tauri 设备访问和参数承载。Windows 继续沿用系统 HID 通道。 [HID 实现](https://github.com/naevui/claws-mouse-linux/blob/ed9e0e9cb2a22d531666412a3a41ef46b6541d44/claws-app/src-tauri/src/hid.rs) |
| EWEADN GS02 Pro Control | `f31692d`，2026-10-07，MIT | 对照后端 HID 协议与接口用法。该产品的字段支持需要与蛙蛇实机分别验证。 [HID 实现](https://github.com/mimuruu/EWEADN-GS02-Pro-Control/blob/f31692d28476c82a787d2f933d3b1ba608a14b35/backend/hid.py) |
| HIDAPI | `2df47a9`，2026-12-02，多许可含 BSD-3-Clause | 对照 Windows 重叠读取和关闭时等待取消完成的实现。继续使用本项目已有 Win32 句柄封装。 [Windows 实现](https://github.com/libusb/hidapi/blob/2df47a9c5eb9e8d2ebd39aa2db9a64591eb2fff3/windows/hid.c) · [许可](https://github.com/libusb/hidapi/blob/2df47a9c5eb9e8d2ebd39aa2db9a64591eb2fff3/LICENSE.txt) |

上述源码用于协议判读与生命周期对照。V1.5 复用项目自有 Win32 封装及已有组件，随包继续包含 MIT 主许可及依赖许可。
