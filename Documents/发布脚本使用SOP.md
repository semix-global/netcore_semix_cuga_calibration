# 发布脚本使用 SOP

本文是 `Documents\Script\publish.ps1` 的操作规程, 按顺序执行即可完成一次发布. 参数含义, 复用判定, 统计口径等细节以 [发布脚本使用说明.md](发布脚本使用说明.md) 为准, 本文只写操作步骤, 验收标准与异常处置.

## 1. 适用范围

- 适用: 在 Windows 发布机上, 用 PowerShell 7 与 Inno Setup 6 发布指定 tag, 产出 `环境 × 机型` 全部组合的安装包与汇总报告.
- 不适用: 修改发布内容与打包规则. 这类改动要先改 `Build\Common.Build.props` 或 `Documents\Script\Cuga-Calibration-Solution-Release-Publisher.iss`, 单独验证后再走本文流程.

## 2. 前置检查

开始前逐项确认, 任一项不满足时先处理, 不要直接运行脚本.

| 检查项 | 要求 | 确认方式 |
| --- | --- | --- |
| 账户权限 | 能以管理员身份写 `C:\APPs` 与归档根目录 | 在目标目录新建并删除一个临时文件 |
| PowerShell | 7 及以上, 用 `pwsh` 启动 | `pwsh -v` |
| Inno Setup | 6.x, 存在 `C:\Program Files (x86)\Inno Setup 6\ISCC.exe` | 查看该路径 |
| .NET SDK | 能执行 `dotnet publish` 并构建 `net48` | `dotnet --list-sdks` |
| Git 与 SSH | `git`, `ssh` 均在 PATH, 能读取 `-RepositoryUrl` 指向的仓库 | `git ls-remote <仓库地址>` |
| 待发布 tag | 已推送到 `-RepositoryUrl` 指向的仓库, 且目标工程为 `net48` | 在仓库中确认 tag, 并确认 csproj 的 `TargetFramework` |
| 磁盘空间 | 4 个安装包, 体积以实测为准, 归档盘建议保留 5 GB 以上 | 查看磁盘可用空间 |
| 归档根 | 默认 `C:\APPs\Cuga-Calibration-Install`, 不能位于 `C:\APPs\Cuga-Calibration-Code` 内 | 确认 `-ReleaseOutputRoot` 取值 |
| 私钥自检 | 发布分支不包含私钥 | 在仓库执行 `git grep -n 'BEGIN OPENSSH PRIVATE KEY' -- '*.ps1' '*.cs' '*.iss' '*.json' '*.props' '*.targets' '*.csproj' '*.yml' '*.yaml' '*.xml'`, 无输出即通过 |

约定: base 仓库只读, 不向 base 推送分支或 tag. 测试或发布验证时, 用私有 fork 的地址覆盖 `-RepositoryUrl`, 并确保待发布 tag 已推送到该 fork.

私钥自检只扫描代码与配置文件; 仍包含内嵌私钥的历史 tag 不应作为发布源, 应先切换到已移除私钥的提交.

### 2.1 目标机运行前置

以下依赖不在安装包内, 目标机需要预先具备, 否则程序无法启动或模拟功能不可用.

| 依赖 | 适用环境 | 要求 |
| --- | --- | --- |
| Python 运行时 | RELEASE, SIMULATOR | `%LOCALAPPDATA%\Programs\Python\Python314\python314.dll` 存在, 即已安装 Python 3.14; 缺失时启动阶段直接失败 |
| Python 依赖库 | RELEASE, SIMULATOR | 按 `Sources\Cores\Core.Algorithm\Assets\Python\requirements.txt` 安装 numpy, scipy, pandas, matplotlib, scikit-optimize, scikit-learn |
| 模拟数据 | SIMULATOR | 安装目录的上一级存在 `Simulator\B3` 或 `B4`. 数据由 DVC 管理, 需在仓库执行 `dvc pull` 获取, B3 约 12 GB |
| 应用数据目录 | RELEASE, SIMULATOR | `appsettings.json` 中 `AppHomeDirectory` 默认 `D:\Nano\Cuga-Calibration`, 目标机需可写 |

