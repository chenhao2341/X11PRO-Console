# 手动检查软件更新

打开「软件偏好」，在「软件更新」中点「检查更新」。窗底显示当前运行的程序版本。结果给出发行平台和正式版标签，并区分可更新、版本一致、本机版本较高及查询失败。点版本下方的「更新说明」可展开正文。「GitHub 发行页」和「GitCode 发行页」会在系统默认浏览器中打开，两个入口在检查失败时也能使用。[GitHub 正式发行页](https://github.com/chenhao2341/X11PRO-Console/releases) · [GitCode 国内发行页](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases)

## 版本来源

| 查询顺序 | 正式版判定 | 界面行为 |
| --- | --- | --- |
| GitHub 主仓库 | 读取 `/releases/latest`，要求 `draft=false`、`prerelease=false` 和有效正式版标签 | 成功即返回，用当前 EXE 的版本号比较 |
| GitCode 国内镜像 | 主站查询失败时读取 `/releases/latest?type=latest`，要求 `release_status=latest`、`prerelease=false` 和有效正式版标签。若包含草稿字段，必须为 `false` | 显示镜像版本及主站失败原因。镜像同步可能延后 |

两个地址均固定在桌面宿主中，使用匿名 HTTPS GET。GitHub 支持匿名读取公开发行记录，也会按出口 IP 限流。GitCode 文档列有个人访问令牌参数，2026 年 12 月本机对该项目的匿名请求实际返回 HTTP 200。镜像若改为要求身份验证，界面会显示 HTTP 状态，仍可手动打开发行页面。[GitHub 最新发行接口](https://docs.github.com/en/rest/releases/releases#get-the-latest-release) · [GitHub 限流说明](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api) · [GitCode 最新发行接口](https://docs.gitcode.com/docs/apis/get-api-v-5-repos-owner-repo-releases-latest/)

只按发布方标为最新正式版的记录比较。允许项目标签带 `v` 或 `V` 前缀，按 SemVer 2.0.0 比较数字版本和预发行标识，忽略构建元数据。例如，`1.10.0` 高于 `1.9.9`，`1.5.0-rc.2` 可更新至 `1.5.0`。即使接口把 `1.6.0-beta.1` 标为正式版，服务仍会排除此标签。[SemVer 2.0.0](https://semver.org/spec/v2.0.0.html)

## 网络和更新范围

单次点击最多依次请求两个接口，各设 6 秒超时，并合并同时进行的检查。程序启动、打开偏好、使用宏、休眠或进入托盘均不会触发版本查询。服务独立于设备通信与配置存储，只发送固定产品名、公开仓库路径和 API 请求头。它不发送本机版本、设备编号、宏、配置或诊断日志。服务端能看到正常 HTTPS 连接的出口 IP。检查结果只保存在当次界面会话中。

桌面宿主使用系统 .NET Framework 的 `System.Net.Http`。由于项目直接使用 `csc` 构建，已在本机验证该宿主形式的默认安全协议包含旧版 TLS。检查器只在自己的 HTTP 处理器上指定 TLS 1.2，沿用 Windows 的证书验证，无需修改系统安全策略或进程全局 TLS 配置。请求拒绝重定向，单项响应最多 256 KiB，正文最多显示 6,000 个 UTF-16 代码单元及截断提示。React 以纯文本呈现说明，只有两个固定发行页可作为浏览器打开目标。[Microsoft .NET Framework TLS 指南](https://learn.microsoft.com/en-us/dotnet/framework/network-programming/tls)

公开 V1.4.1 的程序和安装包未签名。当前检查器只处理发行元数据，不下载附件、不运行安装包。下载后可用 `Get-FileHash -Algorithm SHA256` 和对应平台的清单核对文件完整性。同一平台提供的哈希无法独立认证发布者。可信发布者身份、证书链与签名状态须通过 Authenticode 单独核验。[项目安装与校验说明](install.md) · [Microsoft 文件哈希](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.utility/get-filehash) · [Microsoft Authenticode](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/authenticode)

安装版由用户从发行页选择对应的 Windows x64 安装包，在完成草稿保存并从托盘退出后运行。便携版应完整解压到单独目录，确认完整后再替换旧程序。若安装或替换中断，先恢复完整的上一版程序目录。个人数据继续由 `%LOCALAPPDATA%\X11PRO` 载入。项目发起者的日常交付按仓库规则先归档旧程序，再核对固定目录、唯一快捷方式和启动路径。

## 工程验证

在 Windows 仓库根目录运行离线回归。可选的实时测试会从指定 EXE 读取产品版本，通过与桌面应用相同的 .NET 服务读取官方元数据。两种测试均不会打开浏览器或启动被检验的 EXE。

```powershell
.\scripts\Test-Updates.ps1
.\scripts\Test-Updates.ps1 -Live -AppPath '.\dist\app\X11PRO.exe'
```

2026-12-06 的本机离线回归通过 249 项断言，覆盖版本顺序、草稿和预发行标志、损坏与超大发行记录、超时、断网、限流、镜像回退、并发检查和固定页面白名单。网络受限时，两个源都失败，结果为 `unavailable`。在普通网络中，从真实 EXE 读取的版本为 `1.4.1`，GitHub 返回 HTTP 403 且剩余配额为 0，GitCode 匿名返回 `v1.4.1`，界面数据状态为 `current`，正文长度为 977 个 UTF-16 代码单元，耗时 1,595 毫秒。当次主站请求受到限流，GitHub 返回 HTTP 200 时的处理由离线 HTTP 测试覆盖。

研究时核对了 Microsoft PowerToys v0.95.0 的手动入口 `CheckForUpdatesCallback`。它单独处理查询失败，再按设置决定后续下载。项目持续维护，参考提交为 `fd2a3915ef76465434fcba1351a6448a6990476f`，许可为 MIT。此处借鉴了手动触发及错误状态的划分，联网和界面逻辑使用本项目的宿主、桥接与 React 组件独立实现。[PowerToys 更新源码](https://github.com/microsoft/PowerToys/blob/fd2a3915ef76465434fcba1351a6448a6990476f/src/runner/UpdateUtils.cpp#L261-L288) · [版本记录](https://github.com/microsoft/PowerToys/releases/tag/v0.95.0) · [MIT 许可](https://github.com/microsoft/PowerToys/blob/fd2a3915ef76465434fcba1351a6448a6990476f/LICENSE)
