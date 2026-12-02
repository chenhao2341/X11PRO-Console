<img src="assets/brand/png/x11pro-128.png" alt="X11PRO Console 白底黑蛇标志" width="72" height="72">

# X11PRO Console

**在一个 Windows 窗口里，调蛙蛇 X11PRO 的 DPI 和回报率、改侧键、编辑宏。** X11PRO Console 是我做的一个非官方开源桌面配置工具。装好运行环境后，平时离线也能用。

**v1.1.0 · Windows x64**

[下载安装版](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.1.0/X11PRO-Console-v1.1.0-Setup-x64.exe) · [下载便携版](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.1.0/X11PRO-Console-v1.1.0-Portable-x64.zip) · [SHA-256](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.1.0/SHA256SUMS.txt) · [国内下载 · GitCode](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.1.0) · [更新说明](docs/release-v1.1.0.md) · [English](README.en.md)

![蛙蛇 X11PRO Windows 桌面配置软件 v1.1.0 的曜石黑首页，橙色鼠标旁显示连接、电量、DPI 和回报率](screenshots/ui-round-2/home-dark.png)

## v1.1.0 改了什么

第一版发布后，我自己又用了一段时间。现在从首页就能看清连接状态、电量、DPI 和回报率，也能直接找到正在生效的方案和按键分配。

黑、白、橙三种外壳配色选一次就会记住，首页和按键绑定页会一起切换。按键页可以在俯视图里点中键或侧键，也可以切到「产品图」看完整机身。放大后能拖着看、用方向键平移，再点「复位」回到原始大小。

我也整理了三套主题的控件，修了浅色主题下的产品图和设备刷新时顶部导航抖动的问题。Windows 托盘换成了与软件主题一致的原生菜单，可以直接打开控制台、暂停映射或退出。 [界面改动与图库](docs/frontend-visual-round-2.md)

## 平时怎么用

- **DPI 设置和回报率设置。** 接上 2.4G 接收器，在「性能设置」调整档位，应用后查看鼠标回读的值。前景采样可以观察 Windows 实际收到的移动报告。 [性能设置截图](screenshots/ui-round-2/performance.png)
- **鼠标按键映射。** 给中键和两个侧键分配快捷键或宏。我平时会把复制、粘贴放到侧键上，也可以按前台应用切换方案。 [按键绑定截图](screenshots/ui-round-2/bindings-dark.png) · [配置管理截图](screenshots/ui-round-2/profiles.png)
- **鼠标宏编辑器。** 在宏工作台录制或逐步编辑键鼠动作，用高级时间轴调整等待时长，确认能跑再绑定。自带「复制」「粘贴」示例，也可预览和导入兼容的 DAT 文件。 [宏导入步骤](docs/faq.md)

## 运行截图

以下界面使用演示配置。黑、白、橙对照图采用软件内的产品图素材。

| 白色主题首页 | 石墨绿主题首页 |
| --- | --- |
| ![X11PRO Console 白色主题首页和白色鼠标产品图](screenshots/ui-round-2/home-light.png) | ![X11PRO Console 石墨绿主题首页和黑色鼠标产品图](screenshots/ui-round-2/home-graphite.png) |

| 黑、白、橙三种外壳 | 按键热区 | 放大查看产品图 |
| --- | --- | --- |
| ![蛙蛇 X11PRO 黑色、白色、橙色外壳产品图对照](screenshots/ui-round-2/product-colors.png) | ![蛙蛇 X11PRO 鼠标按键映射和设备热区](screenshots/ui-round-2/bindings-dark.png) | ![X11PRO Console 在按键绑定页放大查看橙色机身](screenshots/ui-round-2/product-detail.png) |

| 宏工作台 | 高级时间轴 |
| --- | --- |
| ![X11PRO 鼠标宏编辑器的快速编辑界面](screenshots/ui-round-2/macro-studio.png) | ![X11PRO 宏高级时间轴中的按键动作和等待时长](screenshots/ui-round-2/macro-timeline.png) |

| 性能设置 | 配置管理 |
| --- | --- |
| ![X11PRO DPI 设置、回报率设置和报告采样](screenshots/ui-round-2/performance.png) | ![X11PRO 应用关联、配置方案和 XML 备份](screenshots/ui-round-2/profiles.png) |

![X11PRO Console Windows 原生系统托盘菜单](screenshots/ui-round-2/tray-menu.png)

## 第一次打开

1. 运行安装器，或完整解压便携版后双击 `X11PRO.exe`。
2. 用 2.4G 接收器连接并唤醒鼠标，在设备总览看连接状态，再去「性能设置」确认当前档位。
3. 在「按键绑定」选一个常用的快捷键，或去「宏工作台」试一下自带的示例。

适用系统为 Windows 10 22H2 或 Windows 11 x64，需要 .NET Framework 4.8+ 和 WebView2 Evergreen Runtime。程序和安装器均未签名。安装版和便携版都从本机读取原有配置，也可以在「配置管理」导出 XML 备份。 [安装与校验说明](docs/install.md)

## 我的鼠标能用吗？

设备参数读写和回读主要在 **蛙蛇 K-Snake X11PRO 的 2.4G 接收器**上实测。有线、蓝牙和其他固件批次仍需更多验证。宏与按键映射由 Windows 程序运行。攻击鲨 Attack Shark X11 属于另一款设备。 [兼容性与已知限制](docs/compatibility.md)

如果你在找**蛙蛇 X11PRO 驱动**，上方提供蛙蛇鼠标驱动下载入口。这是我日常用的 Windows 桌面配置软件，原厂也有自己的网页配置工具。 [原厂网页工具](https://x1a11.yjx2012.com/) · [常见问题](docs/faq.md)

## 源码与反馈

GitHub 是主仓库，GitCode 提供国内下载。项目代码采用 MIT 许可。遇到问题，欢迎附上 Windows 版本、连接方式、固件和复现步骤。 [构建指南](docs/build.md) · [第三方声明](THIRD-PARTY-NOTICES.md) · [GitHub 反馈](https://github.com/chenhao2341/X11PRO-Console/issues) · [历史版本](https://github.com/chenhao2341/X11PRO-Console/releases)