- 模拟数据目录按进程工作目录解析, 从安装目录启动时对应 `{app}\..\Simulator`. 目录缺失或为空时, Refresh Cookie 会失败, 模拟相关流程不可用.
- Python 脚本本身已内嵌在 `Core.Algorithm.dll` 中, 不需要随安装包放 `.py` 文件; 需要准备的是 Python 运行时与依赖库.

## 3. 执行步骤

### 3.1 启动脚本

在仓库根目录执行:

```powershell
pwsh -NoProfile -File "Documents\Script\publish.ps1"
```

需要指定私钥, 归档根或强制重建时, 按需追加参数:

```powershell
pwsh -NoProfile -File "Documents\Script\publish.ps1" `
    -RepositoryUrl "ssh://git@192.168.0.28:23334/hanqi/netcore_semix_cuga_calibration.git" `
    -ReleaseOutputRoot "D:\Release\Cuga" `
    -SshKeyPath "$env:USERPROFILE\.ssh\id_ed25519" `
    -ForceRebuild
```

预期: 先打印 `Configuration Information` 段, 列出仓库地址, 克隆目录, 机型与环境, 随后进入 `Step 1`.

### 3.2 Step 1: 仓库准备

- 预期首行为 `Step 1: Clone repository and submodules...`.
- 首次运行会克隆到 `C:\APPs\Cuga-Calibration-Code`; 该目录已存在且 `remote.origin.url` 与 `-RepositoryUrl` 一致时复用.
- 复用时会执行 `git reset --hard` 与 `git clean -xdf`, 克隆内的本地修改与未跟踪产物会被丢弃. 不要把任何交付物放在该目录内.
- 出现 `Error: Failed to clone repository, stopping script` 时脚本以退出码 1 结束, 按第 5 节处理认证问题.

### 3.3 Step 2: 选择 tag

- 提示: `Select a tag by number or exact tag name (a tag is required)`.
- 输入列表序号, 或输入完整 tag 名. 直接回车会重新提示, 序号越界或 tag 不存在会给出红色提示并重试.
- 预期输出 `Release tag: <tag>, Version: <版本号>` 与 `Release output: <归档根>\<版本号>`.
- 版本号是 tag 去掉前导 `v` 或 `V` 后的值, 归档目录按版本号创建, 同版本重跑会覆盖同名文件.

### 3.4 Step 3: 选择组合

- 预期输出 `Step 3: Select release combinations...`.
- 组合固定为 `RELEASE/SIMULATOR × B3/B4` 共 4 个, 目标框架固定 `net48`, 不再询问 TFM.

### 3.5 Step 4: 选择组合并执行

- 先提示 `Package all 4 combinations? (Y/n)`.
- 回车或 `y`: 执行全部组合.
- `n`: 进入逐组合确认, 每个组合提示 `[i/4] Publish <环境> / <机型>? (Y/n, default Y)`, 回车或 `y` 执行, `n` 跳过.
- 每个执行中的组合输出 `===== 环境 / 机型 =====`, 随后打印 `DefineConstants: ...`, `Package content statistics` 与 `Inno Setup Parameters`.
- 发布前打印的 `DefineConstants` 必须包含机型与 `RELEASE`, 模拟器组合还必须包含 `SIMULATOR`; 缺失时该组合在 `Publish` 阶段失败.
- 命中复用时输出 `Reused existing installer: <路径>`, 跳过发布与打包.
- 输出 `existing installer ignored: <原因>` 表示该组合将重建, 原因可能是 `build info missing`, `build info invalid`, `iss template changed` 等, 属正常提示, 记录原因即可.
- 单个组合失败时输出 `Failed: <组合> at stage <Publish 或 Installer> - <错误摘要>`, 脚本继续处理下一个组合.

### 3.6 结束与退出码

- 全部组合结束后打印汇总表, 并在归档目录写入 `release-summary-<yyyyMMdd-HHmmss>.md`.
- 输出 `All operations completed!` 且退出码为 0: 全部成功或复用.
- 输出 `Completed with N failed combination(s).` 且退出码为 1: 存在失败组合, 按第 5 节处理.
- 控制台表格整表 68 列, 窗口宽度不足时先调宽到 80 列以上再运行, 避免换行错位.

## 4. 验收标准

