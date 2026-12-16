## X11PRO Console v1.5.6 · Windows x64

本版汇总自 v1.4.1 以来的更新，适用于蛙蛇 K-Snake X11PRO。非官方开源工具，安装程序与应用均未进行数字签名。

- 设备连接详情分别显示 Windows 枚举、最近实体输入和配置读回时间。切换连接方式时清除旧参数，减少空报告引发的误切换。
- 新增蓝牙链路、休眠恢复和 HID 报告诊断，将设备读回与软件实测分开。实测样机蓝牙固件 6.1.2 未提供标准电量服务和已知厂商配置接口。读取电量、DPI 与设定回报率请使用 2.4G 接收器。
- 硬件实验室支持报告间隔、位移、按键与滚轮检测。诊断页可查看事件时间线与电量历史。
- 宏库支持分组、导入预览、同名比较和按批次撤回，支持 G502 旧版 DAT 与 X11PRO XML。软件偏好中可手动检查更新。

### 下载与升级

安装版选 Setup，便携版请完整解压 ZIP。先从托盘退出旧版，建议备份 %LOCALAPPDATA%\X11PRO 下的配置。两个版本共用此目录。下载后可使用 SHA256SUMS.txt 核验。需要 Windows 10 22H2 或 Windows 11 x64、.NET Framework 4.8+ 与 WebView2 Evergreen Runtime。

### English

This release adds Bluetooth link and HID diagnostics, hardware testing, grouped macro imports with preview and undo, and manual update checks. Use the 2.4 GHz receiver for battery, DPI and configured polling rate on the tested device. Exit the previous version before upgrading. Both Windows packages are unsigned.
