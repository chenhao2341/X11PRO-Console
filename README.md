<img src="assets/brand/png/x11pro-128.png" alt="X11PRO Console 白底黑蛇标志" width="72" height="72">

# X11PRO Console

**在一个 Windows 窗口里，调蛙蛇 X11PRO 的 DPI 和回报率、改侧键、编辑宏。** X11PRO Console 是我做的非官方开源桌面配置工具，装好运行环境后可以离线使用。

[项目官网](https://chenhao2341.github.io/X11PRO-Console/) · [下载中心](https://chenhao2341.github.io/X11PRO-Console/download/) · [使用指南和常见问题](https://chenhao2341.github.io/X11PRO-Console/guides/)

**v1.5.6 · Windows x64**

[下载安装版](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.5.6/X11PRO-Console-v1.5.6-Setup-x64.exe) · [下载便携版](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.5.6/X11PRO-Console-v1.5.6-Portable-x64.zip) · [SHA-256](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.5.6/SHA256SUMS.txt) · [国内下载 · GitCode](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases) · [更新说明](docs/release-v1.5.6.md) · [English](README.en.md)

v1.5.6 新增硬件实验室、蓝牙连接诊断、宏包分组与批量撤回。实测样机需使用 2.4G 接收器读取电量、DPI 和设定回报率。

![蛙蛇 X11PRO 鼠标软件 v1.4.0 首页，橙色实物图和设备读回的 DPI、回报率与电量](screenshots/v1.4.0/home-dark.png)

## v1.4.0 改了什么

这次把平时最常打开的几页重新理了一遍。首页的鼠标实物图可以直接切换斜视和俯视，滚轮、侧键等细节可以打开后放大看。窗口缩窄时，各工作区的名字也还在。主题、外壳配色和减少动效都能在「软件偏好」里调整。

调 DPI 时，当前生效的值和改完待应用的值分开显示。滑块可以用方向键按 100 DPI 调整。识别实体键时，热区和按键列表会同步提示。宏步骤比较多时，可以按动作或参数查找，诊断里的长消息也可以展开、单条复制。

## 运行截图

以下界面使用演示配置。

| 白色主题 | 石墨绿主题 |
| --- | --- |
| ![X11PRO Console 白色主题设备总览](screenshots/v1.4.0/home-light.png) | ![X11PRO Console 石墨绿主题设备总览](screenshots/v1.4.0/home-graphite.png) |

![蛙蛇 X11PRO 黑色、白色、橙色外壳实物图](screenshots/v1.4.0/product-colors.png)

| 鼠标按键绑定 | 实物细节查看 |
| --- | --- |
| ![蛙蛇 X11PRO 设备热区与侧键配置](screenshots/v1.4.0/bindings.png) | ![X11PRO Console 放大查看滚轮与外壳](screenshots/v1.4.0/product-detail.png) |

| 宏动作查找 | 高级时间轴 |
| --- | --- |
| ![X11PRO 鼠标宏编辑器的动作查找](screenshots/v1.4.0/macro-studio.png) | ![X11PRO 宏高级时间轴和动作属性](screenshots/v1.4.0/macro-timeline.png) |

| DPI 与回报率设置 | 配置管理 |
| --- | --- |
| ![X11PRO 六档 DPI 设置与设备回报率读回](screenshots/v1.4.0/performance.png) | ![X11PRO 应用关联、配置方案和 XML 备份](screenshots/v1.4.0/profiles.png) |

[实物动效](screenshots/v1.4.0/product-motion.gif) · [俯视图](screenshots/v1.4.0/product-top.png) · [软件偏好](screenshots/v1.4.0/preferences.png) · [运行诊断](screenshots/v1.4.0/diagnostics.png)

## 第一次打开

1. 运行安装器，或完整解压便携版后双击 `X11PRO.exe`。
2. 接上 2.4G 接收器并唤醒鼠标，在设备总览查看连接状态，再去「性能设置」看当前 DPI 与设备设定回报率。
3. 在「按键绑定」选一个常用快捷键，或到「宏工作台」试一下自带的复制与粘贴示例。用 Ctrl+K 可以查找页面和常用操作。

安装目标为 Windows 10 22H2 或 Windows 11 x64，需要 .NET Framework 4.8+ 和 WebView2 Evergreen Runtime。程序和安装器均未签名，两个版本共用本机配置。可以在「配置管理」导出 XML 备份。 [安装与校验说明](docs/install.md)

## 我的鼠标能用吗？

设备参数读写主要在 **蛙蛇 K-Snake X11PRO 的 2.4G 接收器**上实测。有线、蓝牙与其他固件批次仍需更多验证。攻击鲨 Attack Shark X11 属于另一款产品。 [兼容性与已知限制](docs/compatibility.md)

如果你在找**蛙蛇 X11PRO 驱动**，上方提供 Windows 配置软件下载。需要使用原厂在线工具，也可以直接打开蛙蛇自己的网页。 [原厂网页工具](https://x1a11.yjx2012.com/) · [常见问题](docs/faq.md)

## 源码与反馈

GitHub 是主仓库，GitCode 提供国内下载。项目代码采用 MIT 许可。遇到问题，欢迎附上 Windows 版本、连接方式和复现步骤。 [构建指南](docs/build.md) · [第三方声明](THIRD-PARTY-NOTICES.md) · [GitHub 反馈](https://github.com/chenhao2341/X11PRO-Console/issues) · [历史版本](https://github.com/chenhao2341/X11PRO-Console/releases)
