# X11PRO Console 产品网站

网站由 Astro 静态生成，经 GitHub Actions 独立部署到 GitHub Pages。中文为默认语言，英文在 `/en/`。应用的构建、签名和发行流程在程序仓库原位置维护。

- [中文官网](https://chenhao2341.github.io/X11PRO-Console/)
- [English](https://chenhao2341.github.io/X11PRO-Console/en/)
- [Sitemap](https://chenhao2341.github.io/X11PRO-Console/sitemap.xml)

## 本地构建

使用 Node.js 24 或更新版本，在 `website/` 运行：

```text
npm ci
npm run build
npm run check
npm run preview
```

按终端给出的 `/X11PRO-Console/` 路径访问预览。构建校验覆盖所有已生成页面的标题、描述、页面语言、Canonical、hreflang、站点地图、JSON-LD、静态资源、相对链接和下载入口。

## 发布软件后更新网站

1. 确认 GitHub 和 GitCode 都已公开发布相同版本的安装版、便携版和 SHA-256 清单。核对发行标签、GitHub 发布时间、文件大小、SHA-256 和签名状态。
2. 更新 `src/data/release.json`、`src/components/Download.astro` 中对应签名状态的说明（如有变化），以及更新日志中的历史条目。功能改变时一起更新中英文指南、首页和截图的采集版本说明。
3. 运行 `npm run release:check`。脚本只读取发行 API 元数据。GitHub 匿名接口限流时可在本机为该进程设置 `X11PRO_WEBSITE_GITHUB_TOKEN`，脚本只把它传给 GitHub API。GitHub Actions 使用默认令牌。
4. 运行本地构建与校验，确认手机和桌面预览，再提交到主仓库。主分支网站文件变更触发 `X11PRO Console website` 工作流，也可从 Actions 手动运行。软件公开发行事件单独核对网站发行清单，发现不同步时该检查会报错，网站仍保留上一次发布。
5. 检查公开站点及两份仓库 README 的当前版本信息。更新主仓库 README 或同步 GitCode 时保留各平台已有下载链接。为新教程保留原路径或安排迁移。

## 页面和抓取

正文、导航、下载、教程和常见问题已在构建时生成 HTML。颜色切换可用 CSS 操作，功能工作区在脚本载入后增强为标签导航。页面 URL、Canonicals、资源和 Sitemap 统一使用生产项目路径 `/X11PRO-Console/`。Sitemap 为 20 个页面提供双向语言映射。结构化数据用于标注项目、开发者、页面与导航路径。

`robots.txt` 的生效位置是 `https://chenhao2341.github.io/robots.txt`。项目站无需放置子路径 robots 文件。可在各搜索平台提交项目 Sitemap；网站的 IndexNow 校验文件位于项目目录，供该子路径内的页面提交使用。提交通知与收录由搜索平台分别处理。

## 素材与组件许可

- Astro 使用 MIT 许可证。图标由 Lucide 提供。 [Astro](https://github.com/withastro/astro/blob/main/LICENSE) · [Lucide](https://github.com/lucide-icons/lucide/blob/main/LICENSE)
- Inter Variable 和 IBM Plex Mono 采用 SIL OFL 1.1，与桌面端使用的拉丁字符字体一致。中文使用系统字体。授权文本随字体保存在 `public/fonts/`。
- 项目标志和产品图沿用桌面程序现有资产。功能演示画面来自 v1.4.0 的发布截图，相关界面沿用至 v1.4.1。托盘截图来自 v1.1.0，菜单代码在 v1.4.1 相同。官网社交卡由浏览器渲染后采集。 [素材声明](../licenses/product-images-NOTICE.txt) · [桌面程序第三方声明](../THIRD-PARTY-NOTICES.md)
