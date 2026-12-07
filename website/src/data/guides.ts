export const guideSlugs = ['setup', 'dpi-polling', 'buttons-macros', 'connection-battery', 'backup'] as const

export type GuideSlug = (typeof guideSlugs)[number]

interface GuideSection {
  id: string
  heading: string
  body: string[]
  steps?: string[]
  links?: { label: string; href: string }[]
}

interface Guide {
  title: string
  description: string
  intro: string
  sections: GuideSection[]
}

const projectIssues = 'https://github.com/chenhao2341/X11PRO-Console/issues'
const vendorWeb = 'https://x1a11.yjx2012.com/'
const dotNetRuntime = 'https://dotnet.microsoft.com/download/dotnet-framework/net48'
const webViewRuntime = 'https://developer.microsoft.com/microsoft-edge/webview2/#download'

export const guides: Record<'zh' | 'en', Record<GuideSlug, Guide>> = {
  zh: {
    setup: {
      title: '蛙蛇 X11PRO 鼠标软件下载、安装与卸载',
      description: '选择 X11PRO Console 的 Windows x64 安装版或便携版，核对 SHA-256，完成首次连接、升级或卸载。',
      intro: '如果你在找「蛙蛇 X11PRO 驱动」，X11PRO Console 是可独立运行的免费开源 Windows 桌面配置工具。它在 Windows 用户态运行，基础移动和点击由 Windows 提供，无需额外安装本项目的内核驱动。',
      sections: [
        {
          id: 'choose-download',
          heading: '选择安装版或便携版',
          body: [
            '两种版本都面向 x64 版 Windows 10 22H2 或 Windows 11，需要 .NET Framework 4.8 或更高版本，以及 Microsoft Edge WebView2 Evergreen Runtime（x64）。运行环境装好后，日常配置可以离线完成。',
            '安装版默认安装到当前用户的 %LOCALAPPDATA%\\Programs\\X11PRO Console，可选桌面快捷方式和登录时启动。便携版解压后直接运行。两种方式共用 %LOCALAPPDATA%\\X11PRO 中保存的配置和宏库。',
          ],
          links: [
            { label: '下载中心与校验清单', href: '/download/' },
            { label: 'Microsoft .NET Framework 4.8 运行时', href: dotNetRuntime },
            { label: 'Microsoft Edge WebView2 Evergreen Runtime', href: webViewRuntime },
          ],
        },
        {
          id: 'verify-sha256',
          heading: '用 PowerShell 核对 SHA-256',
          body: ['当前公开版的安装器和 X11PRO.exe 未签名，Windows 可能显示未知发布者或 SmartScreen 提示。SHA-256 可核对文件是否与发行清单一致，数字签名则用于验证发布者身份。保留系统安全防护，并遵守设备的安全策略。'],
          steps: [
            '从同一版本的发行页下载安装器或便携 ZIP，并下载 SHA256SUMS.txt。',
            '在下载文件所在的目录打开 PowerShell。运行 Get-FileHash -Algorithm SHA256 -LiteralPath ".\\下载文件名"，把「下载文件名」替换为下载中心或发行页上显示的完整文件名和扩展名。',
            '在 SHA256SUMS.txt 中找到同名条目，比较它的值和 PowerShell 输出的 Hash。读数不一致时请勿运行文件，回到下载中心确认发行版本和文件名后重新获取。',
          ],
        },
        {
          id: 'install-connect',
          heading: '安装并连上鼠标',
          body: ['升级或切换版本前，在 Windows 任务栏通知区域右击 X11PRO Console 图标，选择「退出 X11PRO Console」。窗口右上角的关闭按钮会把程序收起到托盘，后台仍有一个实例。'],
          steps: [
            '安装版直接运行安装器。便携版先完整解压 ZIP，再运行解压目录中的 X11PRO.exe，并保留它旁边的文件。',
            '插入蛙蛇 X11PRO 的 2.4G 接收器，唤醒鼠标。打开「主界面」的「设备总览」，确认连接状态，必要时点「刷新设备」。',
            '进入「性能设置」核对设备读回的 DPI 和回报率。想先试软件映射，可以到「按键绑定」为一个侧键设常用快捷键。',
          ],
          links: [
            { label: '连接与电量排查', href: '/guides/connection-battery/' },
            { label: '自定义侧键和鼠标宏', href: '/guides/buttons-macros/' },
          ],
        },
        {
          id: 'uninstall',
          heading: '卸载程序并保留配置',
          body: ['卸载安装版或删除便携版目录后，本机配置仍保存在 %LOCALAPPDATA%\\X11PRO。重新安装或换用另一种发行包时可以继续读取。'],
          steps: [
            '需要迁移到另一台电脑时，先在「配置管理」中点「导出配置 XML」。',
            '保存宏草稿并从 Windows 托盘退出软件。',
            '安装版在 Windows 的应用设置里找到 X11PRO Console 并卸载。便携版直接删除完整解压出来的程序目录。',
          ],
          links: [{ label: '备份、恢复与跨电脑迁移', href: '/guides/backup/' }],
        },
        {
          id: 'desktop-or-web',
          heading: '桌面软件、原厂网页和反馈入口',
          body: [
            '蛙蛇原厂网页工具在支持的浏览器中使用。X11PRO Console 是个人开发的独立开源项目，与蛙蛇无官方授权或隶属关系。它在 Windows 桌面上提供本地配置、托盘运行、侧键映射和宏编辑。',
            '控制台的问题可以提交到项目的 GitHub Issues，附上软件版本、Windows 版本、连接方式和复现步骤。上传截图或日志前，请清除用户名、私人路径和宏内容。原厂网页、固件及保修问题请联系厂商渠道。',
          ],
          links: [
            { label: '蛙蛇原厂网页配置工具', href: vendorWeb },
            { label: 'X11PRO Console 问题反馈', href: projectIssues },
          ],
        },
      ],
    },
    'dpi-polling': {
      title: '蛙蛇 X11PRO 的 DPI 和回报率怎么设置',
      description: '从 2.4G 接收器读取并写入 DPI 档位和回报率，再用 Windows 前景采样比较回报率和光标位移。',
      intro: 'DPI 会影响同样距离的鼠标移动对应多少光标位移。回报率是设备报告的频率设定。更改后在「性能设置」核对鼠标实际读回的值，随后可用主机测量做对比。',
      sections: [
        {
          id: 'read-device',
          heading: '先确认能读取鼠标参数',
          body: [
            '使用蛙蛇 X11PRO 的 2.4G 接收器，唤醒鼠标后到「性能设置」点「刷新」。已验证的硬件读写来自同一接收器和固件 2.1.7。有线、蓝牙及其他固件批次仍需实机验证。',
            '如果选项无法编辑，先确认「连接详情」是否显示参数已读回、可写入。光标能动只说明 Windows 在接收输入。',
          ],
          links: [{ label: '识别接收器和配置连接', href: '/guides/connection-battery/' }],
        },
        {
          id: 'set-dpi',
          heading: '选择并应用 DPI 档位',
          body: ['性能页会保留当前设备读回的数据，方便在提交前核对修改。初次调整时可以只改一个档位，记录原来的值。'],
          steps: [
            '打开「性能设置」，在 DPI 区选择要启用的档位。要调整档位的灵敏度，可更改该档位的数值，滑块支持用方向键每次调整 100 DPI。',
            '点击「应用到鼠标」，等待设备确认。核对生效档位和 DPI 是否与计划一致。',
            '如果出现读回不一致或连接变化提示，先点「刷新」确认当前状态，再决定是否重试。',
          ],
        },
        {
          id: 'set-polling-rate',
          heading: '修改鼠标回报率',
          body: ['选项区提供 125、250、500 和 1000 Hz。选择一个值后会显示为待应用。'],
          steps: [
            '在「回报率设定」选择目标 Hz，点击「应用到鼠标」。',
            '等设备读回，查看摘要中的「设备设定回报率」，确认修改已经生效。',
          ],
        },
        {
          id: 'measure',
          heading: '比较 Windows 实际收到的报告与光标位移',
          body: ['「测量回报率」按 Windows 收到的非零移动报告估算。系统调度、移动方式和停顿都可能影响结果。设备读回值用于确认设置，测量结果用于观察电脑实际收到的报告。'],
          steps: [
            '点「测量回报率」，保持采样窗口在前景，连续移动鼠标约 10 秒。换一个设定复测时，用相近的方式移动，便于比较。',
            '要比较光标行程，点「测量位移」，沿直尺水平移动固定距离，再点「结束位移」。换档复测时保持物理距离和 Windows 指针设置一致。',
          ],
        },
      ],
    },
    'buttons-macros': {
      title: '设置蛙蛇 X11PRO 侧键，录制与导入鼠标宏',
      description: '把中键或侧键设为 Windows 快捷键或通用宏，使用测试区、快速编辑、高级时间轴和 DAT 导入。',
      intro: '一个常用操作可以直接绑成快捷键，比如让侧键执行 Ctrl+C。需要多个动作和等待时，用「宏工作台」录制或编辑。映射在当前 Windows 会话中由软件执行。',
      sections: [
        {
          id: 'bind-buttons',
          heading: '把中键或侧键改成快捷键或宏',
          body: ['中键、前进侧键和后退侧键可以在软件中映射。页面会提示正在编辑的方案和当前生效的方案，测试前先确认二者是否一致。'],
          steps: [
            '打开「按键绑定」，从鼠标图或列表选键。分不清哪一个时，点「识别实体键」再按实体按钮。',
            '选「设快捷键」并确认组合键，或在「绑定到宏」列表选一条已保存的宏。',
            '确认映射已启用，在「绑定测试区」输入并选中无关紧要的文字，按下实体键检查效果。需要撤销时选「恢复原功能」。',
          ],
        },
        {
          id: 'record-edit',
          heading: '录制并试运行一条通用宏',
          body: ['可以先用一小段测试文字练习，比如录制复制后粘贴的操作。把动作留在测试区，试跑时就能直接看到结果。'],
          steps: [
            '在「宏工作台」点「新建」，设定名称。点「开始录制」，在「录制与试运行测试区」按键或点击。完成后点「结束录制」。',
            '到「快速编辑」检查动作和等待，或打开「高级时间轴」查看顺序和单步属性。',
            '在测试区准备示例文字，点击「试运行」。结果符合预期后点「保存宏」，再返回「按键绑定」选择要触发它的按键。',
          ],
        },
        {
          id: 'import-dat',
          heading: '从 DAT 文件加入选中的宏',
          body: ['DAT 导入会往当前宏库添加选中的兼容条目。已有方案继续保留。选择 XML 会走配置恢复流程，替换本地方案和宏库。'],
          steps: [
            '在「宏工作台」展开「筛选与导入」，选择「导入 DAT 宏」并打开一个或多个 .dat 文件。',
            '先看预览和格式提示，只勾选需要的兼容条目，再确认导入。',
            '打开导入的宏，检查每一步，在测试区试运行后再绑定给实体按键。',
          ],
          links: [{ label: '导出、恢复或迁移 XML 配置', href: '/guides/backup/' }],
        },
        {
          id: 'background-tray',
          heading: '通过托盘运行、暂停或退出映射',
          body: [
            '快捷键和宏由 X11PRO Console 在 Windows 中处理。关闭窗口会收起到托盘，后台仍可处理映射。退出应用后软件映射停止，Windows 仍处理基础移动和点击。板载宏和跨电脑保持映射尚未确认。',
            '控制台失去焦点后会暂停对 2.4G 接收器的自动查询。回到前景时查询会恢复，也可以手动刷新设备。',
          ],
          steps: [
            '在 Windows 通知区域右击 X11PRO Console。选「打开控制台」会回到界面，也可直接使用「暂停映射」或「启用映射」。',
            '需要立即停下正在运行的宏时，选「紧急停止并暂停映射」。检查当前方案后，再手动启用。',
          ],
        },
      ],
    },
    'connection-battery': {
      title: '蛙蛇 X11PRO 的连接方式、电量与兼容性',
      description: '确认 2.4G 接收器、有线 USB 和蓝牙的验证范围，查看设备电量，并区分蛙蛇 X11PRO 与攻击鲨 X11。',
      intro: '优先使用蛙蛇 X11PRO 的 2.4G 接收器。先确认 Windows 收到鼠标输入，再看控制台能否读取设备参数。接收器插着、光标能移动、鼠标回复配置查询是三个可分别核对的状态。',
      sections: [
        {
          id: 'receiver',
          heading: '使用 2.4G 接收器检查连接',
          body: ['同一蛙蛇 X11PRO 接收器和固件 2.1.7 已验证识别、DPI 与回报率的读取和写入。其他硬件批次与固件版本的覆盖范围有限。'],
          steps: [
            '插上接收器并移动鼠标唤醒它。进入「主界面」，从「设备总览」点「刷新设备」。',
            '点击连接状态，打开「连接详情」，查看接收器是否在位、Windows 是否收到输入，以及参数能否读回。',
            '如果显示「接收器在位，鼠标暂未响应」，先确认鼠标已开机且处在 2.4G 模式，唤醒后再刷新。',
          ],
          links: [{ label: '读取并应用 DPI 与回报率', href: '/guides/dpi-polling/' }],
        },
        {
          id: 'usb-bluetooth',
          heading: '有线 USB 和蓝牙能做什么',
          body: [
            '有线 USB 有独立标识和只读通道识别，仍需对应实机验证。蓝牙 HID 可显示已知的 Windows 输入接口及观察到的输入。',
            '两种模式的设备设置和电量能力仍待验证，蓝牙侧键行为也须逐项实测。需要设置 DPI、回报率或核对电量时，先换到原 2.4G 接收器。',
          ],
        },
        {
          id: 'battery',
          heading: '怎么看当前电量和上次电量',
          body: [
            '在「主界面」的「设备总览」查看电量。电量旁有「上次」时，代表本次查询未取得新电量，界面保留了先前读数。「连接详情」可以查看读数时间。',
            '有效的当前电量低于或等于 15% 会显示低电量。充电状态仍待实物对照。',
          ],
          steps: [
            '用接收器连接并唤醒鼠标，切回控制台后点击「刷新设备」。',
            '若电量仍缺失，可到「运行诊断」查看最近的设备记录。反馈电量问题时，请附上连接方式和读数时间。',
          ],
          links: [{ label: '提交连接或电量问题', href: projectIssues }],
        },
        {
          id: 'model-check',
          heading: '确认型号是蛙蛇 K-Snake X11PRO',
          body: ['攻击鲨 Attack Shark X11 属于另一款产品，兼容性未经验证。看包装或鼠标底部铭牌上的品牌与完整型号。若标为 Attack Shark X11，请使用对应厂商提供的软件和支持渠道。'],
        },
      ],
    },
    backup: {
      title: '备份、恢复与迁移 X11PRO Console 配置',
      description: '从配置管理导出 XML，在重装或换电脑时恢复宏库、按键绑定和本地方案。',
      intro: '想保留宏库、按键绑定和应用方案，先从「配置管理」导出一份 XML。安装版和便携版在当前 Windows 用户下读取同一处本地配置。',
      sections: [
        {
          id: 'export',
          heading: '导出 XML 备份',
          body: ['在重装系统、换电脑或导入别人的 XML 前，先单独保存一份确认可找到的备份。配置可能带有本地应用路径及宏内容，公开分享前请检查是否包含个人信息。'],
          steps: [
            '如果宏工作台有未保存的修改，先点「保存宏」。',
            '打开「配置管理」，点击「导出配置 XML」，保存到容易辨认的位置。可以在文件名里加上日期或电脑名称。',
            '要更换电脑时，将这份 XML 复制到新电脑可以访问的位置。',
          ],
        },
        {
          id: 'restore',
          heading: '恢复或迁移到另一台电脑',
          body: ['导入 XML 会替换目标电脑当前的方案与宏库。目标电脑如果已有配置，请先把它导出成另一份 XML。'],
          steps: [
            '在目标电脑打开 X11PRO Console，进入「配置管理」。',
            '点「导入并迁移配置」，选中要恢复的 X11PRO Console XML。导入后检查方案、宏库和中键或侧键绑定。',
            '如使用「前台应用自动切换」，检查各方案关联的 .exe 路径。路径变了就点「浏览程序」重新选择，再点「保存关联」。',
            '在「按键绑定」确认正在生效的方案，使用「绑定测试区」试一下常用快捷键或宏。',
          ],
          links: [{ label: '设置和测试按键映射', href: '/guides/buttons-macros/' }],
        },
        {
          id: 'after-reinstall',
          heading: '换安装包或只补充几条宏',
          body: [
            '在同一 Windows 用户下卸载重装，或者从安装版切换到便携版，两个版本都读取 %LOCALAPPDATA%\\X11PRO。XML 主要用于备份、迁移或恢复。',
            '如果手上有 DAT 文件，只想挑几条加入现有宏库，在「宏工作台」用「导入 DAT 宏」。如果想核对或设置鼠标的设备 DPI 和回报率，请从「性能设置」读取鼠标当前参数。',
          ],
          links: [
            { label: '安装、升级与卸载指南', href: '/guides/setup/' },
            { label: '查看鼠标实际生效的 DPI 和回报率', href: '/guides/dpi-polling/' },
          ],
        },
      ],
    },
  },
  en: {
    setup: {
      title: 'K-Snake X11PRO software download and installation',
      description: 'Get X11PRO Console Setup or Portable for Windows x64, check the SHA-256 hash, connect the mouse, and upgrade or uninstall.',
      intro: 'If you searched for the K-Snake X11PRO Windows driver, X11PRO Console is a free, open-source desktop configuration app for this mouse. It runs in Windows user mode. Windows handles basic movement and clicks without a separate kernel driver from the project.',
      sections: [
        {
          id: 'choose-download',
          heading: 'Choose Setup or Portable',
          body: [
            'Both editions target Windows 10 22H2 or Windows 11 on x64. They require .NET Framework 4.8 or later and Microsoft Edge WebView2 Evergreen Runtime (x64). You can configure the mouse offline once the runtimes are installed.',
            'Setup installs for the current user, by default in %LOCALAPPDATA%\\Programs\\X11PRO Console. It can create a desktop shortcut and start the app when you sign in. The Portable ZIP runs after extraction. Both editions use %LOCALAPPDATA%\\X11PRO for local configuration and the macro library.',
          ],
          links: [
            { label: 'Download center and checksums', href: '/en/download/' },
            { label: 'Microsoft .NET Framework 4.8 Runtime', href: dotNetRuntime },
            { label: 'Microsoft Edge WebView2 Evergreen Runtime', href: webViewRuntime },
          ],
        },
        {
          id: 'verify-sha256',
          heading: 'Verify the SHA-256 hash in PowerShell',
          body: ['The current public installer and X11PRO.exe are unsigned. Windows may show an unknown publisher or a SmartScreen prompt. A checksum checks whether the file matches the release manifest. A digital signature verifies publisher identity. Keep Windows security protections active and follow your device’s policy.'],
          steps: [
            'Download Setup or the Portable ZIP and SHA256SUMS.txt from the same release.',
            'Open PowerShell in the folder where you saved the files. Run Get-FileHash -Algorithm SHA256 -LiteralPath ".\\downloaded-filename". Replace downloaded-filename with the complete filename, including its extension, from the download page.',
            'Find the matching filename in SHA256SUMS.txt and compare its value with the PowerShell Hash. If they differ, leave the file unopened and check the release and filename before downloading it again.',
          ],
        },
        {
          id: 'install-connect',
          heading: 'Install the app and connect the mouse',
          body: ['Before upgrading or switching editions, right-click the X11PRO Console icon in the Windows notification area and choose Quit (退出 X11PRO Console). Closing the window sends it to the tray and keeps the existing instance running.'],
          steps: [
            'Run the installer, or extract the entire Portable ZIP and open X11PRO.exe from the extracted folder. Keep the adjacent files in place.',
            'Plug in the K-Snake X11PRO’s 2.4 GHz receiver and wake the mouse. Open Home (主界面) and look at Device Overview (设备总览). Select Refresh Device (刷新设备) if needed.',
            'Open Performance (性能设置) to check the DPI and polling rate read back from the mouse, or try assigning a shortcut to a side button in Button Mapping (按键绑定).',
          ],
          links: [
            { label: 'Connection and battery troubleshooting', href: '/en/guides/connection-battery/' },
            { label: 'Set up side buttons and macros', href: '/en/guides/buttons-macros/' },
          ],
        },
        {
          id: 'uninstall',
          heading: 'Uninstall while keeping your configuration',
          body: ['Uninstalling Setup or removing the extracted Portable folder leaves your configuration in %LOCALAPPDATA%\\X11PRO. A reinstall or the other edition can read it again under the same Windows account.'],
          steps: [
            'If you plan to move to another PC, open Profiles (配置管理) and choose Export Configuration XML (导出配置 XML).',
            'Save open macro edits and quit X11PRO Console from the Windows tray.',
            'For Setup, uninstall X11PRO Console through Windows app settings. For Portable, remove the extracted program folder.',
          ],
          links: [{ label: 'Backup, restore, and PC migration', href: '/en/guides/backup/' }],
        },
        {
          id: 'desktop-or-web',
          heading: 'Desktop app, vendor web tool, and support',
          body: [
            'K-Snake provides a browser-based configurator for supported browsers. X11PRO Console is a personal open-source project with no official authorization or affiliation with K-Snake. The Windows app provides local profiles, tray controls, software remaps, and a macro editor.',
            'For a Console issue, use the project’s GitHub Issues and include the app version, Windows version, connection mode, and steps to reproduce it. Remove account names, private paths, and macro contents from shared logs or screenshots. Use the manufacturer’s support channels for its web tool, firmware, or warranty.',
          ],
          links: [
            { label: 'K-Snake web configurator', href: vendorWeb },
            { label: 'Report an issue with X11PRO Console', href: projectIssues },
          ],
        },
      ],
    },
    'dpi-polling': {
      title: 'How to set K-Snake X11PRO DPI and polling rate',
      description: 'Read and apply DPI stages and polling rate over the 2.4 GHz receiver, then compare Windows mouse reports and cursor travel.',
      intro: 'DPI affects how far the cursor moves when you move the mouse a given distance. Polling rate is the report frequency set on the mouse. Check what the mouse reports after applying a change, then use host measurements for comparison.',
      sections: [
        {
          id: 'read-device',
          heading: 'Check that the mouse responds to configuration queries',
          body: [
            'Wake the mouse on its 2.4 GHz receiver, open Performance (性能设置), and select Refresh (刷新). Hardware reads and writes were verified on the same receiver and firmware 2.1.7. Wired USB, Bluetooth, and other firmware batches still need hardware verification.',
            'If the controls are disabled, open Connection Details and check whether the app has read back device settings and can write to the mouse. Cursor movement only confirms that Windows is receiving input.',
          ],
          links: [{ label: 'Check the receiver and connection status', href: '/en/guides/connection-battery/' }],
        },
        {
          id: 'set-dpi',
          heading: 'Select and apply a DPI stage',
          body: ['Performance shows the device’s last readback alongside pending edits. Changing one stage at a time makes it easier to compare and return to the previous value.'],
          steps: [
            'In Performance, select the DPI stage you want active. To change its sensitivity, edit the stage value. The arrow keys adjust the focused slider in 100 DPI steps.',
            'Select Apply to Mouse (应用到鼠标) and wait for the readback. Check the active stage and DPI against what you entered.',
            'If the app reports a mismatch or a connection change, select Refresh and check the current values before trying again.',
          ],
        },
        {
          id: 'set-polling-rate',
          heading: 'Change the mouse’s polling rate',
          body: ['The polling-rate controls offer 125, 250, 500, and 1000 Hz. Your choice is shown as pending until you apply it.'],
          steps: [
            'Choose a value in Polling Rate Settings (回报率设定), then select Apply to Mouse (应用到鼠标).',
            'Wait for the mouse to respond. Check Device Polling Rate (设备设定回报率) in the summary to confirm the setting.',
          ],
        },
        {
          id: 'measure',
          heading: 'Compare Windows report rate and cursor travel',
          body: ['The sampler estimates polling rate from nonzero movement reports received by Windows. System scheduling, how you move, and pauses can affect the reading. Device readback confirms the saved setting. The sampler describes what the host received.'],
          steps: [
            'Select Measure Polling Rate (测量回报率), keep the sampling window in front, and move the mouse continuously for about 10 seconds. Try to move similarly when comparing two settings.',
            'Select Measure Displacement (测量位移), move the mouse a fixed horizontal distance along a ruler, and select End Displacement (结束位移). Keep the physical distance and Windows pointer settings the same when you compare DPI stages.',
          ],
        },
      ],
    },
    'buttons-macros': {
      title: 'Remap K-Snake X11PRO side buttons and create macros',
      description: 'Assign Windows shortcuts to middle or side buttons, record or edit macros in Macro Studio, and preview DAT imports.',
      intro: 'For a single action, you can put a shortcut such as Ctrl+C on a side button. Use Macro Studio for sequences with multiple actions or delays. X11PRO Console runs these mappings in your Windows session.',
      sections: [
        {
          id: 'bind-buttons',
          heading: 'Assign a shortcut or a macro to a mouse button',
          body: ['The middle, forward, and back buttons are configurable. Button Mapping shows the profile you are editing and indicates which profile is active when they differ. Check both before testing.'],
          steps: [
            'Open Button Mapping (按键绑定) and pick a button on the diagram or in the list. If you are unsure which one it is, choose Identify Physical Button (识别实体键) and press the button on your mouse.',
            'Choose Set Shortcut (设快捷键) and confirm the key combination, or choose a saved macro from Bind to Macro (绑定到宏).',
            'Check that mapping is enabled. Enter and select some sample text in Binding Test Area (绑定测试区), then press the mouse button. Choose Restore Original Function (恢复原功能) if you want to undo the assignment.',
          ],
        },
        {
          id: 'record-edit',
          heading: 'Record, edit, and test a general-purpose macro',
          body: ['Copying and then pasting a short sample is a simple first recording. Use the built-in test area so you can see the result without leaving the editor.'],
          steps: [
            'Open Macro Studio (宏工作台), choose New (新建), and give the macro a name. Select Start Recording (开始录制) and press keys or click in the recording and trial test area (录制与试运行测试区). Select End Recording (结束录制) when finished.',
            'Check actions and delays in Quick Edit (快速编辑), or open Advanced Timeline (高级时间轴) to inspect order and individual action properties.',
            'Prepare sample text in the test area and choose Trial Run (试运行). Choose Save Macro (保存宏) once the result looks right, then assign it to a button in Button Mapping.',
          ],
        },
        {
          id: 'import-dat',
          heading: 'Add selected macros from a DAT file',
          body: ['DAT import adds selected compatible entries to the current macro library and keeps your profiles. Importing a configuration XML follows the restore workflow and replaces the local profiles and macro library.'],
          steps: [
            'In Macro Studio, open Filter and Import (筛选与导入), select Import DAT Macros (导入 DAT 宏), and open one or more .dat files.',
            'Read the preview, check for compatibility messages, select the entries you want, and confirm the import.',
            'Open an imported macro, check its actions, and try it in the test area before assigning it to a physical button.',
          ],
          links: [{ label: 'Export, restore, or migrate a configuration XML', href: '/en/guides/backup/' }],
        },
        {
          id: 'background-tray',
          heading: 'Keep mappings running, pause them, or quit from the tray',
          body: [
            'X11PRO Console handles shortcuts and macros through Windows while it runs. Closing the window sends it to the tray and mappings can continue. Quitting the app stops software remaps. Windows still handles basic movement and clicks. Onboard macros and mappings that travel with the mouse are unverified.',
            'Automatic 2.4 GHz receiver queries pause when the Console loses focus. They resume when it returns to the foreground, where you can also refresh manually.',
          ],
          steps: [
            'Right-click X11PRO Console in the Windows notification area. Open Console (打开控制台) returns to the window. Pause Mapping (暂停映射) and Enable Mapping (启用映射) control the active Windows mappings.',
            'To stop a running macro immediately, choose Emergency Stop and Pause Mapping (紧急停止并暂停映射). Check the current profile before enabling mappings again.',
          ],
        },
      ],
    },
    'connection-battery': {
      title: 'K-Snake X11PRO connection modes, battery, and compatibility',
      description: 'Check 2.4 GHz receiver, wired USB, and Bluetooth support, interpret battery status, and identify whether you have the K-Snake or Attack Shark mouse.',
      intro: 'Start with the K-Snake X11PRO’s 2.4 GHz receiver. Check that Windows receives mouse input and that X11PRO Console can read the mouse settings. A plugged-in receiver, mouse input, and a reply to a configuration query are separate signals.',
      sections: [
        {
          id: 'receiver',
          heading: 'Check your 2.4 GHz receiver connection',
          body: ['Detection and DPI and polling-rate reads and writes were verified on the same K-Snake X11PRO receiver with firmware 2.1.7. Other hardware batches and firmware versions have limited coverage.'],
          steps: [
            'Plug in the receiver and move the mouse to wake it. Open Home (主界面) and use Refresh Device (刷新设备) in Device Overview (设备总览).',
            'Click the connection status to open Connection Details (连接详情). Compare receiver presence, Windows input, and device settings readback.',
            'If the receiver is present and the mouse has yet to respond, check power and 2.4 GHz mode, wake the mouse, and refresh again.',
          ],
          links: [{ label: 'Read and apply DPI and polling rate', href: '/en/guides/dpi-polling/' }],
        },
        {
          id: 'usb-bluetooth',
          heading: 'What wired USB and Bluetooth show',
          body: [
            'Wired USB has its own identifier and read-only channel detection and still needs hardware verification. Bluetooth HID can show known Windows input interfaces and observed input.',
            'Hardware settings and battery reporting still need verification on both connections. Bluetooth side-button behavior also needs hands-on testing. Switch to the original 2.4 GHz receiver to configure the mouse or check its battery.',
          ],
        },
        {
          id: 'battery',
          heading: 'Read current or last reported battery level',
          body: [
            'Look for the battery percentage in Device Overview (设备总览). A Previous (上次) label means the current query returned no fresh battery value and the app is showing an earlier reading. Connection Details shows the reading time.',
            'A valid current reading at or below 15% triggers a low-battery indication. Charging status still needs hardware confirmation.',
          ],
          steps: [
            'Connect through the receiver and wake the mouse. Bring the Console to the foreground and select Refresh Device (刷新设备).',
            'If the percentage is still missing, look in Diagnostics (运行诊断) for recent device events. Include the connection mode and reading time when reporting a battery issue.',
          ],
          links: [{ label: 'Report a connection or battery issue', href: projectIssues }],
        },
        {
          id: 'model-check',
          heading: 'Identify the K-Snake X11PRO by its full model name',
          body: ['Attack Shark X11 is a different product and compatibility with X11PRO Console is unverified. Check the brand and full model on the box or underside. If it says Attack Shark X11, use the software and support from that manufacturer.'],
        },
      ],
    },
    backup: {
      title: 'Back up and restore X11PRO Console profiles and macros',
      description: 'Export a configuration XML with your profiles, button bindings, and macro library, then restore it after reinstalling or moving to another PC.',
      intro: 'Export a configuration XML from Profiles to keep a copy of your macros, mappings, and application profiles. Setup and Portable read the same data under the current Windows account.',
      sections: [
        {
          id: 'export',
          heading: 'Export a configuration XML',
          body: ['Save a backup before reinstalling Windows, switching PCs, or opening someone else’s configuration XML. The export can contain local application paths and macro contents. Review it for personal information before sharing it.'],
          steps: [
            'If you have unsaved edits in Macro Studio, choose Save Macro (保存宏) first.',
            'Open Profiles (配置管理), choose Export Configuration XML (导出配置 XML), and save it somewhere you can find again. A date or PC name can help distinguish backups.',
            'If you are moving to another PC, copy the XML to a location you can open on the new machine.',
          ],
        },
        {
          id: 'restore',
          heading: 'Restore a backup or move to another PC',
          body: ['XML import replaces the profiles and macro library on the destination computer. Export the destination’s current configuration to a separate XML first if it has settings you want to keep.'],
          steps: [
            'Open X11PRO Console on the destination PC and go to Profiles (配置管理).',
            'Choose Import and Migrate Configuration (导入并迁移配置), then open the X11PRO Console XML you want to restore. Check the profiles, library, and middle and side button assignments.',
            'If you use automatic switching by foreground app (前台应用自动切换), check the associated .exe paths. For paths that changed, browse for the program (浏览程序) and choose Save Association (保存关联).',
            'In Button Mapping, check the active profile and try a shortcut or a macro in the binding test area.',
          ],
          links: [{ label: 'Set up and test button mappings', href: '/en/guides/buttons-macros/' }],
        },
        {
          id: 'after-reinstall',
          heading: 'Switch editions or import a few macros',
          body: [
            'Under the same Windows account, both editions read %LOCALAPPDATA%\\X11PRO after you reinstall or switch packages. Use the XML for backup, migration, or recovery.',
            'If you have a DAT file and want to add a few entries to the existing library, use Import DAT Macros in Macro Studio. To check or change the DPI and polling rate on the mouse, read its current values from the Performance page.',
          ],
          links: [
            { label: 'Install, upgrade, or uninstall X11PRO Console', href: '/en/guides/setup/' },
            { label: 'Check the current DPI and polling rate', href: '/en/guides/dpi-polling/' },
          ],
        },
      ],
    },
  },
}

