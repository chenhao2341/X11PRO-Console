# Windows 构建与可信签名

## 当前能够运行的流程

Windows Actions 用经过固定的第三方 Action 提交、Node 24.18.0、npm 锁文件、WebView2 SDK 校验值和 Inno Setup 7.1.1 构建。编译器来自 Windows runner，运行记录保留 runner 镜像版本。构建产物包含实际 Git 提交和逐文件 SHA-256。当前证明的是构建来源及文件一致性。编译器、时间戳和归档元数据会影响不同运行的文件哈希。 [工作流](../.github/workflows/windows.yml) · [Inno Setup 文件验证](https://jrsoftware.org/inno-setup/downloads/verify)

无密钥作业编译 EXE，运行前端和 C# 回归，生成安装版与便携版。Windows 测试机执行安装和卸载，核对安装后的文件与便携包，并验证可从 Inno 生成独立的待签卸载程序。分支构建产物和测试资料保存在 Actions 里。发布人员可用 `scripts/Test-Authenticode.ps1` 读取现有签名与发布者。

## 获批后启用 SignPath

1. 项目所有者确认第三方资源授权、游戏宏披露、项目角色和多因素认证，提交正式申请。签名审批和证书授权由项目所有者操作。 [申请入口](https://signpath.org/apply) · [审核条件](https://signpath.org/terms)
2. 按获批配置链接 GitHub.com Trusted Build System 和官方 GitHub App，启用来源核验、受保护的发行标签和人工审批。与 SignPath 核实该项目的标签触发可用于来源核验。在生产策略中使用 SHA-256 Authenticode 和可信 RFC 3161 时间戳。每个提交的软件包签名请求都由人确认，包含主程序及卸载程序的第一批和安装器的第二批。 [GitHub 接入](https://docs.signpath.io/trusted-build-systems/github) · [来源核验](https://docs.signpath.io/origin-verification/)
3. 导入并验证 `windows-payload` 和 `windows-setup` 两份文件配置。使用该 GitHub 构建产出的样本核实元数据。Inno Setup 生成的卸载文件版本资源会带结尾空格，本机核验按 Windows 显示信息去掉结尾空格后做精确比较。应在服务方样本校验中核实其解析方式，保留对产品名和版本的约束。确认 Inno 生成的卸载程序属于获批范围。 [主程序与卸载器配置](signpath/windows-payload.xml) · [安装器配置](signpath/windows-setup.xml) · [Inno 签名卸载器](https://jrsoftware.org/inno-setup/documentation/topic_setup_signeduninstaller.htm)
4. 将 SignPath 的 API 提交权限放在 GitHub 环境 `windows-production-signing` 的 `SIGNPATH_API_TOKEN`，由项目所有者管理。设置 `SIGNPATH_ORGANIZATION_ID`、`SIGNPATH_PROJECT_SLUG`、`SIGNPATH_RELEASE_POLICY_SLUG` 和证书中核实的 `SIGNPATH_EXPECTED_PUBLISHER`。环境限制到负责发行的标签，并按适用情况配置人工审批。先核验，最后设置仓库变量 `WINDOWS_SIGNING_ENABLED=true`。工作流只在新版本标签推送时提交签名。

## 可交付的签名版本

| 顺序 | 验收 |
| --- | --- |
| 冻结新版本 | GitHub 标签与程序产品版本一致，使用尚未发行的独立版本。 |
| 编译与签名 | 验证同一运行的构建来源。签 X11PRO.exe 与项目安装器生成的卸载器文件。保留原始 Microsoft DLL。 |
| 打包与安装器签名 | 用已签卸载器缓存生成 Inno 安装包。便携包包含同一个已签 X11PRO.exe。 |
| 验签与校验 | 用 Windows Authenticode 和 `signtool verify /pa /all /tw /v` 检查安装器、实际安装后的 EXE 和卸载程序及便携 EXE。检查发布者、产品版本与时间戳，并对比安装版与便携版文件。然后生成 SHA-256 清单和 GitHub 构建证明。 |
| 双平台发布 | 从同一 Actions 运行取出安装版、便携版与清单，在用户批准发行后把这三份原件上传两站。核对两站的文件名、大小与 SHA-256。核验下载另行计数。 |

v1.4.1 的安装包、便携包和已有校验记录继续供历史版本验证。新的签名版本保留各次 SignPath 审批、签名请求、Windows 验签和 Actions 构建的编号。使用 GitHub CLI 可对下载到本地的签名发行包执行来源验证。

```powershell
$version = '1.4.2' # Replace with the published signed version.
gh attestation verify ".\X11PRO-Console-v$version-Setup-x64.exe" --repo chenhao2341/X11PRO-Console
```

[GitHub 制品证明使用说明](https://docs.github.com/en/actions/security-for-github-actions/using-artifact-attestations/using-artifact-attestations-to-establish-provenance-for-builds)
