<img src="https://api.gitcode.com/api/v5/repos/gcw_1yYJM2VV/X11PRO-Console/raw/assets/brand/png/x11pro-128.png?ref=v1.0.0" alt="X11PRO Console 标志" width="72" height="72">

# X11PRO Console

**蛙蛇 X11PRO 的 DPI、回报率、鼠标侧键和宏，都能在一个 Windows 窗口里设置。**

买了这只鼠标后，我想要一个随时能打开的桌面配置工具，就借助 AI Coding 和开源技术做了 X11PRO Console。它是个人开发、免费开源的蛙蛇鼠标配置软件。运行环境装好后，日常配置可以离线完成。

[GitCode 下载安装版](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/download/v1.0.0/X11PRO-Console-v1.0.0-Setup-x64.exe) · [下载便携版](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/download/v1.0.0/X11PRO-Console-v1.0.0-Portable-x64.zip) · [SHA-256 校验文件](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/download/v1.0.0/SHA256SUMS.txt) · [v1.0.0 发行页](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.0.0)

[安装与校验说明](docs/install.md) · [兼容性](docs/compatibility.md) · [GitHub 主仓库](https://github.com/chenhao2341/X11PRO-Console) · [English](README.en.md)

![X11PRO Console v1.0.0 在 Windows 上的实际窗口，显示设备、电量、DPI、回报率和当前配置](https://api.gitcode.com/api/v5/repos/gcw_1yYJM2VV/X11PRO-Console/raw/screenshots/x11pro-console-home-dark.png?ref=v1.0.0)

## X11PRO 驱动下载 · Windows x64 v1.0.0

安装版、便携版和校验文件来自 GitHub Release 的原件，可直接在 GitCode 下载。 [GitCode 发行页](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.0.0)

| 文件 | 怎么选 |
| --- | --- |
| `X11PRO-Console-v1.0.0-Setup-x64.exe` | 平时在这台电脑上使用，安装后从开始菜单打开。可选桌面快捷方式和登录时启动。 |
| `X11PRO-Console-v1.0.0-Portable-x64.zip` | 想先试用，完整解压后运行 `X11PRO.exe`。 |
| `SHA256SUMS.txt` | 核对下载的 EXE 和 ZIP，与清单中的同名条目逐一比较。 |

支持 Windows 10 22H2 或 Windows 11 x64，需要 .NET Framework 4.8+ 和 WebView2 Evergreen Runtime。程序和安装器未签名，Windows 可能显示未知发布者或 SmartScreen 提示。打开前核对来源和 SHA-256。若校验不一致，或安全软件明确报告威胁，请停止安装。 [安装及 PowerShell 校验步骤](docs/install.md) · [GitHub 原始发行版](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.0.0)

## 用它能省下哪些步骤

### X11PRO DPI 设置和回报率设置

用 2.4G 接收器连接，在「性能设置」调整 DPI 档位和回报率。点「应用到鼠标」后，可以重新读取设备值，直接确认鼠标当前使用的设置。想看 Windows 实际收到的移动报告，可在前景采样区观察趋势。

![实际运行的性能设置界面，显示 DPI 档位、回报率和前景采样](https://api.gitcode.com/api/v5/repos/gcw_1yYJM2VV/X11PRO-Console/raw/screenshots/x11pro-dpi-polling-rate.png?ref=v1.0.0)

### 鼠标侧键映射

从「按键绑定」给中键和两个侧键选快捷键或宏。比如把两个侧键设成复制、粘贴。也可以给不同程序保存各自的方案，再用前台应用自动切换。要临时停用映射，在 Windows 托盘里暂停即可。

### 鼠标宏编辑器

从「宏工作台」录制键鼠动作，或在高级时间轴里逐步调整按键、点击和等待时长。在测试区试跑后，再把宏绑定到想用的按键。首次启动有「复制」和「粘贴」两个办公示例，也可以预览和导入自己的兼容 DAT 文件。 [常见问题](docs/faq.md)

### 本地方案管理

在「配置管理」给不同用途保存方案，通过 XML 导出备份。安装版和便携版的配置均保存在 `%LOCALAPPDATA%\X11PRO`。准备导入 XML 前，先备份当前方案和宏库。

![实际运行的配置管理界面，显示本地备份、应用关联和诊断入口](https://api.gitcode.com/api/v5/repos/gcw_1yYJM2VV/X11PRO-Console/raw/screenshots/x11pro-profile-management.png?ref=v1.0.0)

## 第一次打开

1. 下载并校验文件。运行安装器，或完整解压便携版后启动 `X11PRO.exe`。
2. 插入 2.4G 接收器并唤醒鼠标。打开设备总览确认连接，再去「性能设置」查看当前档位。
3. 在「按键绑定」设置自己常用的快捷操作。宏和键位映射由 Windows 上运行的 X11PRO Console 执行。

如果你在找蛙蛇鼠标驱动，X11PRO Console 可以作为非官方的 X11PRO 桌面驱动工具用于日常配置。设备参数读写已用蛙蛇 K-Snake X11PRO 的 2.4G 接收器验证。有线、蓝牙和其他固件批次的验证范围见兼容性说明。 [兼容性](docs/compatibility.md) · [蛙蛇原厂网页配置工具](https://x1a11.yjx2012.com/)

| Windows 安装向导 | 白色主题 | 石墨绿主题 |
| --- | --- | --- |
| ![Windows x64 安装向导](https://api.gitcode.com/api/v5/repos/gcw_1yYJM2VV/X11PRO-Console/raw/screenshots/x11pro-windows-installer.png?ref=v1.0.0) | ![软件白色主题的真实窗口](https://api.gitcode.com/api/v5/repos/gcw_1yYJM2VV/X11PRO-Console/raw/screenshots/x11pro-light-theme.png?ref=v1.0.0) | ![软件石墨绿主题的真实窗口](https://api.gitcode.com/api/v5/repos/gcw_1yYJM2VV/X11PRO-Console/raw/screenshots/x11pro-graphite-theme.png?ref=v1.0.0) |

## 源码与反馈

本仓库是 X11PRO Console 的国内开源分发渠道，源码来自 GitHub 的 v1.0.0 标签，对应提交 `0dec8ff4fc0b10a648aee6f6d97d7e0c7fe10725`。GitHub 主仓库统一接收开发贡献、问题反馈和后续版本。项目代码采用 MIT 许可证，第三方版权声明随源码保留。 [GitHub 主仓库](https://github.com/chenhao2341/X11PRO-Console) · [源码构建](docs/build.md) · [许可](LICENSE) · [第三方声明](THIRD-PARTY-NOTICES.md) · [提交反馈](https://github.com/chenhao2341/X11PRO-Console/issues)
