# X11PRO Console v1.1.0 · Windows x64

第一版发布后，自己又用了一段时间。那时我经常来回切页面确认设备状态，鼠标图也很难看清侧键。于是这次先把首页、产品图和托盘好好整理了一遍。

- **首页一眼能看清。** 连接状态、电量、DPI 和回报率都在设备总览。生效方案和按键分配也能直接看见。
- **鼠标图能看全，也能放大看侧键。** 黑、白、橙三色可以随时换，选过的颜色会记住，首页和按键绑定页一起切换。按键热区在俯视图，产品图可以放大、拖动、用方向键平移和一键复位。
- **主题和托盘也顺手了一点。** 修了浅色主题的产品图，统一了三套主题的控件，并解决了设备刷新时导航条抖动的问题。原生 Windows 托盘菜单跟随当前主题。

![X11PRO Console v1.1.0 以演示配置显示橙色蛙蛇 X11PRO 和设备读数](../screenshots/ui-round-2/home-dark.png)

## 下载

从当前发行页选择安装版或便携版。两站使用同一份 Windows 软件包和 SHA-256 校验清单。 [GitHub 主仓库](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.1.0) · [GitCode 国内分发](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.1.0) · [安装与校验](install.md)

| 文件 | 说明 |
| --- | --- |
| `X11PRO-Console-v1.1.0-Setup-x64.exe` | 当前用户安装。可选桌面快捷方式和登录时启动。 |
| `X11PRO-Console-v1.1.0-Portable-x64.zip` | 整包解压后运行 `X11PRO.exe`。 |
| `SHA256SUMS.txt` | 按文件名核对下载的 EXE 与 ZIP。 |

适用 Windows 10 22H2 或 Windows 11 x64，需要 .NET Framework 4.8+ 和 WebView2 Evergreen Runtime。程序及安装包未签名。蛙蛇 X11PRO 的硬件参数读写主要在 2.4G 接收器上验证，有线、蓝牙和更多固件批次的覆盖见兼容性说明。 [兼容性](compatibility.md) · [许可证及第三方声明](../THIRD-PARTY-NOTICES.md)

Windows 包的构建修订是 `62dad94edc47ed07e450602a4d0b652ec1f40b79`。公开 `v1.1.0` 标签收录对应的程序源码与本版文档，显示的界面使用演示数据。 [构建方法](build.md)

## English

The v1.1.0 release makes the K-Snake X11PRO device status easier to read at a glance. Home and Button Mapping share your saved black, white, or orange shell preference. The product viewer supports zoom, drag and arrow-key panning, and reset. The update also fixes Light theme rendering and navigation movement during device updates, and adds a native tray menu that follows the active theme.

Both Windows x64 editions are unsigned. Hardware settings were verified with the 2.4 GHz receiver. Keep the entire extracted folder together if you choose Portable. [Installation and SHA-256](install.md) · [Compatibility](compatibility.md)
