# V1.5.6 蓝牙实机复核

2026 年 12 月 12 日，X11PRO 在同一台 Windows 主机从 2.4G 切至蓝牙，接收器保留。只读观察，未发起配对、订阅、OTA、固件或参数写入。

| 项目 | 现场返回 | 能确认的范围 |
| --- | --- | --- |
| 2.4G 切换前 | 2.1.7，77%，1500 DPI，1000 Hz | 接收器硬件读回。切到蓝牙后接收器明确返回离线 |
| 蓝牙身份 | 2717:32B0，Freqchip，Fr-BLE-1.0，固件 6.1.2，软件 2.1.7 | 未确认具体芯片型号 |
| 服务 | 1800、1801、180A、1812、02F00000-0000-0000-0000-00000000FE00 | WinRT 非缓存枚举与 Win32 服务清单一致，逐个查询包含服务均为 0 |
| 电量 | 单独非缓存查询 180F 成功，0 个实例。Windows 两项电量属性均为空 | 此次连接没有可读的标准电量服务，HID 描述符也无 06:20 电量字段 |
| 首选连接参数 | 1800 / 2A04 返回 `08 00 0A 00 00 00 90 01` | 鼠标首选 10–12.5 ms、跳过 0 次、监督超时 4000 ms |
| 当前协商参数 | 7.5 ms、可跳过 32 次、监督超时 2000 ms、双向 LE 1M | 链路时序不能确定鼠标设定回报率 |

## DPI 和回报率

WinRT 对 1812 的特征访问返回 AccessDenied。Win32 仍可列出十个特征，其中四个 2A4D 分别为三个只读通知和一个可写报告。沿 Windows 设备父节点核对同一 LE 鼠标的全部 HID 顶层集合，再检查每个报告的字段。

| HID 集合 | 报告 ID | 输入 / 输出 / Feature 字节数（含 ID） | 已解析内容 |
| --- | --- | --- | --- |
| 鼠标 | 1 | 9 / 0 / 0 | 16 个按键位，X、Y 各 16 位，纵横滚轮各 8 位 |
| 多媒体 | 2 | 3 / 0 / 0 | 消费者控制 |
| 键盘 | 3 | 9 / 2 / 0 | 键盘输入，输出只有指示灯 |

[X11 原厂脚本](https://x1a11.yjx2012.com/_next/static/chunks/app/page-8b304dfc1e30859a.js) 匹配 A8A4/A8A5:2255 的 FF01:0010 集合。[YJX 通用脚本](https://dpitest.yjx2012.com/_next/static/chunks/app/page-5d1eb1b3328d76cb.js) 有 A8A4:2265 蓝牙分支，界面中存在固定的 133 Hz 文案。这台设备的蓝牙身份、集合和报告长度均不匹配已验证的 [K-Snake 读写协议](https://github.com/OpenMouse-Project/mouse-protocol/blob/9ad3834ca081dc8a1d2547092c4ed44e482f3218/src/drivers/ksnake/hid.ts#L75-L109)。唯一的自定义服务与 [Freqchip OTA 定义](https://github.com/qdfreqchip/FR801xH-SDK/blob/9c19ed5a0fab09ced402384d2d6a785a77e6224a/components/ble/profiles/ble_ota/ota_service.h#L18-L26) 匹配，[此前回调核验](bluetooth-protocol-v1.5.2.md) 已记录风险。

本机当前固件在上述公开通道中未提供三项读数。无法据此排除未公开协议或其他硬件批次。若出现同身份的原厂蓝牙配置实现、可复现的已知只读请求及回复，或新服务和描述符，可继续核验。维持只读，禁止借用 OTA、键盘灯或未知字段试写。

## 本地版行为

- 仅由确认为当前设备的硬件回复提供实时数值。切换期间清空当前读数，保留本次运行中上次配置读回的方式和时间。连接状态轮询不会重置硬件读数的时间。
- 仅在唯一电量服务上读取 2A19，必要时读取符合 [BAS 1.1](https://www.bluetooth.com/wp-content/uploads/Files/Specification/HTML/BAS_v1.1/out/en/index-en.html) 的 2BED。检查电池存在标志、可选字段位置、长度和百分比范围。[Zephyr 实现](https://github.com/zephyrproject-rtos/zephyr/blob/main/subsys/bluetooth/services/bas/bas_bls.c) 可交叉核对。此项仅通过构造报文测试，样机缺少 180F。
- 通过 [GAP 2A04](https://www.bluetooth.com/wp-content/uploads/Files/Specification/HTML/Core-61/out/en/host/generic-access-profile.html) 显示首选时序，单列实际协商参数和主机测量值。协议背景见 [HOGP](https://www.bluetooth.com/wp-content/uploads/Files/Specification/HTML/HOGP_v1.0/out/en/index-en.html)。
- 使用原有前台与空闲限制。空鼠标报告不改变读数来源，切换事件合并后再自动查询，手动刷新立即执行。观察到输入恢复与观察到链路重连分开记录。
