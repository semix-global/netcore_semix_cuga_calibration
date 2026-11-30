; Cuga-Calibration-Solution 发布安装包模板(单一模板, 参数化)
; 由 publish.ps1 通过 ISCC 的 /D 宏传入环境, 机型, 版本等参数.
; 宏名与脚本 issParams 一一对应, 修改任一侧需同步.

#define MyAppPublisher "My Company, Inc."
#define MyAppURL "https://www.example.com/"
#define MyAppExeName "Cuga-Calibration-Solution.exe"
#define MyAppAssocExt ".myp"

#ifndef MyAppVersion
#define MyAppVersion "2.1.0.08221"
#endif

#ifndef EnvironmentMode
#define EnvironmentMode "RELEASE"
#endif

#ifndef ModelMode
#define ModelMode "B3"
#endif

; AppId 正常情况下由 publish.ps1 按 环境+机型 派生后通过 /D 传入, 同一组合重装可识别为升级.
; 兜底值仅用于手工直编: 由项目名与两个组合维度拼接, 不同组合互不覆盖, 同一组合保持稳定.
; Inno 允许 AppId 使用非 GUID 字符串, 但不能为空, 且同一应用必须始终一致.
#ifndef AppId
#define AppId "Cuga-Calibration-Solution-" + EnvironmentMode + "-" + ModelMode
#endif

; 兜底值需与 publish.ps1 的克隆目录一致; 手工直编时该目录必须已存在, 否则 ISCC 会报找不到源文件.
#ifndef MyAppPublishPath
#define MyAppPublishPath "C:\APPs\Cuga-Calibration-Code"
#endif

#ifndef CsprojOutputName
#define CsprojOutputName "Sources\Cuga-Calibration-Solution\bin\publish\RELEASE\B3"
#endif

#ifndef InstallerExeOutPutPath
#define InstallerExeOutPutPath "{#MyAppPublishPath}\Installer"
#endif

; 打包内容排除规则: 两种环境打包内容一致, 只排除 Windows 上不会加载的 macOS/Linux 原生库.
; Excludes 的 * 通配符会匹配路径分隔符, 与目录层级无关.
; 本规则需与 publish.ps1 中 Get-PackageContentStatistics 的统计口径保持一致.
#ifndef MyAppExcludes
#define MyAppExcludes "*.dylib,*.so"
#endif

; 应用名同时包含环境与机型, 避免同机型不同环境的安装互相覆盖
#define MyAppName "Cuga-Calibration-Solution-" + EnvironmentMode + "-" + ModelMode
#define MyAppAssocName MyAppName + " File"
#define MyAppAssocKey StringChange(MyAppAssocName, " ", "") + MyAppAssocExt

[Setup]
; NOTE: The value of AppId uniquely identifies this application. Do not use the same AppId value in installers for other applications.
; (To generate a new GUID, click Tools | Generate GUID inside the IDE.)
AppId={#AppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
;AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName=C:\APPs\Cuga-Calibration\{#MyAppName}\Cuga-Calibration-{#EnvironmentMode}-{#ModelMode}-{#MyAppVersion}
DisableDirPage=yes
UninstallDisplayIcon={app}\{#MyAppExeName}
; "ArchitecturesAllowed=x64compatible" specifies that Setup cannot run
; on anything but x64 and Windows 11 on Arm.
ArchitecturesAllowed=x64compatible
; "ArchitecturesInstallIn64BitMode=x64compatible" requests that the
; install be done in "64-bit mode" on x64 or Windows 11 on Arm,
; meaning it should use the native 64-bit Program Files directory and
; the 64-bit view of the registry.
ArchitecturesInstallIn64BitMode=x64compatible
ChangesAssociations=yes
DisableProgramGroupPage=yes
; Uncomment the following line to run in non administrative install mode (install for current user only).
;PrivilegesRequired=lowest
OutputDir={#InstallerExeOutPutPath}
OutputBaseFilename=Cuga-Calibration-{#EnvironmentMode}-{#ModelMode}-Setup-{#MyAppVersion}
SolidCompression=yes
WizardStyle=modern
; 安装结束后会自动启动程序, 见 [Run] 段. 默认 RestartIfNeededByRun=yes 时, 只要该程序
; 通过 MoveFileEx 等方式排入待重启的文件替换, Setup 就会在结束页提示需要重启电脑.
; 安装本身不依赖重启, 排入的替换由 Windows 在下次重启时完成, 因此关闭该检测.
RestartIfNeededByRun=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; 主 exe 已包含在下面的 CsprojOutputName 通配条目中, 不再单独列出, 避免同一文件被打包两次
Source: "{#MyAppPublishPath}\Dependencies\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "{#MyAppExcludes}"
Source: "{#MyAppPublishPath}\{#CsprojOutputName}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "{#MyAppExcludes}"
; NOTE: Don't use "Flags: ignoreversion" on any shared system files

[Registry]
Root: HKA; Subkey: "Software\Classes\{#MyAppAssocExt}\OpenWithProgids"; ValueType: string; ValueName: "{#MyAppAssocKey}"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\{#MyAppAssocKey}"; ValueType: string; ValueName: ""; ValueData: "{#MyAppAssocName}"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\{#MyAppAssocKey}\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"
Root: HKA; Subkey: "Software\Classes\{#MyAppAssocKey}\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""""

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent