# =============================================================================
# Cuga-Calibration-Solution 发布脚本
# 运行环境: PowerShell 7 (pwsh), 不支持 Windows PowerShell 5.1
# 用法: pwsh -NoProfile -File "Documents\Script\publish.ps1"
# 产物矩阵: 环境(RELEASE/SIMULATOR) x 机型(B3/B4), 固定 net48
# 脚本自身与脚本写出的文件统一使用 UTF-8 无 BOM 编码
# =============================================================================

[CmdletBinding()]
param(
    # 克隆源地址, 默认指向 semix 官方仓库; 验证 fork 上的 tag 时传入该 fork 的 SSH 地址
    [string]$RepositoryUrl = "ssh://git@192.168.0.28:23334/semix/software/calibrationui/netcore_semix_cuga_calibration.git",

    # 安装包与汇总的归档根目录, 实际写入 <根>\<版本号>; 可改为其他盘或 UNC 路径
    [string]$ReleaseOutputRoot = "C:\APPs\Cuga-Calibration-Install",

    # SSH 私钥路径; 也可通过环境变量 SEMIX_SSH_KEY 提供, 两者都没提供时脚本报错退出
    [string]$SshKeyPath = '',

    # 显式关闭 SSH 主机密钥校验, 存在中间人风险, 仅在受控的临时环境使用
    [switch]$AllowInsecureHostKey,

    # 忽略已有安装包与 sidecar 元数据, 强制重新发布与打包
    [switch]$ForceRebuild
)

if ($PSVersionTable.PSVersion.Major -lt 7) {
    Write-Host "Error: PowerShell 7 or later is required. Please run this script with 'pwsh' instead of 'powershell'." -ForegroundColor Red
    exit 1
}

