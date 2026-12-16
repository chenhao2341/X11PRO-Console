# V1.5.1 本地蓝牙适配

鼠标切到蓝牙后，控制台按 Windows 的鼠标输入接口定位对应的低功耗蓝牙设备。重新打开软件时，即使 2.4G 接收器仍插着，也能优先识别已经连接的蓝牙鼠标。用鼠标产生 2.4G 或有线输入后，刷新会跟随新的输入方式。自动读取在前台运行，切换连接、挂起或离开前台时丢弃失效读数。

## 本机读回

| 蓝牙设备信息 | 2026-12-07 实机读回 |
| --- | --- |
| 设备信息厂商和型号 | Freqchip · Fr-BLE-1.0 |
| 蓝牙固件、设备软件、硬件版本 | 6.1.2 · 2.1.7 · 1.0.0 |
| GATT 服务 | 通用访问、通用属性、设备信息、HID、富芮坤 OTA |
| 原始鼠标 HID | 9 字节输入报告，无输出和特性报告 |
| 电量 | 本机实时枚举无 180F 电量服务，Windows 电量属性也无值 |
| 板载设置 | 当前蓝牙接口没有可验证的 DPI、设定回报率和板载按键配置通道 |

厂商服务 UUID 和特征权限符合富芮坤 OTA 文档。当前发行版只读取低功耗蓝牙标准设备信息和电量特征。当前鼠标在 2.4G 下的 2.1.7 版本校验与写入路径继续由接收器独立处理。 [富芮坤 FR801xH SDK 文档](https://images.tuyacn.com/rms-static/62ee2340-00e4-11ec-bcdf-4bac2b1d3cd1-1629374145396.pdf#page=103)

## 在蓝牙模式使用

1. 连接鼠标并移动一下。首页显示蓝牙连接和读回的固件。点连接状态可查看设备软件、厂商、硬件版本和 GATT 服务。
2. 进入「蓝牙性能检测」，可用硬件实验室测量 CPI、主机报告频率，以及中键、侧键和滚轮输入。沿直尺移动时输入尺量距离。完成的有效采样在本次连接中显示于首页，切换 DPI 档位后可重新测量。
3. 电量优先读取设备标准服务的 Battery Level。若 Windows 提供缓存值，百分比带「缓存」标记。有效实时百分比保存在独立的蓝牙电量历史。当前样机显示「设备未公开」。
4. 更改已验证的硬件参数时，切回 2.4G 并移动鼠标。系统宏和按键绑定继续按现有映射开关工作。

性能实测由前台 Windows Raw Input 采样。CPI 来自净位移计数和尺量距离，频率来自主机收到的报告。蓝牙休眠、唤醒或连接变化后，需要重新采样。 [Windows GATT 客户端](https://learn.microsoft.com/windows/apps/develop/devices-sensors/gatt-client) · [Microsoft 蓝牙电量指南](https://learn.microsoft.com/windows-hardware/design/accessory-guidelines/bluetooth-accessory-guidelines-battery-profiles-services)
