
# 查找所有 .dvc 文件
$files = @(Get-ChildItem -Path . -Filter "*.dvc" -File -Recurse | Sort-Object FullName)

$total = $files.Count
$index = 0
$success = 0
$failed = @()
$skipped = 0

foreach ($file in $files) {
    $index++

    # 获取 .dvc 文件对应的原始文件或目录路径
    $target = Join-Path $file.DirectoryName $file.BaseName

    # 打印完整执行命令
    $command = "dvc add `"$target`""
    Write-Host "[$index/$total] $command" -ForegroundColor Cyan

    # 目标不存在则跳过
    if ((Test-Path -LiteralPath $target) -eq $false) {
        Write-Warning "Target not found, skipped: $target"
        $skipped++
        continue
    }

    # 执行 DVC add
    & dvc add $target

    if ($LASTEXITCODE -eq 0) {
        $success++
        Write-Host "Success: $command" -ForegroundColor Green
    }
    else {
        $failed += $command
        Write-Warning "Failed: $command"
    }
}

# 输出执行结果统计
Write-Host "`n========== DVC Update Summary ==========" -ForegroundColor Cyan
Write-Host "Total:   $total"
Write-Host "Success: $success" -ForegroundColor Green
Write-Host "Skipped: $skipped" -ForegroundColor Yellow
Write-Host "Failed:  $($failed.Count)" -ForegroundColor Red

# 输出所有执行失败的完整命令
if ($failed.Count -gt 0) {
    Write-Host "`nFailed commands:" -ForegroundColor Red

    $failed | ForEach-Object {
        Write-Host $_ -ForegroundColor Red
    }
}