# 控制台统一使用 UTF-8 无 BOM: dotnet 与 MSBuild 在输出被管道接管时按 UTF-8 写字节,
# 若仍按控制台默认代码页 936 解码, 其中文输出会乱码
$utf8NoBomEncoding = [System.Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = $utf8NoBomEncoding
[Console]::InputEncoding = $utf8NoBomEncoding
$OutputEncoding = $utf8NoBomEncoding

$ErrorActionPreference = 'Stop'
# 原生命令的非零退出码由脚本显式检查, 不转换为 PowerShell 异常
$PSNativeCommandUseErrorActionPreference = $false

$TargetPath = "C:\APPs\Cuga-Calibration-Code"
$TargetProjectName = "Cuga-Calibration-Solution"
$CsprojRelativePath = "Sources\$TargetProjectName\$TargetProjectName.csproj"
$RepositoryPath = $TargetPath
$InstallerExeOutPutPath = ''
$SdkPath = "dotnet"
$InnoSetupName = "Inno Setup 6"
$IssTemplateName = "Cuga-Calibration-Solution-Release-Publisher.iss"
$RuntimeIdentifier = "win-x64"

# 机型维度: 新增机型只改这里, 配置后缀 Release-<机型> 由 Sources\Directory.Build.props 解析
$Models = @('B3', 'B4')
# 环境维度: 只影响 SIMULATOR 编译符号, 两种环境打包内容一致
$Environments = @('RELEASE', 'SIMULATOR')
# 固定目标框架: 工程只面向 net48, 不再作为发布组合维度
$TargetFramework = 'net48'

# 归档根不能位于发布克隆内: 每次运行都会执行 git clean -xdf, 会把其中的安装包一起删除
try {
    $normalizedTargetPath = [System.IO.Path]::GetFullPath($TargetPath).TrimEnd('\')
    $normalizedReleaseOutputRoot = [System.IO.Path]::GetFullPath($ReleaseOutputRoot).TrimEnd('\')
}
catch {
    Write-Host "Error: -ReleaseOutputRoot is not a valid path: $ReleaseOutputRoot" -ForegroundColor Red
    exit 1
}

if (($normalizedReleaseOutputRoot + '\').StartsWith($normalizedTargetPath + '\', [System.StringComparison]::OrdinalIgnoreCase)) {
    Write-Host "Error: -ReleaseOutputRoot must not point inside the release clone directory '$TargetPath'." -ForegroundColor Red
    exit 1
}

Write-Host "Configuration Information:" -ForegroundColor Cyan
Write-Host "Repository URL: $RepositoryUrl" -ForegroundColor Yellow
Write-Host "Target Path: $TargetPath" -ForegroundColor Yellow
Write-Host "Models: $($Models -join ', ')" -ForegroundColor Yellow
Write-Host "Environments: $($Environments -join ', ')" -ForegroundColor Yellow
Write-Host "Target framework: $TargetFramework" -ForegroundColor Yellow
Write-Host ""

function Write-Utf8NoBom {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path,

        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$Content
    )

    $directory = Split-Path -Path $Path -Parent
    if ([string]::IsNullOrWhiteSpace($directory) -eq $false -and (Test-Path -Path $directory -PathType Container) -eq $false) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
    }

    $utf8NoBom = [System.Text.UTF8Encoding]::new($false)
    [System.IO.File]::WriteAllText($Path, $Content, $utf8NoBom)
}

function Write-ExecutingCommand {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Command,

        [Parameter(Mandatory = $true)]
        [string[]]$Arguments
    )

    $display = $Command
    foreach ($argument in $Arguments) {
        $display += " $argument"
    }

    Write-Host "Executing: $display" -ForegroundColor Yellow
}

# =============================================================================
# Step 1: 配置 SSH 凭据并克隆仓库
# =============================================================================
function Clone-Repository {
    param(
        [Parameter(Mandatory = $true)]
        [string]$RepositoryUrl,

        [Parameter(Mandatory = $true)]
        [string]$TargetPath,

        # SSH 私钥路径; 为空时回退到环境变量 SEMIX_SSH_KEY
        [AllowEmptyString()]
        [string]$SshKeyPath = '',

        # 显式关闭 SSH 主机密钥校验
        [switch]$AllowInsecureHostKey = $false,

        [switch]$ForceClone = $false
    )

    # 私钥不内嵌在脚本中: 显式提供时通过 GIT_SSH_COMMAND 指定, 未提供时复用机器既有 SSH 配置
    $resolvedKeyPath = $SshKeyPath
    if ([string]::IsNullOrWhiteSpace($resolvedKeyPath)) {
        $resolvedKeyPath = $env:SEMIX_SSH_KEY
    }

    $isKeyProvided = [string]::IsNullOrWhiteSpace($resolvedKeyPath) -eq $false
    $sshArguments = @()
    if ($isKeyProvided) {
        if ((Test-Path -LiteralPath $resolvedKeyPath -PathType Leaf) -eq $false) {
            Write-Host "Error: SSH key file not found: $resolvedKeyPath" -ForegroundColor Red
            return $false
        }

        $resolvedKeyPath = (Resolve-Path -LiteralPath $resolvedKeyPath).Path
        $gitKeyPath = $resolvedKeyPath -replace '\\', '/'
        $sshArguments += @("-i '$gitKeyPath'", '-o IdentitiesOnly=yes')
    }

    if ($AllowInsecureHostKey) {
        # 仅在显式开启时放宽校验, 存在中间人风险
        $sshArguments += '-o StrictHostKeyChecking=no'
        Write-Host "Warning: SSH host key verification is disabled by -AllowInsecureHostKey." -ForegroundColor Yellow
    }

    Write-Host ""
    if ($sshArguments.Count -gt 0) {
        # 仅在显式提供私钥或显式放宽主机校验时接管 SSH, 其余情况交给系统既有配置
        $env:GIT_SSH_COMMAND = 'ssh ' + ($sshArguments -join ' ')
        Write-Host "SSH environment configured successfully!" -ForegroundColor Green
        if ($isKeyProvided) {
            Write-Host "Key path: $resolvedKeyPath" -ForegroundColor Cyan
        }
    }
    else {
        Write-Host "No -SshKeyPath or SEMIX_SSH_KEY provided, using the machine's existing SSH configuration." -ForegroundColor Cyan
        Write-Host "If authentication fails, configure ssh-agent or ~/.ssh/config, or pass -SshKeyPath explicitly." -ForegroundColor Cyan
    }

    Write-Host "Checking repository status..." -ForegroundColor Cyan
    $repoExists = $false
    $shouldClone = $false

    if (Test-Path -Path $TargetPath -PathType Container) {
        Write-Host "Target directory exists: $TargetPath" -ForegroundColor Green

        $gitDir = Join-Path -Path $TargetPath -ChildPath ".git"
        if (Test-Path -Path $gitDir -PathType Container) {
            try {
                Set-Location -Path $TargetPath
                $currentRemote = git config --get remote.origin.url 2>$null

                if ($currentRemote -eq $RepositoryUrl) {
                    Write-Host "Repository already exists with correct remote URL" -ForegroundColor Green
                    $repoExists = $true
                }
                else {
                    Write-Host "Directory exists but remote URL mismatch" -ForegroundColor Yellow
                    Write-Host "Expected: $RepositoryUrl" -ForegroundColor Yellow
                    Write-Host "Found: $currentRemote" -ForegroundColor Yellow
                    $shouldClone = $true
                }
            }
            catch {
                Write-Host "Error checking repository status: $($_.Exception.Message)" -ForegroundColor Yellow
                $shouldClone = $true
            }
        }
        else {
            Write-Host "Directory exists but is not a git repository" -ForegroundColor Yellow
            $shouldClone = $true
        }
    }
    else {
        Write-Host "Target directory does not exist: $TargetPath" -ForegroundColor Yellow
        $shouldClone = $true
    }

    if ($ForceClone) {
        Write-Host "Force clone requested, will remove existing directory..." -ForegroundColor Yellow
        $shouldClone = $true
    }

    if ($shouldClone) {
        Write-Host "Preparing to clone repository..." -ForegroundColor Green

        if (Test-Path -Path $TargetPath -PathType Container) {
            Write-Host "Removing existing directory..." -ForegroundColor Yellow

            # 先离开待删除目录, 再校验解析后的路径与预期一致, 避免误删其他目录
            $resolvedTargetPath = (Resolve-Path -LiteralPath $TargetPath).Path
            if ($resolvedTargetPath -ne $TargetPath) {
                Write-Host "Error: Refusing to remove '$resolvedTargetPath' because it does not match '$TargetPath'." -ForegroundColor Red
                return $false
            }

            Set-Location -Path (Split-Path -Path $TargetPath -Parent)
            Remove-Item -Path $TargetPath -Recurse -Force
        }

        $parentDir = Split-Path -Path $TargetPath -Parent
        if ((Test-Path -Path $parentDir -PathType Container) -eq $false) {
            New-Item -ItemType Directory -Path $parentDir -Force | Out-Null
        }

        try {
            Write-Host "Cloning repository $RepositoryUrl to $TargetPath ..." -ForegroundColor Green

            if ((Test-Path -Path $TargetPath -PathType Container) -eq $false) {
                Write-Host "Creating target directory $TargetPath ..." -ForegroundColor Yellow
                New-Item -ItemType Directory -Path $TargetPath -Force | Out-Null
            }

            git clone --recursive $RepositoryUrl $TargetPath | Out-Host

            if ($LASTEXITCODE -eq 0) {
                Write-Host "Successfully cloned repository to $TargetPath" -ForegroundColor Green
                $repoExists = $true
            }
            else {
                Write-Host "Error: Clone operation failed, Git returned code: $LASTEXITCODE" -ForegroundColor Red
                Write-Host "Hint: if this is an authentication failure, make sure this machine already has SSH access to the repository" -ForegroundColor Yellow
                Write-Host "      through ssh-agent, ~/.ssh/config or the default key, or pass -SshKeyPath / set SEMIX_SSH_KEY explicitly." -ForegroundColor Yellow
                Write-Host "      See Documents/发布脚本使用说明.md, section '2. 运行方式' -> '凭据来源与安全说明'." -ForegroundColor Yellow
                return $false
            }
        }
        catch {
            Write-Host "Error: Exception occurred during cloning - $($_.Exception.Message)" -ForegroundColor Red
            return $false
        }
    }
    else {
        Write-Host "Using existing repository" -ForegroundColor Green
    }

    Set-Location -Path $TargetPath

    if ($repoExists) {
        try {
            Write-Host "Executing Git cleanup commands..." -ForegroundColor Green

            Write-Host "Executing: git reset --hard" -ForegroundColor Yellow
            git reset --hard | Out-Host
            if ($LASTEXITCODE -ne 0) {
                Write-Host "Warning: git reset --hard failed with code: $LASTEXITCODE" -ForegroundColor Yellow
            }

            Write-Host "Executing: git clean -xdf" -ForegroundColor Yellow
            git clean -xdf | Out-Host
            if ($LASTEXITCODE -ne 0) {
                Write-Host "Warning: git clean -xdf failed with code: $LASTEXITCODE" -ForegroundColor Yellow
            }

            Write-Host "Git cleanup commands completed" -ForegroundColor Green
        }
        catch {
            Write-Host "Warning: Error occurred during Git cleanup - $($_.Exception.Message)" -ForegroundColor Yellow
        }
    }

    return $true
}

# =============================================================================
# Step 2: 选择并检出 Tag
# =============================================================================
function Select-ReleaseTag {
    param(
        [Parameter(Mandatory = $true)]
        [string]$RepositoryPath
    )

    Set-Location -Path $RepositoryPath

    Write-Host "Fetching tags..." -ForegroundColor Yellow
    # --force 保证远端被重指的 tag 能更新到本地, 否则 fetch 会拒绝更新已存在的 tag
    git fetch --all --tags --prune --force | Out-Host
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Warning: Failed to fetch tags, falling back to local tags" -ForegroundColor Yellow
    }

    $availableTags = @(git tag -l --sort=-creatordate)
    if ($availableTags.Count -eq 0) {
        throw "No git tags found in '$RepositoryPath'. A tag is required to determine the release version."
    }

    $pageSize = 30
    $displayCount = [Math]::Min($pageSize, $availableTags.Count)

    Write-Host ""
    Write-Host "Available tags (newest first):" -ForegroundColor Yellow
    for ($i = 0; $i -lt $displayCount; $i++) {
        Write-Host ("  {0,3}) {1}" -f ($i + 1), $availableTags[$i]) -ForegroundColor Cyan
    }
    if ($availableTags.Count -gt $displayCount) {
        Write-Host ("  ... and {0} more tag(s)" -f ($availableTags.Count - $displayCount)) -ForegroundColor Gray
    }

    while ($true) {
        $selection = Read-Host "Select a tag by number or exact tag name (a tag is required)"

        if ([string]::IsNullOrWhiteSpace($selection)) {
            Write-Host "A tag must be selected before publishing." -ForegroundColor Red
            continue
        }

        $trimmed = $selection.Trim()

        if ($trimmed -match '^\d+$') {
            $index = [int]$trimmed
            if ($index -ge 1 -and $index -le $displayCount) {
                return $availableTags[$index - 1]
            }

            Write-Host "Invalid number '$trimmed', expected 1-$displayCount." -ForegroundColor Red
            continue
        }

        if ($availableTags -contains $trimmed) {
            return $trimmed
        }

        Write-Host "Tag '$trimmed' is not in the local tag list." -ForegroundColor Red
    }
}

function Get-NormalizedVersion {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Tag
    )

    # Tag 形如 2.5.3.0603 或 v2.5.3.0603, 去掉前缀 v 后直接作为 Inno 的 AppVersion
    $version = $Tag.Trim() -replace '^[vV]', ''
    if ([string]::IsNullOrWhiteSpace($version)) {
        throw "Tag '$Tag' cannot be normalized to a version string."
    }

    return $version
}

function Set-ReleaseTag {
    param(
        [Parameter(Mandatory = $true)]
        [string]$RepositoryPath,

        [Parameter(Mandatory = $true)]
        [string]$TagName
    )

    Set-Location -Path $RepositoryPath

    Write-Host "Checking out tag: $TagName" -ForegroundColor Green
    git checkout $TagName | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to checkout tag '$TagName', Git returned code: $LASTEXITCODE"
    }

    $currentCommit = git rev-parse --short HEAD 2>$null
    if ($LASTEXITCODE -eq 0) {
        Write-Host "Current commit: $currentCommit" -ForegroundColor Cyan
    }

    Write-Host "Updating submodules..." -ForegroundColor Cyan
    git submodule update --init --recursive | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to update submodules, Git returned code: $LASTEXITCODE"
    }
}

# =============================================================================
# Step 3: 发布
# =============================================================================
function Get-PublishRelativePath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Environment,

        [Parameter(Mandatory = $true)]
        [string]$Model
    )

    return "Sources\$TargetProjectName\bin\publish\$Environment\$Model"
}

function Get-IntermediateOutputPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Environment,

        [Parameter(Mandatory = $true)]
        [string]$Model
    )

    # 传标准属性 IntermediateOutputPath, 为每个组合隔离中间产物, 避免增量编译复用同一 obj;
    # 相对路径由 MSBuild 按各工程目录解析, 不同工程不会共用同一目录
    return "bin\obj\publish\$Environment-$Model\"
}

function Get-StableAppId {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Environment,

        [Parameter(Mandatory = $true)]
        [string]$Model
    )

    # AppId 必须对同一环境/机型稳定, Inno 才能把重装识别为升级;
    # 不同组合必须不同, 否则会互相覆盖. 不使用全局固定 GUID.
    # 种子中的 net48 固定不变: 本脚本与 TFM 维度期间的 net48 测试包使用同一 AppId, 可覆盖升级;
    # 仍使用随机 AppId 的旧包 (develop 旧脚本产物) 无法识别为升级, 升级前需先卸载.
    $seed = "$TargetProjectName|$Environment|$Model|$TargetFramework"
    $sha256 = [System.Security.Cryptography.SHA256]::Create()
    try {
        $hash = $sha256.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($seed))
    }
    finally {
        $sha256.Dispose()
    }

    $guidText = [System.Guid]::new([byte[]]($hash[0..15])).ToString()

    # 返回两个左花括号加一个右花括号, 由 .iss 的 AppId={#AppId} 展开为 Inno 要求的 {{guid} 形式
    return "{{$guidText}"
}

function Test-RequiredDefineConstants {
    param(
        [Parameter(Mandatory = $true)]
        [string]$CsprojPath,

        [Parameter(Mandatory = $true)]
        [string]$Model,

        [switch]$IsSimulator
    )

    # 只求值不构建, 读取 Directory.Build.props 追加后的最终编译符号;
    # 符号缺失时尽早失败, 避免 SIMULATOR 产物不带 SIMULATOR 符号
    $arguments = @(
        'msbuild',
        $CsprojPath,
        '-nologo',
        '-getProperty:DefineConstants',
        "-p:Configuration=Release-$Model"
    )

    $output = & $SdkPath @arguments 2>$null
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to evaluate DefineConstants for Release-$Model, dotnet msbuild returned code $LASTEXITCODE"
    }

    # 只查询一个属性时 dotnet 直接输出属性值, 不输出 JSON
    $defineConstants = (($output | ForEach-Object { $_.Trim() }) -join ';').Trim(';')
    $symbols = @($defineConstants -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_ })

    $requiredSymbols = @($Model, 'RELEASE')
    if ($IsSimulator) {
        $requiredSymbols += 'SIMULATOR'
    }

    foreach ($requiredSymbol in $requiredSymbols) {
        if ($symbols -notcontains $requiredSymbol) {
            throw "DefineConstants for Release-$Model does not contain '$requiredSymbol'. Current symbols: $defineConstants"
        }
    }

    Write-Host "DefineConstants: $defineConstants" -ForegroundColor Cyan
}