| 检查项 | 标准 |
| --- | --- |
| 汇总结果 | 控制台与汇总 md 中无 `失败` 行, 或失败已逐条确认原因并重跑通过 |
| 安装包数量 | 归档目录下每个选中组合各一个 `Cuga-Calibration-<环境>-<机型>-Setup-<版本号>.exe` |
| 复用元数据 | 每个安装包同目录存在同名 `.buildinfo.json`; 隐藏文件, 需 `Get-ChildItem -Force` 查看 |
| 汇总报告 | 归档目录存在本次的 `release-summary-*.md`, 表头中的 tag, 版本, 组合与本次一致 |
| 体积量级 | 以首次实测为准并记录; 异常偏大时先核对 7.3 节的排除规则 |
| 安装冒烟 | 任选一个安装包安装, 结束页不提示重启; `{app}` 下主程序可启动 |
| 内容抽查 | 任一环境: `{app}\Assets\Data` 为全量, 包含 `InitData.xlsx` 与各数据子目录; `{app}\Assets\Document\MarkDown\ADS\PressureGains.md` 存在 |
| 文档抽查 | `{app}\README.md` 存在, About 窗口的 Update Document 能打开该文件 |
| SIMULATOR 模拟功能 | 在 `{app}\..\Simulator` 放好 `B3` 或 `B4` 后, Refresh Cookie 成功, 模拟相关工具可正常读取数据 |
| 升级验收 | 先安装上一版本同组合安装包, 再安装本次产物: 应用和功能中同组合只保留一个条目, 安装目录沿用上次位置, 显示版本为本次 tag |
| 旧包迁移验收 | 只有旧脚本 (随机 AppId) 产物的机器: 先卸载旧条目再安装, 安装后同组合只保留一个条目 |

体积量级为既有实测参考, 首次发布后以实测体积为准.

## 5. 异常处置

| 现象 | 处置 |
| --- | --- |
| 克隆失败或认证被拒 | 确认 `ssh -T` 可通; 或改用 `-SshKeyPath` / 环境变量 `SEMIX_SSH_KEY` 显式指定私钥 |
| 主机密钥未记录而中断 | 人工确认并接受目标主机密钥; 仅在受控临时环境才使用 `-AllowInsecureHostKey` |
| tag 列表中没有目标 tag | 确认 tag 已推送到 `-RepositoryUrl` 指向的仓库 |
| `stage Publish` 失败 | 看该组合上方 `dotnet publish` 输出. 若提示 `DefineConstants` 缺少符号, 先确认 tag 的 csproj 为 `net48`, 且 `Sources\Directory.Build.props` 仍按 `Release-<机型>` 追加机型符号与 `RELEASE`; 否则常见原因是 SDK 不匹配或 net48 引用程序集缺失 |
| `stage Installer` 失败 | 检查 `ISCC.exe` 是否存在, 归档盘空间, 以及发布输出是否完整 |
| 退出码 1 | 查看汇总表的失败详情, 修复后原命令重跑; 成功组合会复用, 不会重复打包 |
| 需要无条件全部重建 | 追加 `-ForceRebuild`, 忽略已有安装包与 sidecar |
| 覆盖安装后仍看到带 TFM 的旧快捷方式 | 历史安装包残留, 手工删除旧快捷方式即可 |
| 安装后启动即失败, 提示 Python 相关校验错误 | 检查目标机的 `%LOCALAPPDATA%\Programs\Python\Python314\python314.dll` 是否存在, 以及 requirements.txt 中的依赖库是否齐全 |
| SIMULATOR 安装后 Refresh Cookie Failed | 检查 `{app}\..\Simulator` 是否存在且有 `B3` 或 `B4` 子目录; 数据需用 `dvc pull` 另行获取 |
| 安装后 About 的 Update Document 打不开 | 检查 `{app}\README.md` 是否存在; 该文件由发布输出的根目录通配条目带入 |

## 6. 重跑, 复用与归档

