<img src="assets/brand/png/x11pro-128.png" alt="X11PRO Console 白底黑蛇标志" width="72" height="72">

# X11PRO Console

蛙蛇 X11PRO 非官方开源鼠标配置软件。

[下载 Windows 安装版](https://github.com/chenhao2341/X11PRO-Console/releases/latest) · [便携版与校验值](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.0.0) · [English](README.en.md)

![X11PRO Console Windows 桌面软件的曜石黑设备总览](screenshots/x11pro-console-home-dark.png)

原厂网页能调 DPI 和按键，每次有改动都要再打开浏览器。X11PRO Console 最初是为了解决这个使用上的小麻烦。常用的设备设置、鼠标侧键、宏编辑和方案切换都放在一个 Windows 桌面窗口里，也可以收到系统托盘。

## 下载与安装

- **安装版**｜下载并打开 `X11PRO-Console-v1.0.0-Setup-x64.exe`，安装后从开始菜单打开。桌面快捷方式和开机启动可在安装时选择，开机启动默认关闭。
- **便携版**｜完整解压 `X11PRO-Console-v1.0.0-Portable-x64.zip`，双击 `X11PRO.exe`。程序旁边的文件需要一起保留。
- **X11PRO 宏包**｜单独下载 [X11PRO-Macro-Pack-v1.0.zip](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/X11PRO-Macro-Pack-v1.0.zip)。提供 X11PRO 宏文件、原始 DAT 和可导入的 XML 配置。使用方法见[宏资源库](macros/README.md)。

Windows 10 22H2 或 Windows 11 x64 需要 .NET Framework 4.8+ 和 WebView2 Evergreen Runtime。首次安装运行环境可能要联网，之后软件可离线使用。安装版和便携版都把配置存到 `%LOCALAPPDATA%\X11PRO`。

发布文件没有数字签名，Windows 可能提示发布者未知。下载、校验和依赖链接见[安装说明](docs/install.md)。

## 常用功能

| 想做什么 | 在哪里操作 |
| --- | --- |
| 查看设备状态，调整 DPI 档位与回报率 | 设备总览 → 性能设置 |
| 给中键或侧键设置快捷键、宏 | 按键绑定 |
| 录制、试跑和调整键鼠动作 | 宏工作台 → 快速编辑或高级时间轴 |
| 备份宏库、管理本地配置及应用关联 | 配置管理 |
| 切换曜石黑、白色或石墨绿 | 窗口顶部的外观菜单 |

<details>
<summary>打开更多实际运行截图</summary>

| 宏工作台 | 高级时间轴 |
| --- | --- |
| ![X11PRO 鼠标宏编辑器的快速编辑界面](screenshots/x11pro-macro-editor.png) | ![X11PRO 宏配置与高级时间轴](screenshots/x11pro-macro-timeline.png) |

| X11PRO 侧键映射 | X11PRO DPI 与回报率设置 |
| --- | --- |
| ![蛙蛇 X11PRO 鼠标按键绑定](screenshots/x11pro-button-mapping.png) | ![蛙蛇 X11PRO DPI 档位和回报率设置](screenshots/x11pro-dpi-polling-rate.png) |

| 配置管理 | Windows 安装程序 |
| --- | --- |
| ![X11PRO Console 本地配置管理](screenshots/x11pro-profile-management.png) | ![X11PRO Console Windows x64 安装向导](screenshots/x11pro-windows-installer.png) |

| 白色主题 | 石墨绿主题 |
| --- | --- |
| ![X11PRO Console 白色主题](screenshots/x11pro-light-theme.png) | ![X11PRO Console 石墨绿主题](screenshots/x11pro-graphite-theme.png) |

</details>

## 蛙蛇 X11PRO 驱动常见问题

**蛙蛇 X11 Pro 有没有桌面配置软件？** 有。X11PRO Console 是独立的 Windows 用户态配置工具，适合希望在电脑上离线调参数、改侧键和编辑鼠标宏的人。蛙蛇的[原厂网页配置工具](https://x1a11.yjx2012.com/)仍可使用，本项目与厂商无隶属关系。

**支持哪些连接？** 硬件参数主要在蛙蛇 K-Snake X11PRO 的 2.4G 接收器上验证。有线和蓝牙的不同批次、固件还需要更多实机验证。攻击鲨 Attack Shark X11 是另一款鼠标，适配范围见[兼容性与已知限制](docs/compatibility.md)。

**宏会写进鼠标吗？** 通用宏和按键映射由 Windows 上的 X11PRO Console 执行。关闭软件后这些映射停止运行。DPI 和回报率走鼠标的硬件配置接口。

**怎么改 DPI、回报率或侧键？** 在「性能设置」调整档位与回报率，在「按键绑定」为中键或侧键选择快捷键或宏。详细操作见[常见问题](docs/faq.md)。

## 源码与反馈

从 Windows 上的 PowerShell 7 运行 `./scripts/Build.ps1`。Node.js、WebView2 SDK 和打包说明在[构建指南](docs/build.md)，发布版本与源码提交以 [v1.0.0 标签](https://github.com/chenhao2341/X11PRO-Console/tree/v1.0.0)为准。

项目代码使用 [MIT 许可证](LICENSE)。[第三方组件](THIRD-PARTY-NOTICES.md)和[可选宏资源](macros/README.md)各自保留授权说明。遇到问题欢迎提交 [Issue](https://github.com/chenhao2341/X11PRO-Console/issues)，附上连接方式、固件版本和复现步骤即可。后续版本在 [Releases](https://github.com/chenhao2341/X11PRO-Console/releases) 更新。