export const faq: Record<'zh' | 'en', { question: string; answer: string; guide: GuideSlug }[]> = {
  zh: [
    {
      question: '蛙蛇 X11PRO 鼠标驱动在哪里下载？',
      answer: '在 X11PRO Console 下载中心选 Windows x64 安装版或便携 ZIP。从 GitCode 国内发行镜像或 GitHub 主仓库的发行页可直接下载，同时可获取该版本的 SHA-256 校验清单。',
      guide: 'setup',
    },
    {
      question: '蛙蛇 X11PRO 有独立的 Windows 桌面驱动吗？',
      answer: 'X11PRO Console 是面向蛙蛇 K-Snake X11PRO 的免费、非官方开源 Windows 桌面配置软件。它在用户态管理鼠标设置、快捷键和宏，Windows 负责基础鼠标输入，无需额外安装本项目的内核驱动。',
      guide: 'setup',
    },
    {
      question: '原厂网页配置工具和 X11PRO Console 有什么区别？',
      answer: '蛙蛇网页配置工具在支持的浏览器中打开。X11PRO Console 是 Windows 桌面应用，运行环境装好后可以离线操作，并提供本地配置方案、托盘、软件侧键映射及宏编辑。',
      guide: 'setup',
    },
    {
      question: 'X11PRO Console 是原厂软件吗？遇到问题找谁？',
      answer: 'X11PRO Console 是个人开发的开源项目，与蛙蛇无官方授权或隶属关系。软件问题可以在项目的 GitHub Issues 反馈，蛙蛇原厂工具、固件及保修问题请走厂商渠道。',
      guide: 'setup',
    },
    {
      question: '如何安装或卸载 X11PRO Console？',
      answer: '安装版运行 Setup，便携版完整解压后运行 X11PRO.exe。退出托盘实例后，安装版可在 Windows 应用设置中卸载，便携版可以移除解压目录。本机配置仍保存在 %LOCALAPPDATA%\\X11PRO。',
      guide: 'setup',
    },
    {
      question: '如何确认下载文件完整？为什么 Windows 可能提示未知发布者？',
      answer: '下载同一版本的 SHA256SUMS.txt，用 PowerShell 的 Get-FileHash -Algorithm SHA256 计算安装包哈希，再和清单的同名条目核对。当前安装器和主程序未签名，Windows 可能显示未知发布者提示。保留系统安全防护。',
      guide: 'setup',
    },
    {
      question: '蛙蛇 X11PRO 如何设置 DPI？',
      answer: '插入 2.4G 接收器并唤醒鼠标。在「性能设置」点「刷新」，选择档位或编辑 DPI 值，然后点「应用到鼠标」，等待读回并确认当前生效档位。',
      guide: 'dpi-polling',
    },
    {
      question: '蛙蛇 X11PRO 如何修改和测量回报率？',
      answer: '在「性能设置」选择 Hz，再点「应用到鼠标」。看「设备设定回报率」确认写入结果。要比较 Windows 收到的移动报告，点「测量回报率」后持续移动鼠标约 10 秒。',
      guide: 'dpi-polling',
    },
    {
      question: '蛙蛇 X11PRO 如何设置鼠标侧键？',
      answer: '在「按键绑定」选前进或后退侧键，也可以用「识别实体键」定位。用「设快捷键」或「绑定到宏」进行分配，在「绑定测试区」验证。需要撤销时点「恢复原功能」。',
      guide: 'buttons-macros',
    },
    {
      question: '蛙蛇 X11PRO 如何创建和导入通用鼠标宏？',
      answer: '在「宏工作台」新建宏并录制动作，用「快速编辑」或「高级时间轴」调整，试运行后保存。现成的 DAT 宏用「筛选与导入 → 导入 DAT 宏」预览并勾选，兼容条目会加入现有宏库。',
      guide: 'buttons-macros',
    },
    {
      question: 'X11PRO Console 为什么需要后台运行？',
      answer: '中键、侧键的映射和宏由 Windows 中运行的 X11PRO Console 处理。关闭窗口会收起到托盘。可在托盘暂停或紧急停止映射，退出应用后软件映射会停止。',
      guide: 'buttons-macros',
    },
    {
      question: 'X11PRO Console 支持哪些连接模式？',
      answer: '鼠标参数的读写在同一 2.4G 接收器和固件 2.1.7 上验证过。有线 USB 有通道识别，蓝牙 HID 可报告部分 Windows 输入。两种模式的设置与电量能力均待实机验证。',
      guide: 'connection-battery',
    },
    {
      question: '蛙蛇 X11PRO 如何查看电量？',
      answer: '用 2.4G 接收器连接并唤醒鼠标，在「设备总览」点「刷新设备」查看电量。标成「上次」的是先前读数。有效的当前电量低于或等于 15% 会提示低电量，充电状态仍待验证。',
      guide: 'connection-battery',
    },
    {
      question: 'X11PRO Console 与攻击鲨 Attack Shark X11 兼容吗？',
      answer: '攻击鲨 Attack Shark X11 与蛙蛇 K-Snake X11PRO 是不同型号，攻击鲨的兼容性未经验证。请按鼠标上的完整品牌型号选择对应的软件。',
      guide: 'connection-battery',
    },
    {
      question: '如何备份或恢复宏、按键绑定和配置方案？',
      answer: '在「配置管理」点「导出配置 XML」保存备份，恢复时用「导入并迁移配置」。XML 会替换目标电脑当前方案和宏库，先备份目标电脑，再检查导入后的应用关联和按键绑定。',
      guide: 'backup',
    },
  ],
  en: [
    {
      question: 'Where can I download K-Snake X11PRO mouse software for Windows?',
      answer: 'The X11PRO Console download center links to Windows x64 Setup and Portable ZIP on the primary GitHub repository and the GitCode release mirror. Get the matching SHA-256 manifest on the same release page.',
      guide: 'setup',
    },
    {
      question: 'Is there a standalone Windows driver for the K-Snake X11PRO?',
      answer: 'X11PRO Console is a free, unofficial, open-source Windows desktop configuration app for the K-Snake X11PRO. It runs in user mode, while Windows provides basic mouse input without a separate kernel driver from the project.',
      guide: 'setup',
    },
    {
      question: 'How does the K-Snake web configurator compare with X11PRO Console?',
      answer: 'K-Snake’s configurator opens in a supported web browser. X11PRO Console runs on the Windows desktop and works offline after setup. It provides local profiles, tray controls, software remapping, and macro editing.',
      guide: 'setup',
    },
    {
      question: 'Is X11PRO Console official, and where can I get support?',
      answer: 'X11PRO Console is a personal open-source project with no official authorization or affiliation with K-Snake. Use the project’s GitHub Issues for Console bugs and the manufacturer’s channels for its web tool, firmware, or warranty.',
      guide: 'setup',
    },
    {
      question: 'How do I install or uninstall X11PRO Console?',
      answer: 'Run Setup, or extract the complete Portable ZIP and launch X11PRO.exe. Quit via the tray before removing it. Uninstall Setup from Windows app settings or remove the extracted folder for Portable. Local settings stay in %LOCALAPPDATA%\\X11PRO.',
      guide: 'setup',
    },
    {
      question: 'How do I verify a download, and why does Windows show an unknown publisher?',
      answer: 'Use PowerShell Get-FileHash -Algorithm SHA256 and compare the result with the matching filename in SHA256SUMS.txt from the same release. The public installer and app are unsigned, so Windows may show an unknown publisher. Keep system protections active.',
      guide: 'setup',
    },
    {
      question: 'How do I change DPI on the K-Snake X11PRO?',
      answer: 'Connect with the 2.4 GHz receiver and wake the mouse. Open Performance (性能设置), refresh, choose a DPI stage or edit its value, then apply to the mouse and check the device readback.',
      guide: 'dpi-polling',
    },
    {
      question: 'How do I set and measure the K-Snake X11PRO polling rate?',
      answer: 'In Performance, choose a value in Hz, apply it to the mouse, and check Device Polling Rate (设备设定回报率). To compare the reports Windows actually receives, start Measure Polling Rate (测量回报率) and move the mouse for about 10 seconds.',
      guide: 'dpi-polling',
    },
    {
      question: 'How do I remap the side buttons on the K-Snake X11PRO?',
      answer: 'Open Button Mapping (按键绑定), pick the forward or back button, and assign a shortcut or a saved macro. Test it in the binding test area. Restore Original Function (恢复原功能) removes the assignment.',
      guide: 'buttons-macros',
    },
    {
      question: 'How do I create or import mouse macros?',
      answer: 'In Macro Studio (宏工作台), make a new macro, record or edit its actions, run a test, and save it. To add existing macros from a DAT file, open Filter and Import and choose Import DAT Macros, review the preview, and select entries.',
      guide: 'buttons-macros',
    },
    {
      question: 'Why does X11PRO Console run in the background?',
      answer: 'The Windows app handles middle and side button mappings and macros while it runs. Closing the window leaves it in the tray. Use the tray to pause mapping or stop a running macro, and quit the app to stop software mappings.',
      guide: 'buttons-macros',
    },
    {
      question: 'Which connection modes does X11PRO Console support?',
      answer: 'Hardware settings were read and written on the same 2.4 GHz receiver and firmware 2.1.7. Wired USB has channel detection, and Bluetooth HID can show some Windows input. Settings and battery behavior on both still need hardware verification.',
      guide: 'connection-battery',
    },
    {
      question: 'How do I check the battery on the K-Snake X11PRO?',
      answer: 'Use the 2.4 GHz receiver, wake the mouse, and refresh Device Overview (设备总览). Previous means the app is showing an earlier value. A valid current value at or below 15% triggers a low-battery notice. Charging status is unverified.',
      guide: 'connection-battery',
    },
    {
      question: 'Does X11PRO Console work with the Attack Shark X11?',
      answer: 'Attack Shark X11 and K-Snake X11PRO are distinct models, and X11PRO Console compatibility with the Attack Shark X11 is unverified. Check the complete model and brand on your mouse before choosing software.',
      guide: 'connection-battery',
    },
    {
      question: 'How do I back up or restore profiles, button mappings, and macros?',
      answer: 'Open Profiles (配置管理) and export the configuration XML. To restore, use Import and Migrate Configuration (导入并迁移配置). This replaces the destination’s local profiles and macro library, so back up its current configuration first and check app associations after importing.',
      guide: 'backup',
    },
  ],
}