function Write-AssemblyVersionFile {
    param(
        [Parameter(Mandatory = $true)]
        [string]$OutputPath,

        [Parameter(Mandatory = $true)]
        [string]$Environment,

        [Parameter(Mandatory = $true)]
        [string]$Model
    )

    $versionInfoFile = Join-Path -Path $OutputPath -ChildPath "AssemblyVersions.json"
    $versionInfo = @()

    $publishedFiles = @(Get-ChildItem -Path $OutputPath -File -Recurse)
    if ($publishedFiles.Count -eq 0) {
        Write-Host "Warning: No published files found in $OutputPath" -ForegroundColor Yellow
        return
    }

    $dllFiles = @($publishedFiles | Where-Object { $_.Extension -eq ".dll" })
    $exeFiles = @($publishedFiles | Where-Object { $_.Extension -eq ".exe" })
    $allAssemblies = @($dllFiles + $exeFiles)

    foreach ($file in $allAssemblies) {
        $assemblyInfo = $null
        try {
            $assemblyInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($file.FullName)
        }
        catch {
            $assemblyInfo = $null
        }

        $assemblyFullName = $null
        $assemblyVersion = $null
        $productVersion = $null
        $company = $null
        $description = $null
        if ($null -ne $assemblyInfo) {
            $assemblyFullName = $assemblyInfo.FullName
            $assemblyVersion = $assemblyInfo.FileVersion
            $productVersion = $assemblyInfo.ProductVersion
            $company = $assemblyInfo.CompanyName
            $description = $assemblyInfo.FileDescription
        }

        $versionInfo += [PSCustomObject]@{
            FileName         = $file.Name
            FullPath         = $file.FullName
            AssemblyFullName = $assemblyFullName
            AssemblyVersion  = $assemblyVersion
            ProductVersion   = $productVersion
            Company          = $company
            Description      = $description
            SizeBytes        = $file.Length
            SizeKB          = [Math]::Round($file.Length / 1KB, 2)
            SizeMB          = [Math]::Round($file.Length / 1MB, 2)
            LastModified    = $file.LastWriteTime.ToString("yyyy-MM-ddTHH:mm:ss")
            LastModifiedUTC = $file.LastWriteTimeUtc.ToString("yyyy-MM-ddTHH:mm:ss")
        }
    }

    $jsonOutput = [PSCustomObject]@{
        Metadata = [PSCustomObject]@{
            GeneratedAt     = Get-Date -Format "yyyy-MM-ddTHH:mm:ss"
            ProjectName     = $TargetProjectName
            Configuration   = "Release-$Model"
            Environment     = $Environment
            Model           = $Model
            Framework       = $TargetFramework
            Runtime         = $RuntimeIdentifier
            TotalFiles      = $publishedFiles.Count
            AssemblyCount   = $versionInfo.Count
            DLLCount        = $dllFiles.Count
            ExecutableCount = $exeFiles.Count
        }
        Assemblies = $versionInfo | Sort-Object FileName
    }

    $jsonContent = $jsonOutput | ConvertTo-Json -Depth 10
    Write-Utf8NoBom -Path $versionInfoFile -Content $jsonContent
    Write-Host "Version information saved to: $versionInfoFile" -ForegroundColor Green
}

function Invoke-PublishCombo {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Environment,

        [Parameter(Mandatory = $true)]
        [string]$Model
    )

    $fullCsprojPath = Join-Path -Path $RepositoryPath -ChildPath $CsprojRelativePath
    if ((Test-Path -Path $fullCsprojPath -PathType Leaf) -eq $false) {
        throw "Project file not found: $fullCsprojPath"
    }

    $outputRelativePath = Get-PublishRelativePath -Environment $Environment -Model $Model
    $fullOutputPath = Join-Path -Path $RepositoryPath -ChildPath $outputRelativePath
    $intermediateOutputPath = Get-IntermediateOutputPath -Environment $Environment -Model $Model
    $isSimulator = ($Environment -eq 'SIMULATOR')

    if ((Test-Path -Path $fullOutputPath -PathType Container) -eq $false) {
        New-Item -ItemType Directory -Path $fullOutputPath -Force | Out-Null
    }

    Write-Host "Project file: $fullCsprojPath" -ForegroundColor Cyan
    Write-Host "Output path: $fullOutputPath" -ForegroundColor Cyan
    Write-Host "Configuration: Release-$Model, Simulator: $isSimulator" -ForegroundColor Cyan

    $arguments = @(
        'publish',
        $fullCsprojPath,
        '--configuration', "Release-$Model",
        '--framework', $TargetFramework,
        '--runtime', $RuntimeIdentifier,
        '--no-self-contained',
        '--output', $fullOutputPath,
        "-p:IntermediateOutputPath=$intermediateOutputPath"
    )

    # 模拟器符号通过环境变量提供 DefineConstants 初始值, 由 Directory.Build.props 继续追加机型与 RELEASE;
    # 只影响本次子进程, 结束后恢复, 避免影响后续组合
    $previousDefineConstants = $env:DefineConstants
    try {
        if ($isSimulator) {
            $env:DefineConstants = 'SIMULATOR'
        }
        else {
            Remove-Item -Path 'Env:\DefineConstants' -ErrorAction SilentlyContinue
        }

        Test-RequiredDefineConstants -CsprojPath $fullCsprojPath -Model $Model -IsSimulator:$isSimulator

        Write-ExecutingCommand -Command $SdkPath -Arguments $arguments
        & $SdkPath @arguments | Out-Host
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet publish failed with exit code $LASTEXITCODE"
        }
    }
    finally {
        if ($null -eq $previousDefineConstants) {
            Remove-Item -Path 'Env:\DefineConstants' -ErrorAction SilentlyContinue
        }
        else {
            $env:DefineConstants = $previousDefineConstants
        }
    }

    $exePath = Join-Path -Path $fullOutputPath -ChildPath "$TargetProjectName.exe"
    if ((Test-Path -Path $exePath -PathType Leaf) -eq $false) {
        throw "Published executable not found: $exePath"
    }

    Write-AssemblyVersionFile -OutputPath $fullOutputPath -Environment $Environment -Model $Model
    Write-Host "Publish completed successfully: $outputRelativePath" -ForegroundColor Green

    return $fullOutputPath
}

# =============================================================================
# Step 4: 生成安装包
# =============================================================================
function Find-InnoSetupCompiler {
    param(
        [Parameter(Mandatory = $false)]
        [string]$InnoSetupName = "Inno Setup 6"
    )

    $isccPath = "${env:ProgramFiles(x86)}\$InnoSetupName\ISCC.exe"
    if ((Test-Path -Path $isccPath -PathType Leaf) -eq $false) {
        $isccPath = "${env:ProgramFiles}\$InnoSetupName\ISCC.exe"
    }

    if (Test-Path -Path $isccPath -PathType Leaf) {
        Write-Host "Using Inno Setup compiler: $isccPath" -ForegroundColor Green
        return $isccPath
    }

    Write-Host "Error: Inno Setup compiler (ISCC.exe) not found" -ForegroundColor Red
    Write-Host "Please install Inno Setup from https://jrsoftware.org/isinfo.php" -ForegroundColor Yellow
    return $null
}

function Get-PackageContentStatistics {
    param(
        [Parameter(Mandatory = $true)]
        [string]$PublishPath,

        [Parameter(Mandatory = $true)]
        [string]$DependenciesPath
    )

    # 统计口径需与 iss 模板中的 Excludes 保持一致:
    # 两种环境打包内容一致, 只排除 Windows 不会加载的 macOS/Linux 原生库
    $paths = @()
    if (Test-Path -Path $PublishPath -PathType Container) { $paths += $PublishPath }
    if (Test-Path -Path $DependenciesPath -PathType Container) { $paths += $DependenciesPath }

    $totalFiles = 0
    $totalBytes = 0L
    $excludedFiles = 0
    $excludedBytes = 0L

    foreach ($path in $paths) {
        foreach ($file in (Get-ChildItem -Path $path -Recurse -File)) {
            $isExcluded = $file.Extension -eq '.dylib' -or $file.Extension -eq '.so'

            $totalFiles++
            $totalBytes += $file.Length
            if ($isExcluded) {
                $excludedFiles++
                $excludedBytes += $file.Length
            }
        }
    }

    return [PSCustomObject]@{
        TotalFiles     = $totalFiles
        TotalBytes     = $totalBytes
        ExcludedFiles  = $excludedFiles
        ExcludedBytes  = $excludedBytes
        EffectiveFiles = $totalFiles - $excludedFiles
        EffectiveBytes = $totalBytes - $excludedBytes
    }
}