- 同版本重跑会覆盖同名安装包与汇总 md, 不追加时间戳后缀.
- 默认开启复用: 安装包存在, 且 sidecar 中的 tag 名, tag 指向的 commit, `.iss` 模板 SHA256, 版本号, 环境, 机型, ISCC 版本与安装包字节数全部与本次一致时, 该组合跳过发布与打包.
- 修改过 `.iss` 模板会导致模板 SHA256 变化, 相关组合自动按 `iss template changed` 重建, 不需要手工删除旧 sidecar.
- sidecar 带隐藏属性, 手工删除时必须用 `Remove-Item -Force` 或先在资源管理器中开启"显示隐藏的项目". 不要手工编辑其中的数值.
- 打包失败不会留下"新安装包 + 旧元数据"的组合, 下次运行会自动重建该组合.
- 交付归档时保留安装包与对应 sidecar, 便于后续同版本重跑复用; 汇总 md 一并归档.
- SIMULATOR 安装包不含 `Simulator` 模拟数据, 交付时需同时说明数据获取方式 (`dvc pull`) 与目标机放置位置 (`{app}\..\Simulator`).
- 发布输出目录 `Sources\Cuga-Calibration-Solution\bin\publish\...` 位于克隆内, 每次运行都会被清理, 不能作为交付位置.

## 7. 附录

### 7.1 组合矩阵

| 维度 | 当前取值 | 维护位置 |
| --- | --- | --- |
| 环境 | `RELEASE`, `SIMULATOR` | `publish.ps1` 中 `$Environments` |
| 机型 | `B3`, `B4` | `publish.ps1` 中 `$Models` |

按当前取值共 4 个组合, 生成顺序为环境优先, 机型其次. 目标框架固定 `net48`, 不作为组合维度.

### 7.2 产物位置

| 产物 | 路径 |
| --- | --- |
| 安装包 | `<归档根>\<版本号>\Cuga-Calibration-<环境>-<机型>-Setup-<版本号>.exe` |
| 复用元数据 | 安装包同目录的同名 `.buildinfo.json` |
| 汇总 md | `<归档根>\<版本号>\release-summary-<yyyyMMdd-HHmmss>.md` |
| 发布输出 | `C:\APPs\Cuga-Calibration-Code\Sources\Cuga-Calibration-Solution\bin\publish\<环境>\<机型>` |

### 7.3 打包内容规则

| 排除项 | 原因 |
| --- | --- |
| `*.dylib`, `*.so` | macOS/Linux 原生库, Windows 运行不需要 |

- 两种环境打包内容一致, `Assets\Data` 全量打包, 不再按环境裁剪.
- 源码中以磁盘文件方式读取的 `Assets` 资源只有 `Assets\Document\MarkDown\**`, 两种环境都会打包.
- `Simulator\B3` 与 `Simulator\B4` 是 SIMULATOR 的模拟数据, 由 DVC 管理, 不进入 Git 内容, 也不在打包规则范围内, 需按 2.1 单独部署.

统计行 `Package content statistics` 的 `To package` 数值应与安装包实际内容一致; 两者不符时先检查 `.iss` 的 `MyAppExcludes` 与 `publish.ps1` 的 `Get-PackageContentStatistics` 是否同步.

### 7.4 旧版本兼容矩阵与迁移

能否覆盖升级只看已安装条目的 AppId, 不看版本号. 四个组合的固定值:

| 组合 | AppId | 卸载键 |
| --- | --- | --- |
| RELEASE / B3 | `{8dbe87c9-33d9-7bd7-87a5-6eab9d7b036c}` | `{8dbe87c9-33d9-7bd7-87a5-6eab9d7b036c}_is1` |
| RELEASE / B4 | `{c6738286-0a82-c287-27c2-b2875b5fca69}` | `{c6738286-0a82-c287-27c2-b2875b5fca69}_is1` |
| SIMULATOR / B3 | `{ad4e6f2d-35de-bfea-bb9f-0992ca6ac63e}` | `{ad4e6f2d-35de-bfea-bb9f-0992ca6ac63e}_is1` |
| SIMULATOR / B4 | `{36120680-4841-7f1b-fd85-98fa128fe32a}` | `{36120680-4841-7f1b-fd85-98fa128fe32a}_is1` |

- 卸载键 AppId 与上表一致: 直接安装新版, 会识别为升级.
- 卸载键 AppId 为随机 GUID: 先卸载旧条目再安装, 否则新旧并存.
- 旧 TEST 环境安装包不再发布, 直接卸载.
- 目标机旧条目核对与操作步骤见 [发布脚本使用说明.md](发布脚本使用说明.md) 第 10 节.