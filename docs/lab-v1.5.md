# 硬件实验室

先移动要测的 X11PRO，让控制台确认最近的输入接口。进入「性能设置 → 硬件实验室」，选择一个项目并打开采样窗口。待指针移到合适位置后按空格开始。空格可结束并保留已取得的样本，Esc 或切出前台会取消。测试窗口使用现有输入引擎的临时放行状态，关闭后恢复原有运行条件，紧急停止与设备断开仍会暂停映射。

| 项目 | 操作 | 读数 |
| --- | --- | --- |
| 回报率与间隔 | 连续快速画圈，最长 10 秒 | 移动报告数、首末移动跨度、主机频率、平均/中位/P95/P99/最大报告间隔、间隔分布、变异系数和每 250 ms 报告趋势 |
| 位移与 CPI | 设定 10–1,000 mm 的直尺距离与 X 或 Y 轴，从起点单向移至终点 | X/Y 净原始计数、目标轴实测 CPI、相对设备设定的差异、等比例轨迹、较大步长。相同连接、轴、距离及设定条件下可查看多次平均 |
| 按键与滚轮 | 指针停在采样窗口空白处，分别慢按左、右、中、前进和后退，再各向滚动几格 | 边沿、配对点击、结束状态、失配、短间隔重复、纵向滚动事件和增量、滚动反向及最近事件时间 |

主机频率需至少 20 份非零相对移动报告，且首末跨度至少 1 秒。间隔来自 Windows 应用收到并处理 Raw Input 的时刻。移动停顿、事件合并、主机调度和硬件回报策略都会影响曲线。USB 物理轮询及端到端延迟需要独立测量。

CPI 按目标轴净计数与输入的物理距离估算。校正鼠标旋转和尺量误差后再比较。健康页将配对松开后 40 ms 内的再按下及 100 ms 内的滚轮反向列为观察线索。若连续轻按、多次换向或事件合并，结果也可能被标记。单次结果无法判定微动或编码器健康。报告会排除其他鼠标句柄和无源报告，虚拟 HID 的身份仍受操作系统提供的设备信息限制。

最近 24 份有效报告保存在 `%LOCALAPPDATA%\X11PRO\硬件实验室`。可从报告区选择记录和导出 JSON。报告包含测试版本、设备连接模式、可用固件和设备设定、样本数量、指标、测量方法及限制。报告的最近配置查询来自采样前已有记录。短时间连接状态、查询时长与 Windows 电源事件可在「运行诊断」中对照。

## 实现与验证依据

- 阅读 MouseTester v1.4 的前台 `WM_INPUT`、`GetRawInputData`、QPC 和报告间隔图。提交 `3c747afa502b7543704d5cea4303ecc2741ec8c8`，MIT，当前上游 HEAD 日期为 2021-01-28。测量复用本项目已有 Windows Raw Input 模型，并限制到匹配的前台设备。 [接收实现](https://github.com/microe1/MouseTester/blob/3c747afa502b7543704d5cea4303ecc2741ec8c8/MouseTester/MouseTester/Form1.cs) · [绘图实现](https://github.com/microe1/MouseTester/blob/3c747afa502b7543704d5cea4303ecc2741ec8c8/MouseTester/MouseTester/MousePlot.cs) · [MIT 许可](https://github.com/microe1/MouseTester/blob/3c747afa502b7543704d5cea4303ecc2741ec8c8/LICENSE)
- Microsoft 定义了相对与绝对位移的区分、五键边沿、滚轮有符号增量和每进程的 Raw Input 目标规则。采样窗口使用前台注册，结束后将原有注册交还宿主。 [RAWMOUSE](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rawmouse) · [注册与释放](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerrawinputdevices)
- `scripts/Test-HardwareLab.ps1` 覆盖前台和设备过滤、消息解析、分位数与较长间隔、位移、按键滚轮、历史容量与 JSON 往返、紧急停止状态。夹具检查统计行为。实体测量由用户操作产生。