function Get-DisplayTextWidth {
    param(
        [AllowEmptyString()]
        [string]$Text
    )

    $width = 0
    foreach ($character in $Text.ToCharArray()) {
        # 中日韩字符按两个字符宽度计算, 其余按一个宽度
        if ([int]$character -gt 0x2E7F) { $width += 2 }
        else { $width += 1 }
    }

    return $width
}

function Pad-DisplayText {
    param(
        [AllowEmptyString()]
        [string]$Text,

        [Parameter(Mandatory = $true)]
        [int]$Width,

        [switch]$Right
    )

    $padding = $Width - (Get-DisplayTextWidth -Text $Text)
    if ($padding -lt 0) { $padding = 0 }
    if ($Right) { return (' ' * $padding) + $Text }
    return $Text + (' ' * $padding)
}

function Get-TagCommitSha {
    param(
        [Parameter(Mandatory = $true)]
        [string]$RepositoryPath,

        [Parameter(Mandatory = $true)]
        [string]$TagName
    )

    # 轻量标签与附注标签都解析到最终 commit, 而不是 tag 对象自身的 SHA
    $sha = git -C $RepositoryPath rev-parse "$($TagName)^{commit}" 2>$null
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($sha)) { return '' }
    return $sha.Trim()
}

function Test-ExistingInstaller {
    param(
        [Parameter(Mandatory = $true)]
        [string]$InstallerPath,

        [Parameter(Mandatory = $true)]
        [string]$Tag,

        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$TagCommit,

        [Parameter(Mandatory = $true)]
        [string]$Version,

        [Parameter(Mandatory = $true)]
        [string]$Environment,

        [Parameter(Mandatory = $true)]
        [string]$Model,

        [Parameter(Mandatory = $true)]
        [string]$IssTemplateSha256,

        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$IsccVersion
    )

    # 安装包不存在时无需提示原因, 直接按重建处理
    if ((Test-Path -LiteralPath $InstallerPath -PathType Leaf) -eq $false) {
        return [PSCustomObject]@{ IsReusable = $false; Reason = ''; BuildInfo = $null }
    }

    $buildInfoPath = "$InstallerPath.buildinfo.json"
    if ((Test-Path -LiteralPath $buildInfoPath -PathType Leaf) -eq $false) {
        return [PSCustomObject]@{ IsReusable = $false; Reason = 'build info missing'; BuildInfo = $null }
    }

    try {
        $buildInfo = Get-Content -LiteralPath $buildInfoPath -Raw -Encoding utf8 | ConvertFrom-Json
    }
    catch {
        return [PSCustomObject]@{ IsReusable = $false; Reason = 'build info unreadable'; BuildInfo = $null }
    }

    if ($null -eq $buildInfo) {
        return [PSCustomObject]@{ IsReusable = $false; Reason = 'build info unreadable'; BuildInfo = $null }
    }

    # sidecar 字段可能被手工改坏, 先做类型校验; 非法时按重建处理, 不抛异常
    $installerBytes = (Get-Item -LiteralPath $InstallerPath).Length
    $recordedInstallerBytes = 0L
    $recordedContentFiles = 0
    $recordedContentBytes = 0L
    $isInstallerBytesValid = [long]::TryParse([string]$buildInfo.InstallerBytes, [ref]$recordedInstallerBytes)
    $isContentFilesValid = [int]::TryParse([string]$buildInfo.ContentFiles, [ref]$recordedContentFiles)
    $isContentBytesValid = [long]::TryParse([string]$buildInfo.ContentBytes, [ref]$recordedContentBytes)

    $reason = ''
    if ($isInstallerBytesValid -eq $false -or $isContentFilesValid -eq $false -or $isContentBytesValid -eq $false) { $reason = 'build info invalid' }
    elseif ($installerBytes -ne $recordedInstallerBytes) { $reason = 'installer size changed' }
    elseif ($buildInfo.Tag -ne $Tag) { $reason = 'tag name changed' }
    elseif ([string]::IsNullOrWhiteSpace($TagCommit) -or $buildInfo.TagCommit -ne $TagCommit) { $reason = 'tag commit changed' }
    elseif ($buildInfo.IssTemplateSha256 -ne $IssTemplateSha256) { $reason = 'iss template changed' }
    elseif ($buildInfo.Version -ne $Version) { $reason = 'version changed' }
    elseif ($buildInfo.Environment -ne $Environment) { $reason = 'environment changed' }
    elseif ($buildInfo.Model -ne $Model) { $reason = 'model changed' }
    elseif ($buildInfo.IsccVersion -ne $IsccVersion) { $reason = 'iscc version changed' }

    if ([string]::IsNullOrWhiteSpace($reason) -eq $false) {
        return [PSCustomObject]@{ IsReusable = $false; Reason = $reason; BuildInfo = $null }
    }

    return [PSCustomObject]@{ IsReusable = $true; Reason = ''; BuildInfo = $buildInfo }
}

function Write-InstallerBuildInfo {
    param(
        [Parameter(Mandatory = $true)]
        [string]$InstallerPath,

        [Parameter(Mandatory = $true)]
        [string]$Tag,

        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$TagCommit,

        [Parameter(Mandatory = $true)]
        [string]$Version,

        [Parameter(Mandatory = $true)]
        [string]$Environment,

        [Parameter(Mandatory = $true)]
        [string]$Model,

        [Parameter(Mandatory = $true)]
        [int]$ContentFiles,

        [Parameter(Mandatory = $true)]
        [long]$ContentBytes,

        [Parameter(Mandatory = $true)]
        [long]$InstallerBytes,

        [Parameter(Mandatory = $true)]
        [string]$IssTemplateSha256,

        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$IsccVersion
    )

    $buildInfo = [ordered]@{
        Tag               = $Tag
        TagCommit         = $TagCommit
        Version           = $Version
        Environment       = $Environment
        Model             = $Model
        Framework         = $TargetFramework
        ContentFiles      = $ContentFiles
        ContentBytes      = $ContentBytes
        InstallerBytes    = $InstallerBytes
        IssTemplateSha256 = $IssTemplateSha256
        IsccVersion       = $IsccVersion
        BuiltAt           = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
    }

    $buildInfoPath = "$InstallerPath.buildinfo.json"
    Write-Utf8NoBom -Path $buildInfoPath -Content ($buildInfo | ConvertTo-Json)

    # sidecar 设为隐藏, 避免与安装包混在一起; 隐藏属性不影响读取, 判定与删除
    try {
        $buildInfoItem = Get-Item -LiteralPath $buildInfoPath -Force
        $buildInfoItem.Attributes = $buildInfoItem.Attributes -bor [System.IO.FileAttributes]::Hidden
    }
    catch {
        Write-Host "Warning: failed to set the hidden attribute on '$buildInfoPath': $($_.Exception.Message)" -ForegroundColor Yellow
    }

    Write-Host "Build info written: $buildInfoPath" -ForegroundColor Green
}

