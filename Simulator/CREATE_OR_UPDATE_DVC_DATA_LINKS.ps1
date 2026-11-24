
# 输入真实数据根目录
$dataRoot = Read-Host "Enter data root directory"

if ([string]::IsNullOrWhiteSpace($dataRoot)) {
    throw "Data root directory cannot be empty."
}

$dataRoot = [System.IO.Path]::GetFullPath($dataRoot.Trim().Trim('"'))
$repositoryRoot = (Get-Location).ProviderPath

# 查找所有 .dvc 文件
$files = @(
    Get-ChildItem -Path $repositoryRoot -Filter "*.dvc" -File -Recurse |
        Sort-Object FullName
)

$total = $files.Count
$index = 0
$success = 0
$created = 0
$recreated = 0
$sourceCreated = 0
$sourceSkipped = 0
$failed = @()

Write-Host "`n========== DVC Directory Link Initialization ==========" -ForegroundColor Cyan
Write-Host "Repository root: $repositoryRoot"
Write-Host "Data root:       $dataRoot"
Write-Host "DVC files:       $total"

foreach ($file in $files) {
    $index++

    # 获取 Link 目录和对应的数据目录
    $linkPath = Join-Path $file.DirectoryName $file.BaseName
    $relativePath = [System.IO.Path]::GetRelativePath($repositoryRoot, $linkPath)
    $sourcePath = Join-Path $dataRoot $relativePath

    Write-Host "`n========== [$index/$total] ==========" -ForegroundColor Cyan
    Write-Host "DVC file: $($file.FullName)"
    Write-Host "Data directory: $sourcePath"
    Write-Host "Link directory: $linkPath"

    try {
        # 数据目录不存在则创建, 存在则跳过
        if ((Test-Path -LiteralPath $sourcePath -PathType Container) -eq $false) {
            if (Test-Path -LiteralPath $sourcePath) {
                throw "Data path exists but is not a directory: $sourcePath"
            }

            $null = New-Item -ItemType Directory -Path $sourcePath -Force -ErrorAction Stop

            $sourceCreated++
            Write-Host "Created data directory: $sourcePath" -ForegroundColor Yellow
        }
        else {
            $sourceSkipped++
            Write-Host "Data directory already exists: $sourcePath" -ForegroundColor Yellow
        }

        # 检查 Link 目录是否存在
        $existing = Get-Item -LiteralPath $linkPath -Force -ErrorAction SilentlyContinue

        $wasRecreated = $false

        if ($null -ne $existing) {

            # 只允许 Junction
            if ($existing.LinkType -ne 'Junction') {
                $itemType = if ($existing.LinkType) {
                    $existing.LinkType
                }
                elseif ($existing.PSIsContainer) {
                    'Directory'
                }
                else {
                    'File'
                }

                throw "Unsupported link path type [$itemType]: $linkPath"
            }

            # 打印原有 Junction 目标
            $oldTarget = @($existing.Target) -join ', '

            Write-Host "Previous link target: $oldTarget" -ForegroundColor Yellow

            # 删除原有 Junction, 不删除真实数据
            Write-Host "Removing existing junction: $linkPath" -ForegroundColor Yellow

            [System.IO.Directory]::Delete($linkPath, $false)

            $wasRecreated = $true
        }

        # 打印完整创建命令
        $command = "New-Item -ItemType Junction -Path `"$linkPath`" -Target `"$sourcePath`""

        Write-Host "Command: $command" -ForegroundColor Cyan

        # 创建新的 Junction
        $null = New-Item -ItemType Junction -Path $linkPath -Target $sourcePath -ErrorAction Stop

        $success++

        if ($wasRecreated) {
            $recreated++
            Write-Host "Recreated junction: $linkPath -> $sourcePath" -ForegroundColor Green
        }
        else {
            $created++
            Write-Host "Created junction: $linkPath -> $sourcePath" -ForegroundColor Green
        }
    }
    catch {
        $failed += "$linkPath | $($_.Exception.Message)"
        Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
    }
}

# 输出最终统计
Write-Host "`n========== DVC Directory Link Summary ==========" -ForegroundColor Cyan
Write-Host "Total:          $total"
Write-Host "Success:        $success" -ForegroundColor Green
Write-Host "Created:        $created" -ForegroundColor Green
Write-Host "Recreated:      $recreated" -ForegroundColor Green
Write-Host "Source created: $sourceCreated" -ForegroundColor Yellow
Write-Host "Source exists:  $sourceSkipped" -ForegroundColor Yellow
Write-Host "Failed:         $($failed.Count)" -ForegroundColor Red

# 输出失败记录
if ($failed.Count -gt 0) {
    Write-Host "`n========== Failed Items ==========" -ForegroundColor Red

    foreach ($item in $failed) {
        Write-Host $item -ForegroundColor Red
    }
}
