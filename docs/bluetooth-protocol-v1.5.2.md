# X11PRO 蓝牙协议验证

样机为本机配对的 X11PRO，Windows 蓝牙 HID 身份为 `2717:32B0`。标准设备信息返回 Freqchip、Fr-BLE-1.0、固件 6.1.2、设备软件 2.1.7。以下实机结果来自 2026 年 12 月 7 日的同一设备实例。

## 电量与配置通道

| 核查路径 | 实机或源码结果 |
| --- | --- |
| WinRT 直接查询标准电量服务 | `GetGattServicesForUuidAsync(180F, Uncached)` 返回成功和 0 个实例。配对 AEP、BLE 父节点和 HID 服务的电量属性均未取得百分比 |
| Win32 GATT 服务树 | 5 个主服务 `1800`、`1801`、`180A`、`1812` 和 `02F0…FE00`。各主服务的 Include 查询均成功，结果均为空 |
| HOGP 报告 | 鼠标 ID 1 有按键、16 位相对 X/Y、垂直与水平滚动。ID 2 是媒体键。ID 3 是键盘和键盘 LED。各集合的 Feature 长度均为 0，鼠标 Output 长度为 0 |
| HOGP 特征 | Win32 枚举到 HID 信息、控制点、报告映射、Boot 键盘与鼠标报告及 4 个标准 Report。WinRT 拒绝应用读取受保护的 HID 特征值。Windows HID 解析器可枚举操作系统实际取得的报告集合与字段 |
| 私有服务 | `FE00` 及 `FF00–FF03` 的完整 UUID 对应官方 SDK 的 OTA 服务、传输、响应和 OTA 版本特征 |

HOGP §3.2.1 把标准 Battery Service 定义为主服务。即使 HID Report Map 引用了 Battery Level，相应服务也会出现在服务或 Include 检查中。这里的两套服务枚举、Windows 电量属性和 HID 字段相互印证。本机固件的标准蓝牙电量路径缺失。 [Bluetooth SIG HOGP](https://www.bluetooth.com/wp-content/uploads/Files/Specification/HTML/HOGP_v1.0/out/en/index-en.html) · [Win32 主服务枚举](https://learn.microsoft.com/windows/win32/api/bluetoothleapis/nf-bluetoothleapis-bluetoothgattgetservices) · [Win32 Include 枚举](https://learn.microsoft.com/windows/win32/api/bluetoothleapis/nf-bluetoothleapis-bluetoothgattgetincludedservices)

在仅执行读取的实机验证中，`FF02` 返回十字节 `ntf_enable`，`FF03` 返回零字节。官方 SDK 的两个回调完全吻合，后一分支对以 NUL 开头的常量取字符串长度。`FF00` 的读回调进入 OTA 数据处理，本次保留其元数据证据。该匹配说明固件复用了富芮坤 OTA profile，芯片具体料号仍待独立确认。 [官方 SDK UUID 定义](https://github.com/qdfreqchip/FR801xH-SDK/blob/9c19ed5a0fab09ced402384d2d6a785a77e6224a/components/ble/profiles/ble_ota/ota_service.h#L18-L26) · [官方 SDK 回调](https://github.com/qdfreqchip/FR801xH-SDK/blob/9c19ed5a0fab09ced402384d2d6a785a77e6224a/components/ble/profiles/ble_ota/ota_service.c#L115-L136)

## YJX 同族实现边界

- YJX 原厂页面留存的 82,330 字节脚本散列为 `A89666EEF4B6376C9FEE27ABF3ADBC3743EFC2C2B34416DA7CEA80592FFAFAF1`。手动选择和重连均使用 WebHID 的 `A8A4/A8A5:2255`、`FF01:0010` 过滤，连接枚举分 USB 和 2.4G。分析覆盖该脚本，REA 留存记录为 `ev_f13cd2158183480a4cf7def0f1fbd36da583732ad315dc187506f1b31e187c92`。 [YJX 原厂前端](https://x1a11.yjx2012.com/)
- OpenMouse 的 K-Snake 实机确认范围为 2.4G、2.1.7 固件和 `FF01:0010` 双向 64 字节报告。EWEADN 同族用同一 USB 厂商集合，但使用另一个报告编号，并显式限定 USB/2.4G。PeriHub 的同族协议说明也落在 USB 接口 2。当前样机的蓝牙 HID 没有该集合，尚无蓝牙 DPI、设定回报率或板载功能读写承载证据。 [OpenMouse K-Snake](https://github.com/OpenMouse-Project/mouse-protocol/blob/9ad3834ca081dc8a1d2547092c4ed44e482f3218/src/drivers/ksnake/hid.ts#L75-L109) · [EWEADN 控制实现](https://github.com/mimuruu/EWEADN-GS02-Pro-Control/blob/f31692d28476c82a787d2f933d3b1ba608a14b35/backend/hid.py#L110-L127) · [PeriHub 协议证据](https://github.com/hex-dump/perihub/blob/main/docs/protocols/yjx-mice.md)

## 回报率、空闲与唤醒

| 链路证据 | 当前样机 |
| --- | --- |
| 外设在 GAP `2A04` 公布的首选参数 | 小端字节 `08 00 0A 00 00 00 90 01`。间隔 10–12.5 ms，外设延迟 0 个事件，监督超时 4,000 ms |
| Windows 当前协商参数 | 间隔 7.5 ms，空闲可跳过 32 个事件，监督超时 2,000 ms，发送和接收均为 LE 1M |

首选参数和当前参数分别来自设备特征读回和 Windows 链路查询。两组字段都描述蓝牙链路调度。主机报告频率由实际移动报告计算，板载回报率设定仍缺读写证据。 [Bluetooth Core 链路层](https://www.bluetooth.com/wp-content/uploads/Files/Specification/HTML/Core-61/out/en/low-energy-controller/link-layer-specification.html) · [微软连接参数](https://learn.microsoft.com/windows/uwp/api/windows.devices.bluetooth.bluetoothleconnectionparameters?view=winrt-26100) · [微软 PHY 查询](https://learn.microsoft.com/windows/uwp/api/windows.devices.bluetooth.bluetoothledevice.getconnectionphy?view=winrt-26100)

V1.5.2 在控制台前台用 Windows 链路状态确认连接，短时持有已配对的目标实例。空闲轮询只读链路状态和参数。自动 GATT 查询需要最近的 X11 输入，并按读数结果限频。离开前台、挂起、断连或切换输入方式会使在途读取失效。蓝牙 HID 接口移除后可用已确认的配对身份查询链接是否恢复。Windows 恢复继续保持输入安全暂停，直到用户启用。2.4G 输入出现后恢复原有读取与写入核验路径。

HOGP 的 HID Control Point 可参与主机挂起流程，固件也可能自行管理空闲和重连。本机 Win32 枚举到了控制点和 HID Information。HID Information 的数据由系统管理，外设的精确休眠策略和远程唤醒标志未取得独立读回。界面只报告实际观测到的连接状态、断开与恢复时间。 [Bluetooth SIG HID Control Point 与 Idle Connection](https://www.bluetooth.com/wp-content/uploads/Files/Specification/HTML/HOGP_v1.0/out/en/index-en.html)