function New-InnoSetupInstaller {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Environment,

        [Parameter(Mandatory = $true)]
        [string]$Model,

        [Parameter(Mandatory = $true)]
        [string]$PublishRelativePath,

        [Parameter(Mandatory = $true)]
        [string]$Version
    )

    $isccPath = Find-InnoSetupCompiler -InnoSetupName $InnoSetupName
    if ($null -eq $isccPath) {
        throw "Inno Setup compiler (ISCC.exe) not found"
    }

    $issScriptPath = Join-Path -Path $PSScriptRoot -ChildPath $IssTemplateName
    if ((Test-Path -Path $issScriptPath -PathType Leaf) -eq $false) {
        throw "Inno Setup template not found: $issScriptPath"
    }

    # AppId 按环境/机型派生, 同一组合重装可识别为升级
    $appId = Get-StableAppId -Environment $Environment -Model $Model

    $issParams = [ordered]@{
        AppId                  = $appId
        MyAppVersion           = $Version
        EnvironmentMode        = $Environment
        ModelMode              = $Model
        CsprojOutputName       = $PublishRelativePath
        MyAppPublishPath       = $RepositoryPath
        InstallerExeOutPutPath = $InstallerExeOutPutPath
    }

    $arguments = @()
    foreach ($entry in $issParams.GetEnumerator()) {
        $arguments += "/D$($entry.Key)=$($entry.Value)"
    }
    $arguments += $issScriptPath

    Write-Host "Inno Setup Parameters:" -ForegroundColor Cyan
    foreach ($entry in $issParams.GetEnumerator()) {
        Write-Host "  $($entry.Key)=$($entry.Value)" -ForegroundColor Yellow
    }

    $publishFullPath = Join-Path -Path $RepositoryPath -ChildPath $PublishRelativePath
    $dependenciesFullPath = Join-Path -Path $RepositoryPath -ChildPath "Dependencies"
    $statistics = Get-PackageContentStatistics -PublishPath $publishFullPath -DependenciesPath $dependenciesFullPath

    Write-Host "Package content statistics:" -ForegroundColor Cyan
    Write-Host ("  Total:      {0} files / {1:N2} MB" -f $statistics.TotalFiles, ($statistics.TotalBytes / 1MB)) -ForegroundColor Yellow
    Write-Host ("  Excluded:   {0} files / {1:N2} MB" -f $statistics.ExcludedFiles, ($statistics.ExcludedBytes / 1MB)) -ForegroundColor Yellow
    Write-Host ("  To package: {0} files / {1:N2} MB" -f $statistics.EffectiveFiles, ($statistics.EffectiveBytes / 1MB)) -ForegroundColor Yellow

    Write-ExecutingCommand -Command $isccPath -Arguments $arguments
    & $isccPath @arguments | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "ISCC failed with exit code $LASTEXITCODE"
    }

    $installerPath = Join-Path -Path $InstallerExeOutPutPath -ChildPath "Cuga-Calibration-$Environment-$Model-Setup-$Version.exe"
    if ((Test-Path -Path $installerPath -PathType Leaf) -eq $false) {
        throw "Installer file not found: $installerPath"
    }

    $installerBytes = (Get-Item -Path $installerPath).Length
    $compressionRatio = 0d
    if ($statistics.EffectiveBytes -gt 0) {
        $compressionRatio = $installerBytes / $statistics.EffectiveBytes
    }

    Write-Host ("Installer size: {0:N2} MB (to-package content {1:N2} MB)" -f ($installerBytes / 1MB), ($statistics.EffectiveBytes / 1MB)) -ForegroundColor Green
    Write-Host ("Compression ratio: {0:P2}" -f $compressionRatio) -ForegroundColor Green
    Write-Host "Installer created: $installerPath" -ForegroundColor Green
    return [PSCustomObject]@{
        Path           = $installerPath
        ContentFiles   = $statistics.EffectiveFiles
        ContentBytes   = $statistics.EffectiveBytes
        InstallerBytes = $installerBytes
    }
}

# =============================================================================
# Step 5: 组合选择与汇总
# =============================================================================
function New-ReleaseCombinations {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$Environments,

        [Parameter(Mandatory = $true)]
        [string[]]$Models
    )

    $combinations = @()
    foreach ($environment in $Environments) {
        foreach ($model in $Models) {
            $combinations += [PSCustomObject]@{
                Environment = $environment
                Model       = $model
                Selected    = $true
            }
        }
    }

    return $combinations
}

function Select-ReleaseCombinations {
    param(
        [Parameter(Mandatory = $true)]
        [object[]]$Combinations
    )

    $answer = Read-Host "Package all $($Combinations.Count) combinations? (Y/n)"
    $isAll = $true
    if ([string]::IsNullOrWhiteSpace($answer) -eq $false -and $answer.Trim().ToLowerInvariant() -eq 'n') {
        $isAll = $false
    }

    $index = 0
    foreach ($combination in $Combinations) {
        $index++

        if ($isAll) {
            $combination.Selected = $true
            continue
        }

        $prompt = "[$index/$($Combinations.Count)] Publish $($combination.Environment) / $($combination.Model)? (Y/n, default Y)"
        $response = Read-Host $prompt
        $isSelected = $true
        if ([string]::IsNullOrWhiteSpace($response) -eq $false -and $response.Trim().ToLowerInvariant() -eq 'n') {
            $isSelected = $false
        }

        $combination.Selected = $isSelected
    }

    return $Combinations
}

function Format-SummaryContentCell {
    param(
        [Parameter(Mandatory = $true)]
        [object]$Result
    )

    if ($Result.Status -ne '成功' -and $Result.Status -ne '复用') { return '-' }
    return ("{0} / {1:N2} MB" -f $Result.ContentFiles, ($Result.ContentBytes / 1MB))
}

function Format-SummaryInstallerSizeCell {
    param(
        [Parameter(Mandatory = $true)]
        [object]$Result
    )

    if ($Result.InstallerBytes -le 0) { return '-' }
    return ("{0:N2} MB" -f ($Result.InstallerBytes / 1MB))
}

function Format-SummaryRatioCell {
    param(
        [Parameter(Mandatory = $true)]
        [object]$Result
    )

    if ($Result.ContentBytes -le 0 -or $Result.InstallerBytes -le 0) { return '-' }
    return ("{0:P2}" -f ($Result.InstallerBytes / $Result.ContentBytes))
}

function Format-SummaryDurationCell {
    param(
        [Parameter(Mandatory = $true)]
        [object]$Result
    )

    if ($Result.DurationSeconds -lt 0) { return '-' }

    $duration = [TimeSpan]::FromSeconds($Result.DurationSeconds)
    if ($duration.TotalHours -ge 1) { return ('{0}h {1}m {2}s' -f [int]$duration.TotalHours, $duration.Minutes, $duration.Seconds) }
    if ($duration.TotalMinutes -ge 1) { return ('{0}m {1}s' -f [int]$duration.TotalMinutes, $duration.Seconds) }
    return ('{0}s' -f [int]$duration.TotalSeconds)
}

