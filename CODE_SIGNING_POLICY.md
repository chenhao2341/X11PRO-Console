# Code signing policy · 代码签名政策

**申请前草案，2026 年 12 月 6 日。** X11PRO Console 尚未获批 SignPath Foundation 签名服务。v1.4.1 的 X11PRO.exe、安装器和卸载器没有项目发布者签名。随包的 WebView2 SDK 组件保留微软的 Authenticode 签名和许可。 [隐私政策](PRIVACY.md) · [公开发行页](https://github.com/chenhao2341/X11PRO-Console/releases)

## 项目与角色

X11PRO Console 是蛙蛇 K-Snake X11PRO 的非官方 Windows 配置工具。它通过本机 HID 读写 DPI 和回报率，可根据应用切换配置，支持鼠标按键重映射、DAT 和 XML 导入、条件触发与重复播放。用户配置的宏可以模拟键盘、鼠标点击和相对移动。历史版本有面向游戏的单独宏包。申请时会披露这些功能和历史发行。 [使用与功能](README.md) · [历史发行](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.0.0)

GitHub 项目所有者 `chenhao2341` 维护公开源码。拟由维护者担任提交者和代码评审者，由有明确授权的人员批准每笔正式签名请求。正式启用前会确认角色名单，并核对相关人员的 GitHub 和 SignPath 多因素认证。外部贡献进入正式版本前应经过维护者评审，范围包括源码、依赖、构建脚本和工作流。 [维护者](https://github.com/chenhao2341) · [SignPath Foundation 条款](https://signpath.org/terms)

## 签名与分发

从经过审核且与版本号一致的 GitHub 标签触发构建。签名范围拟为项目生成的 X11PRO.exe、安装器和该安装器生成的卸载程序。微软 DLL 等第三方二进制保持原始字节。CI 记录源码修订和构建产物哈希，正式包需验证发布者、时间戳与信任链。安装版与便携版从同一构建生成，GitHub 与 GitCode 上传同一套文件及 SHA-256 清单。 [Windows 签名流程](docs/windows-signing.md)

若最终采用 SignPath Foundation，证书中的发布者为 **SignPath Foundation**，私钥由服务方管理。项目首页及新版下载页将在获批且实际签名成功后注明服务和证书来源。届时以证书主题和验签结果为准。 [SignPath Foundation 项目规则](https://signpath.org/terms)

## English

This is a draft for a future application. The v1.4.1 project executables are unsigned. The included Microsoft WebView2 SDK files retain their original signatures. X11PRO Console is an unofficial mouse utility that reads and writes local device settings, can switch profiles by application, and can replay user-configured keyboard and mouse input. Earlier releases offered a separate collection of game macros.

The repository maintainer reviews release source and CI configuration. Once a signing service is approved, authorized approvers review every production signing request. The build is tied to a reviewed version tag and the final release files are checked for publisher, timestamp and chain validity. Both distribution sites receive the same files. [Privacy policy](PRIVACY.md) · [Windows signing process](docs/windows-signing.md)
