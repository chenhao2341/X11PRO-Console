# X11PRO 宏资源包

**想先从现成的宏开始？** 这里可以按游戏找资源，挑需要的条目导入，再到 X11PRO Console 的宏工作台改动作、调等待、试跑。宏包随 v1.0.0 单独提供，用户自行选择要导入和绑定的内容。

[下载完整 X11PRO 宏包](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/X11PRO-Macro-Pack-v1.0.zip) · [查看文件和校验值](CATALOG.tsv)

## 优先选哪种文件

| 你想做什么 | 下载与导入方式 |
| --- | --- |
| 在已有宏库里加几条 | 从 [X11PRO 宏（原始 DAT）](dat/) 挑文件，在宏工作台预览并勾选。共 49 份原始文件。 |
| 载入一个整理好的宏组 | 从 [X11PRO 宏（XML）](x11pro/) 选一份配置。18 份宏组共收录 288 条宏。 |
| 参考作者实际如何整理宏 | 导入 [实际配置副本](x11pro/实际配置/X11PRO-Console-实际配置.xml)。其中包含 13 条宏，适合用来浏览和编辑。 |

## 按游戏找资源

| 游戏或用途 / Game | 原始 DAT 文件 | XML 宏条目 |
| --- | ---: | ---: |
| 穿越火线 / CrossFire | [5 份](dat/CF/) | [57 条](x11pro/CF/) |
| CS:GO | [6 份](dat/CSGO/) | [24 条](x11pro/CSGO/) |
| 英雄联盟 / League of Legends | [6 份](dat/LOL/) | [42 条](x11pro/LOL/) |
| PUBG | [14 份](dat/PUBG/) | [74 条](x11pro/PUBG/) |
| 和平精英 / Game for Peace | [3 份](dat/和平精英/) | [10 条](x11pro/和平精英/) |
| 黑神话：悟空 / Black Myth: Wukong | [2 份](dat/黑神话悟空/) | [12 条](x11pro/黑神话悟空/) |
| 永劫无间 / NARAKA: BLADEPOINT | [6 份](dat/永劫无间/) | [44 条](x11pro/永劫无间/) |
| 逆战 / Ni Zhan | [2 份](dat/逆战/) | [11 条](x11pro/逆战/) |
| 其他 / Other | [5 份](dat/其他/) | [14 条](x11pro/其他/) |

分类沿用资源原有的游戏和用途，使用时请遵守对应游戏和平台的规则。

## 导入和试跑

1. **DAT**。在「宏工作台」展开「筛选与导入」，点击「导入 DAT 宏」。选中一个或多个文件，预览后勾选要加入的宏。程序会标记格式不兼容的条目。
2. **XML**。先在「配置管理」导出自己的配置，再导入想用的 XML。**导入 XML 会替换当前方案和宏库**。
3. 回到宏工作台，挑选一条宏，在快速编辑或高级时间轴检查动作和等待时长。先试跑，合适再去「按键绑定」选择中键或侧键。

DAT 保留了原始文件名与内容。支持编辑的动作包括按键、鼠标点击、相对移动和等待。依赖原设备 DPI 操作或附加记录的条目可能无法导入。同名且动作不同的宏分在不同 XML 中。文件的原有权利归其所有者，项目软件代码采用 MIT 许可。

## English

The optional X11PRO Macro Pack contains 49 original DAT files, 288 macros in 18 XML groups, and a copy of the maintainer’s real configuration with 13 macros. The table above links to the folders by game.

Open **Filter and Import → Import DAT Macros** in Macro Studio to preview and add selected entries to your library. To load an XML group, export your current configuration from **Profiles** first. XML import replaces your current profiles and macro library. Use the test area before assigning a macro to a button, and follow the relevant game and platform rules.