function Write-ReleaseSummary {
    param(
        [Parameter(Mandatory = $true)]
        [object[]]$Results,

        [Parameter(Mandatory = $true)]
        [string]$Tag,

        [Parameter(Mandatory = $true)]
        [string]$Version,

        [Parameter(Mandatory = $true)]
        [datetime]$StartedAt,

        [Parameter(Mandatory = $true)]
        [datetime]$FinishedAt,

        [Parameter(Mandatory = $true)]
        [string]$OutputDirectory
    )

    $successCount = @($Results | Where-Object { $_.Status -eq '成功' }).Count
    $reusedCount = @($Results | Where-Object { $_.Status -eq '复用' }).Count
    $skippedCount = @($Results | Where-Object { $_.Status -eq '跳过' }).Count
    $failedCount = @($Results | Where-Object { $_.Status -eq '失败' }).Count

    $headers = @('环境', '机型', '状态', '待打包内容', '安装包', '压缩比', '耗时')
    $alignRight = @($false, $false, $false, $true, $true, $true, $true)
    $rows = @()
    foreach ($result in $Results) {
        $rows += ,@(
            $result.Environment
            $result.Model
            $result.Status
            (Format-SummaryContentCell -Result $result)
            (Format-SummaryInstallerSizeCell -Result $result)
            (Format-SummaryRatioCell -Result $result)
            (Format-SummaryDurationCell -Result $result)
        )
    }

    # 按显示宽度计算列宽, 避免中文双宽字符导致错位
    $widths = @()
    for ($column = 0; $column -lt $headers.Count; $column++) {
        $width = Get-DisplayTextWidth -Text $headers[$column]
        foreach ($row in $rows) {
            $cellWidth = Get-DisplayTextWidth -Text $row[$column]
            if ($cellWidth -gt $width) { $width = $cellWidth }
        }
        $widths += $width
    }

    Write-Host ""
    Write-Host "Release summary:" -ForegroundColor Cyan

    $headerCells = @()
    $separatorCells = @()
    for ($column = 0; $column -lt $headers.Count; $column++) {
        $isRightAligned = $alignRight[$column]
        $headerCells += (Pad-DisplayText -Text $headers[$column] -Width $widths[$column] -Right:$isRightAligned)
        $separatorCells += ('-' * $widths[$column])
    }
    Write-Host (($headerCells -join '  ').TrimEnd()) -ForegroundColor Cyan
    Write-Host (($separatorCells -join '  ').TrimEnd()) -ForegroundColor DarkGray

    foreach ($row in $rows) {
        $cells = @()
        for ($column = 0; $column -lt $row.Count; $column++) {
            $isRightAligned = $alignRight[$column]
            $cells += (Pad-DisplayText -Text $row[$column] -Width $widths[$column] -Right:$isRightAligned)
        }
        Write-Host (($cells -join '  ').TrimEnd())
    }

    if ($failedCount -gt 0) {
        Write-Host ""
        Write-Host "Failed combinations:" -ForegroundColor Red
        foreach ($result in $Results) {
            if ($result.Status -eq '失败') {
                Write-Host "  $($result.Environment) / $($result.Model)  阶段: $($result.Stage)" -ForegroundColor Red
                Write-Host "    $($result.Error)" -ForegroundColor Red
            }
        }
    }

    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.Add("# 发布汇总")
    $lines.Add("")
    $lines.Add("- 开始时间: $($StartedAt.ToString('yyyy-MM-dd HH:mm:ss'))")
    $lines.Add("- 结束时间: $($FinishedAt.ToString('yyyy-MM-dd HH:mm:ss'))")
    $lines.Add("- Tag: $Tag")
    $lines.Add("- 版本号: $Version")
    $lines.Add("- 机型: $($Models -join ', ')")
    $lines.Add("- 环境: $($Environments -join ', ')")
    $lines.Add("- 结果: 成功 $successCount / 复用 $reusedCount / 跳过 $skippedCount / 失败 $failedCount")
    $lines.Add("")
    $lines.Add("| 环境 | 机型 | 状态 | 待打包内容 | 安装包 | 压缩比 | 耗时 |")
    $lines.Add("| --- | --- | --- | --- | --- | --- | --- |")
    foreach ($row in $rows) {
        $lines.Add("| " + ($row -join ' | ') + " |")
    }

    if ($failedCount -gt 0) {
        $lines.Add("")
        $lines.Add("## 失败详情")
        $lines.Add("")
        foreach ($result in $Results) {
            if ($result.Status -eq '失败') {
                $lines.Add("- $($result.Environment) / $($result.Model)")
                $lines.Add("  - 阶段: $($result.Stage)")
                $lines.Add("  - 错误: $($result.Error)")
            }
        }
    }

    $summaryFileName = "release-summary-$($FinishedAt.ToString('yyyyMMdd-HHmmss')).md"
    $summaryPath = Join-Path -Path $OutputDirectory -ChildPath $summaryFileName
    Write-Utf8NoBom -Path $summaryPath -Content ($lines -join "`r`n")

    Write-Host ""
    Write-Host "Summary written to: $summaryPath" -ForegroundColor Green
}

# =============================================================================
# 主流程
# =============================================================================
$startedAt = Get-Date

