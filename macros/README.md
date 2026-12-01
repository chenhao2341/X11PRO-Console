# X11PRO 宏资源包

[下载 X11PRO-Macro-Pack-v1.0.zip](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/X11PRO-Macro-Pack-v1.0.zip)

宏包单独下载。你可以按游戏或用途挑选宏，再手动导入、试跑或绑定。使用游戏相关宏时请遵守对应游戏和平台的规则。

| 文件 | 适合怎么用 |
| --- | --- |
| [X11PRO 宏（DAT）](dat/) | 在现有宏库中逐条添加。文件名和内容沿用原件，相同文件只保留一份。 |
| [X11PRO 宏（XML）](x11pro/) | 把一个宏组作为完整配置载入。 |
| [实际配置](x11pro/实际配置/X11PRO-Console-实际配置.xml) | 项目作者公开分享的实际方案与宏，供直接载入或参考。 |
| [文件清单](CATALOG.tsv) | 各文件的 SHA-256 和可导入记录数。 |

## 导入 DAT 宏

1. 在「宏工作台」打开「筛选与导入」，点击「导入 DAT 宏」。
2. 从 `dat/` 选择一个或多个 `.dat` 文件。
3. 在预览中勾选需要的记录，再导入到「X11PRO 宏」分类。

支持普通按键、鼠标点击、相对移动和等待。依赖原设备 DPI 设置或附加记录的动作会显示为不兼容。可以先用「复制」和「粘贴」熟悉试跑和停止。

## 载入 XML 配置

在「配置管理」先导出自己的配置，再导入 `x11pro/` 中的一份 XML。**导入会替换当前方案和宏库**。同名但动作不同的宏保存在不同的 XML 里。

原始文件与实际配置均由提供者确认可随本项目分享。各文件的原有权利仍归其所有者。项目软件代码采用 MIT 许可。

## English

The optional X11PRO Macro Pack includes original DAT files, XML macro groups, and a copy of the maintainer’s real configuration.

In Macro Studio, open **Filter and Import**, choose **Import DAT Macros**, and select the entries to add to your library. To load XML, open Profiles and back up your current settings first. Loading XML replaces profiles and macros. Check the rules of the relevant game or platform before use.

