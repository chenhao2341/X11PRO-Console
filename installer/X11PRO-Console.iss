#ifndef AppSource
  #error "Pass /DAppSource=<built application directory>."
#endif
#ifndef ReleaseOutput
  #error "Pass /DReleaseOutput=<release output directory>."
#endif
#ifndef ProductVersion
  #error "Pass /DProductVersion=<built application version>."
#endif

#define ProductName "X11PRO Console"
#define Repository "https://github.com/chenhao2341/X11PRO-Console"

[Setup]
AppId={{6DF17A18-C82B-4EB0-86D3-52CA35ED93D8}
AppName={#ProductName}
AppVersion={#ProductVersion}
AppVerName={#ProductName} v{#ProductVersion}
AppPublisher=X11PRO Console contributors
AppPublisherURL={#Repository}
AppSupportURL={#Repository}/issues
AppUpdatesURL={#Repository}/releases
DefaultDirName={localappdata}\Programs\X11PRO Console
DefaultGroupName=X11PRO Console
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
MinVersion=10.0.19045
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
AppMutex=X11PRO.Desktop
CloseApplications=no
RestartApplications=no
UninstallDisplayIcon={app}\X11PRO.exe
SetupIconFile=..\assets\x11pro.ico
DisableWelcomePage=no
WizardImageFile=wizard-brand.png
WizardSmallImageFile=..\assets\brand\png\x11pro-128.png
VersionInfoVersion={#ProductVersion}.0
VersionInfoProductName={#ProductName}
VersionInfoProductVersion={#ProductVersion}.0
VersionInfoProductTextVersion={#ProductVersion}
VersionInfoDescription=X11PRO Console Setup
VersionInfoCompany=X11PRO Console contributors
OutputDir={#ReleaseOutput}
OutputBaseFilename=X11PRO-Console-v{#ProductVersion}-Setup-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
#ifdef SignedUninstallerCache
SignedUninstaller=yes
SignedUninstallerDir={#SignedUninstallerCache}
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "zhcn"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[CustomMessages]
english.DesktopShortcut=Create a desktop shortcut
zhcn.DesktopShortcut=创建桌面快捷方式
english.AutoStart=Start X11PRO Console when I sign in to Windows
zhcn.AutoStart=登录 Windows 后启动 X11PRO Console
english.Dependencies=Runtime components
zhcn.Dependencies=运行环境
english.MissingWebView=Install Microsoft Edge WebView2 Evergreen Runtime (x64), then run this setup again.
zhcn.MissingWebView=请安装 Microsoft Edge WebView2 Evergreen Runtime（x64），然后重新运行本安装程序。
english.MissingDotNet=Install Microsoft .NET Framework 4.8 or later, then run this setup again.
zhcn.MissingDotNet=请安装 Microsoft .NET Framework 4.8 或更高版本，然后重新运行本安装程序。
english.OpenMicrosoft=Open the Microsoft download page? Installing the runtime may require internet access.
zhcn.OpenMicrosoft=是否打开微软下载页面？首次安装运行环境可能需要联网。

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopShortcut}"; Flags: unchecked
Name: "autostart"; Description: "{cm:AutoStart}"; Flags: unchecked

[Files]
Source: "{#AppSource}\X11PRO.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppSource}\Microsoft.Web.WebView2.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppSource}\Microsoft.Web.WebView2.WinForms.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppSource}\WebView2Loader.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppSource}\ui-dist\*"; DestDir: "{app}\ui-dist"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#AppSource}\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#AppSource}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppSource}\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppSource}\START-HERE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppSource}\BUILD-INFO.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\X11PRO Console"; Filename: "{app}\X11PRO.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\X11PRO Console"; Filename: "{app}\X11PRO.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "X11PRO Console"; ValueData: """{app}\X11PRO.exe"""; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "X11PRO Console"; Tasks: not autostart; Flags: deletevalue

[Run]
Filename: "{app}\X11PRO.exe"; Description: "{cm:LaunchProgram,X11PRO Console}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[Code]
const
  WebView2Client = 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  WebView2Url = 'https://developer.microsoft.com/microsoft-edge/webview2/#download';
  DotNetFullKey = 'Software\Microsoft\NET Framework Setup\NDP\v4\Full';
  DotNetUrl = 'https://dotnet.microsoft.com/download/dotnet-framework/net48';

function HasWebView2Runtime(): Boolean;
var
  Version: String;
begin
  Result := (RegQueryStringValue(HKLM32, WebView2Client, 'pv', Version) and
    (Version <> '') and (Version <> '0.0.0.0')) or
    (RegQueryStringValue(HKCU, WebView2Client, 'pv', Version) and
    (Version <> '') and (Version <> '0.0.0.0'));
end;

function HasDotNet(): Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM32, DotNetFullKey, 'Release', Release) and (Release >= 528040);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  DownloadUrl: String;
  ErrorCode: Integer;
begin
  Result := '';
  DownloadUrl := '';
  if not HasDotNet() then
  begin
    Result := CustomMessage('MissingDotNet') + #13#10 + DotNetUrl;
    DownloadUrl := DotNetUrl;
  end;
  if not HasWebView2Runtime() then
  begin
    if Result <> '' then Result := Result + #13#10#13#10;
    Result := Result + CustomMessage('MissingWebView') + #13#10 + WebView2Url;
    if DownloadUrl = '' then DownloadUrl := WebView2Url;
  end;

  if (DownloadUrl <> '') and not WizardSilent then
    if SuppressibleMsgBox(CustomMessage('OpenMicrosoft'), mbConfirmation, MB_YESNO, IDNO) = IDYES then
      ShellExec('open', DownloadUrl, '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;
