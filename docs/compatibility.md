# 兼容性与已知限制 / Compatibility and known limits

| 场景 | 当前验证范围 |
| --- | --- |
| 型号 | 蛙蛇 K-Snake X11PRO。攻击鲨 Attack Shark X11 属于另一产品。 |
| Windows | 安装目标为 x64 Windows 10 22H2 和 Windows 11，已有验证主要在 Windows 11。 |
| 2.4G 接收器 | 同一接收器和固件 2.1.7 有识别、DPI 与回报率参数读写证据。连接详情区分接收器在位、Windows 输入和鼠标回复。 |
| 有线 USB | 已实现独立标识和只读通道识别，仍需对应实机验证。 |
| 蓝牙 HID | 已验证连接、固件、协商间隔和 HID 集合。样机未提供标准电量服务和已知配置通道，读取三项硬件参数请用 2.4G。 [协议证据](bluetooth-protocol-v1.5.6.md) |

有效电量低于或等于 15% 时给出低电量提示。当前电量查询失败、但同一配置接口仍能回读参数时，会标出上一次的读数。诊断可查看原始电量回复字段。充电状态有待实物对照。

回报率设定值和电脑实际收到的移动报告是两回事。前景采样工具可以查看趋势，系统调度和移动方式会影响读数，最终实机验收仍在继续。多键重叠、偶发输入失灵或系统提示音，以及长期后台运行也需要更多实机反馈。

可编程的中键、侧键和通用宏主要依赖 Windows 用户态。须保持 X11PRO Console 运行，可从托盘暂停或退出。鼠标的基础移动与点击由 Windows 提供。板载宏和跨机器保持映射的能力尚未确认。

## English

Hardware configuration was verified with a K-Snake X11PRO and its 2.4 GHz receiver on Windows 11. The x64 release targets Windows 10 22H2 and Windows 11. Other firmware versions, hardware batches, wired read/write behavior, and Bluetooth side-button behavior have limited coverage.

A configured polling rate and the reports received by Windows are different measurements. The foreground sampler shows received reports, and it still needs broader hardware validation. Overlapping inputs, occasional input loss or Windows tones, and long-running stability also need more real-world reports.

Macros and remaps run through the Windows app. Keep it running in the notification area to use them. Onboard macros and mappings that follow the mouse to a different PC are unverified.