Write-Host "Step 1: Clone repository and submodules..." -ForegroundColor Green
$cloneSuccess = Clone-Repository -RepositoryUrl $RepositoryUrl -TargetPath $TargetPath -SshKeyPath $SshKeyPath -AllowInsecureHostKey:$AllowInsecureHostKey
if ($cloneSuccess -eq $false) {
    Write-Host "Error: Failed to clone repository, stopping script" -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host "Step 2: Select and check out tag..." -ForegroundColor Green
$selectedTag = Select-ReleaseTag -RepositoryPath $RepositoryPath
$releaseVersion = Get-NormalizedVersion -Tag $selectedTag
Set-ReleaseTag -RepositoryPath $RepositoryPath -TagName $selectedTag
Write-Host "Release tag: $selectedTag, Version: $releaseVersion" -ForegroundColor Green

# 安装包与汇总写入 <归档根>\<版本号>, 与克隆目录解耦; 同版本重跑覆盖同名文件
$InstallerExeOutPutPath = Join-Path -Path $ReleaseOutputRoot -ChildPath $releaseVersion
if ((Test-Path -Path $InstallerExeOutPutPath -PathType Container) -eq $false) {
    New-Item -ItemType Directory -Path $InstallerExeOutPutPath -Force | Out-Null
}

Write-Host "Release output: $InstallerExeOutPutPath" -ForegroundColor Green

# 复用判定所需信息: tag 指向的 commit, 当前 .iss 模板指纹与 ISCC 版本
$issTemplatePath = Join-Path -Path $PSScriptRoot -ChildPath $IssTemplateName
$issTemplateSha256 = (Get-FileHash -Path $issTemplatePath -Algorithm SHA256).Hash
$tagCommit = Get-TagCommitSha -RepositoryPath $RepositoryPath -TagName $selectedTag
$isccVersion = ''
$isccPathForVersion = Find-InnoSetupCompiler -InnoSetupName $InnoSetupName
if ($null -ne $isccPathForVersion) {
    $isccVersionInfo = (Get-Item -LiteralPath $isccPathForVersion).VersionInfo
    $isccVersion = $isccVersionInfo.FileVersion
    if ([string]::IsNullOrWhiteSpace($isccVersion)) { $isccVersion = $isccVersionInfo.ProductVersion }
    if ([string]::IsNullOrWhiteSpace($isccVersion) -or $isccVersion -eq '0.0.0.0') {
        # ISCC.exe 可能没有版本资源, 此时用二进制哈希标识, 升级 Inno Setup 或替换编译器都会触发重建
        $isccHash = (Get-FileHash -LiteralPath $isccPathForVersion -Algorithm SHA256).Hash
        $isccVersion = 'sha256:' + $isccHash.Substring(0, 16).ToLowerInvariant()
    }
}

if ($ForceRebuild) {
    Write-Host "Installer reuse: disabled (-ForceRebuild)" -ForegroundColor Yellow
}
else {
    Write-Host "Installer reuse: enabled" -ForegroundColor Green
}

Write-Host ""
Write-Host "Step 3: Select release combinations..." -ForegroundColor Green
$combinations = New-ReleaseCombinations -Environments $Environments -Models $Models
$selectedCombinations = Select-ReleaseCombinations -Combinations $combinations

Write-Host ""
Write-Host "Step 4: Publish and create installers..." -ForegroundColor Green

$results = @()
foreach ($combination in $selectedCombinations) {
    $result = [PSCustomObject]@{
        Environment     = $combination.Environment
        Model           = $combination.Model
        Status          = '失败'
        Stage           = '-'
        OutputPath      = ''
        InstallerPath   = ''
        ContentFiles    = -1
        ContentBytes    = -1L
        InstallerBytes  = -1L
        DurationSeconds = -1d
        Error           = ''
    }

    if ($combination.Selected -eq $false) {
        $result.Status = '跳过'
        $result.Stage = '-'
        $results += $result
        Write-Host "Skipped: $($combination.Environment) / $($combination.Model)" -ForegroundColor Yellow
        continue
    }

    Write-Host ""
    Write-Host "===== $($combination.Environment) / $($combination.Model) =====" -ForegroundColor Cyan

    $expectedInstallerPath = Join-Path -Path $InstallerExeOutPutPath -ChildPath "Cuga-Calibration-$($combination.Environment)-$($combination.Model)-Setup-$releaseVersion.exe"

    # 复用判定必须早于发布, 否则发布目录已经被重建
    if ($ForceRebuild -eq $false) {
        $reuseCheck = Test-ExistingInstaller -InstallerPath $expectedInstallerPath -Tag $selectedTag -TagCommit $tagCommit -Version $releaseVersion -Environment $combination.Environment -Model $combination.Model -IssTemplateSha256 $issTemplateSha256 -IsccVersion $isccVersion
        if ($reuseCheck.IsReusable) {
            $result.Status = '复用'
            $result.Stage = '-'
            $result.InstallerPath = $expectedInstallerPath
            $result.ContentFiles = [int]$reuseCheck.BuildInfo.ContentFiles
            $result.ContentBytes = [long]$reuseCheck.BuildInfo.ContentBytes
            $result.InstallerBytes = [long]$reuseCheck.BuildInfo.InstallerBytes
            $results += $result
            Write-Host "Reused existing installer: $expectedInstallerPath" -ForegroundColor Green
            continue
        }
        if ([string]::IsNullOrWhiteSpace($reuseCheck.Reason) -eq $false) {
            Write-Host "existing installer ignored: $($reuseCheck.Reason)" -ForegroundColor Yellow
        }
    }

    $stopwatch = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        # 重建会覆盖安装包, 先移除旧 sidecar, 避免新包与旧元数据并存;
        # 新 sidecar 只在打包成功后写入, 中途失败时下次运行会按重建处理.
        # 删除失败视为该组合失败, 由下方 catch 记录后继续处理下一个组合.
        $result.Stage = 'Installer'
        $staleBuildInfoPath = "$expectedInstallerPath.buildinfo.json"
        if (Test-Path -LiteralPath $staleBuildInfoPath -PathType Leaf) {
            # sidecar 写入时被设为隐藏, 删除必须带 -Force
            Remove-Item -LiteralPath $staleBuildInfoPath -Force
            Write-Host "Removed stale build info: $staleBuildInfoPath" -ForegroundColor Yellow
        }

        $result.Stage = 'Publish'
        $result.OutputPath = Invoke-PublishCombo -Environment $combination.Environment -Model $combination.Model

        $result.Stage = 'Installer'
        $publishRelativePath = Get-PublishRelativePath -Environment $combination.Environment -Model $combination.Model
        $installerInfo = New-InnoSetupInstaller -Environment $combination.Environment -Model $combination.Model -PublishRelativePath $publishRelativePath -Version $releaseVersion
        $result.InstallerPath = $installerInfo.Path
        $result.ContentFiles = $installerInfo.ContentFiles
        $result.ContentBytes = $installerInfo.ContentBytes
        $result.InstallerBytes = $installerInfo.InstallerBytes

        # 元数据写入失败不影响本次产物, 仅导致下次无法复用
        try {
            Write-InstallerBuildInfo -InstallerPath $installerInfo.Path -Tag $selectedTag -TagCommit $tagCommit -Version $releaseVersion -Environment $combination.Environment -Model $combination.Model -ContentFiles $result.ContentFiles -ContentBytes $result.ContentBytes -InstallerBytes $result.InstallerBytes -IssTemplateSha256 $issTemplateSha256 -IsccVersion $isccVersion
        }
        catch {
            Write-Host "Warning: failed to write build info - $($_.Exception.Message)" -ForegroundColor Yellow
        }

        $result.Stage = '-'
        $result.Status = '成功'
    }
    catch {
        $result.Status = '失败'
        $result.Error = ($_.Exception.Message -replace "`r`n", ' ' -replace "`n", ' ' -replace "`r", ' ').Trim()
        Write-Host "Failed: $($combination.Environment) / $($combination.Model) at stage $($result.Stage) - $($result.Error)" -ForegroundColor Red
    }

    $stopwatch.Stop()
    $result.DurationSeconds = $stopwatch.Elapsed.TotalSeconds
    $results += $result
}

$finishedAt = Get-Date
Write-ReleaseSummary -Results $results -Tag $selectedTag -Version $releaseVersion -StartedAt $startedAt -FinishedAt $finishedAt -OutputDirectory $InstallerExeOutPutPath

$failedCount = @($results | Where-Object { $_.Status -eq '失败' }).Count
if ($failedCount -gt 0) {
    Write-Host "Completed with $failedCount failed combination(s)." -ForegroundColor Red
    exit 1
}

Write-Host "All operations completed!" -ForegroundColor Green