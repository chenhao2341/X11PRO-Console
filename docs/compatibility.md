# 兼容性与已知限制 / Compatibility and known limits

| 场景 | 当前验证范围 |
| --- | --- |
| 型号 | 蛙蛇 K-Snake X11PRO。攻击鲨 Attack Shark X11 属于另一产品。 |
| Windows | 安装目标为 x64 Windows 10 22H2 和 Windows 11，已有验证主要在 Windows 11。 |
| 2.4G 接收器 | 已在一台机器和对应接收器上验证设备识别、DPI 与回报率参数读取和写入。其他硬件批次和固件可能不同。 |
| 有线 USB | 有识别路径。不同固件的读写与回读仍需实机覆盖。 |
| 蓝牙 | 可区分 Windows 报告的设备来源。蓝牙上的硬件参数配置与侧键兼容性未完整验证。 |

回报率设定值和电脑实际收到的移动报告是两回事。前景采样工具可以查看趋势，系统调度和移动方式会影响读数，最终实机验收仍在继续。多键重叠、偶发输入失灵或系统提示音，以及长期后台运行也需要更多实机反馈。

可编程的中键、侧键和通用宏主要依赖 Windows 用户态。须保持 X11PRO Console 运行，可从托盘暂停或退出。鼠标的基础移动与点击由 Windows 提供。板载宏和跨机器保持映射的能力尚未确认。

## English

Hardware configuration was verified with a K-Snake X11PRO and its 2.4 GHz receiver on Windows 11. The x64 release targets Windows 10 22H2 and Windows 11. Other firmware versions, hardware batches, wired read/write behavior, and Bluetooth side-button behavior have limited coverage.

A configured polling rate and the reports received by Windows are different measurements. The foreground sampler shows received reports, and it still needs broader hardware validation. Overlapping inputs, occasional input loss or Windows tones, and long-running stability also need more real-world reports.

Macros and remaps run through the Windows app. Keep it running in the notification area to use them. Onboard macros and mappings that follow the mouse to a different PC are unverified.
