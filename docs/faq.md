# 常见问题 / FAQ

## 蛙蛇 X11PRO 驱动在哪里下载？

GitCode 的 v1.0.0 发行页提供 Windows 安装版和便携版。装好运行环境后，日常配置可以离线进行。 [GitCode 下载](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.0.0) · [安装及校验步骤](install.md) · [GitHub 原始发行版](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.0.0) · [蛙蛇原厂网页工具](https://x1a11.yjx2012.com/)

## 如何设置 X11PRO 的 DPI 和回报率？

优先用 2.4G 接收器唤醒并连接鼠标。打开「性能设置」，选择 DPI 档位或回报率，再根据页面提示应用，查看设备回读。前景采样反映 Windows 收到的移动报告，读数受系统和移动方式影响。

## 怎么改鼠标侧键？

打开「按键绑定」，选择前进或后退侧键，然后挑一个快捷键或一个宏。也可为不同程序建立配置方案。Windows 通知区域的 X11PRO Console 图标可以暂停或恢复映射。

## 可以在别的电脑上用同一套配置吗？

从「配置管理」导出 XML，复制到另一台电脑后导入。导入会替换当前配置和宏库，记得先备份。应用关联引用的程序路径可能需要在新电脑上重新选择。

## 怎么导入 X11PRO 鼠标宏文件？

在「宏工作台」打开「筛选与导入」，点击「导入 DAT 宏」。选择 `.dat` 后，可从预览勾选要加入宏库的记录。XML 配置通过「配置管理」导入。导入 XML 会载入该文件中的方案与宏库，建议先导出一份备份。

## English

- **Where can I get X11PRO mouse software?** Open this repository's Releases page and select v1.0.0. See [Install and verify](install.md) for download and checksum instructions. The [K-Snake web configurator](https://x1a11.yjx2012.com/) is maintained separately by the manufacturer.
- **How do I configure DPI, polling, or side buttons?** Start with the 2.4 GHz receiver. Use Performance for DPI and polling. Use Button Mapping for a shortcut or macro, and pause mappings from the notification area.
- **How do I import an X11PRO macro?** In Macro Studio, open **Filter and Import**, then use **Import DAT Macros** to preview a `.dat` file and select entries. To load an XML profile, use Profiles. Export a backup before importing an XML profile.
