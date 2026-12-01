<img src="assets/brand/png/x11pro-128.png" alt="X11PRO Console 白底黑蛇标志" width="72" height="72">

# X11PRO Console

**在一个 Windows 窗口里，调蛙蛇 X11PRO 的 DPI、改侧键、管理宏。** X11PRO Console 是免费的非官方开源桌面工具。装好运行环境后，日常配置可以离线完成。

[下载安装版](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/X11PRO-Console-v1.0.0-Setup-x64.exe) · [下载便携版](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/X11PRO-Console-v1.0.0-Portable-x64.zip) · [下载 X11PRO 宏包](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/X11PRO-Macro-Pack-v1.0.zip) · [English](README.en.md)

国内下载可选 GitCode，提供同版 Windows 安装包、便携包和 SHA-256 校验文件。 [GitCode 发行版](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.0.0)

**想先用现成的宏？** v1.0.0 随附可单独下载的 X11PRO 宏包，收录 **49 份原始 DAT 和 288 条已整理成 XML 的宏**。库里有 CF、CS:GO、LOL、PUBG、和平精英、黑神话：悟空、永劫无间、逆战等目录。可以先看每款游戏里有什么，再挑自己需要的。 [浏览宏资源库](macros/README.md)

![X11PRO Console 实际运行截图，展示设备连接、电量、DPI、回报率和当前配置](screenshots/x11pro-console-home-dark.png)

## 用它能省下哪些步骤

### 改完 DPI 和回报率，直接看设备回读

打开「性能设置」就能看到当前 DPI 档位和回报率。改好后点「应用到鼠标」，软件会重新读取设备值，你可以直接确认设置是否同步。想看看电脑实际收到了多少移动报告，还可以用前景采样观察趋势。 [DPI 与回报率界面](screenshots/x11pro-dpi-polling-rate.png)

### 把常用操作放到鼠标中键和侧键上

中键和两个侧键可以绑定快捷键或宏。比如把侧键设成复制、粘贴，也可以给常用程序单独存一套设置。开启「前台应用自动切换」后，切换到关联的程序时软件会自动选用对应方案。临时想停用映射，可以从 Windows 托盘暂停。 [按键绑定](screenshots/x11pro-button-mapping.png) · [配置管理](screenshots/x11pro-profile-management.png)

### 录下动作、改好时间，再决定是否绑定

在「宏工作台」可以录制、逐步添加或编辑键鼠动作，也可以打开高级时间轴查看点击、按键和等待的顺序。比如导入一个现成宏后，想把某一段等待从 80 ms 改成别的值，直接选中那一步编辑即可。先在测试区试跑，合适再绑定。需要立即停止时，点击窗口上的「紧急停止」。

| 快速编辑 | 高级时间轴 |
| --- | --- |
| ![X11PRO 宏工作台快速编辑的真实窗口](screenshots/x11pro-macro-editor.png) | ![X11PRO 高级时间轴展示动作顺序和等待时长](screenshots/x11pro-macro-timeline.png) |

## X11PRO 宏包怎么用

- **已有自己的宏库**。选原始 DAT，在「宏工作台 → 筛选与导入 → 导入 DAT 宏」预览，再把选中的条目加入现有宏库。
- **想加载一整组宏**。宏包里有 **18 份按游戏和用途整理的 XML**，另附一份含 **13 条宏的实际配置副本**。在「配置管理」先导出自己的配置，再导入想用的 XML。导入 XML 会替换当前方案和宏库。

软件首次启动时提供「复制」「粘贴」两个办公示例。游戏宏随版本单独下载，选好后可自行导入、编辑或绑定。使用时请遵守对应游戏和平台的规则。 [宏包下载与游戏目录](macros/README.md)

## 第一次使用

1. 安装版双击运行，可选桌面快捷方式和开机启动。便携版完整解压后双击 `X11PRO.exe`。
2. 用 2.4G 接收器连接并唤醒鼠标，从设备总览确认状态。再到「性能设置」查看当前 DPI 和回报率。
3. 打开「宏工作台」，在测试区试一下「复制」或「粘贴」。熟悉后再导入宏包，或去「按键绑定」设置自己的快捷键。

支持目标为 Windows 10 22H2 或 Windows 11 x64，需要 .NET Framework 4.8+ 和 WebView2 Evergreen Runtime。安装程序与主程序未签名。两种版本的设置都保存在本机 `%LOCALAPPDATA%\X11PRO`，也可以从「配置管理」导出 XML 备份。 [安装和校验说明](docs/install.md) · [SHA-256](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/SHA256SUMS.txt)

<details>
<summary>查看真实安装向导与三种外观</summary>

| 安装向导 | 白色主题 | 石墨绿主题 |
| --- | --- | --- |
| ![X11PRO Console Windows x64 安装向导](screenshots/x11pro-windows-installer.png) | ![X11PRO Console 白色主题](screenshots/x11pro-light-theme.png) | ![X11PRO Console 石墨绿主题](screenshots/x11pro-graphite-theme.png) |

</details>

## 我的鼠标能用吗？

这个项目面向 **蛙蛇 K-Snake X11PRO**。硬件参数的读取、写入和回读主要在 2.4G 接收器上实测。有线、蓝牙和其他固件批次还需要更多验证。宏与按键映射由 Windows 上的 X11PRO Console 执行。攻击鲨 Attack Shark X11 属于另一产品。 [兼容性与已知限制](docs/compatibility.md)

如果你在找蛙蛇 X11PRO 驱动，X11PRO Console 可以作为独立的桌面配置工具使用。原厂网页配置入口仍由厂商维护。 [原厂网页工具](https://x1a11.yjx2012.com/) · [常见问题](docs/faq.md)

## 源码与反馈

在 Windows PowerShell 7 中运行 `./scripts/Build.ps1`。版本源码见 v1.0.0 标签，项目代码采用 MIT。 [构建指南](docs/build.md) · [v1.0.0 源码](https://github.com/chenhao2341/X11PRO-Console/tree/v1.0.0) · [许可](LICENSE) · [第三方声明](THIRD-PARTY-NOTICES.md)

遇到问题，可以在反馈里附上 Windows 版本、连接方式、固件和复现步骤。 [提交反馈](https://github.com/chenhao2341/X11PRO-Console/issues) · [后续版本](https://github.com/chenhao2341/X11PRO-Console/releases)
