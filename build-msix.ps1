# ============================================================
# 构建 MSIX 安装包（WinUI 3 单项目 MSIX，正式版/教育版/定制版各一份）
# 用法： powershell -ExecutionPolicy Bypass -File build-msix.ps1
# 输出： release\msix\ShutdownTimer[-Edu|-Custom]-v<版本>-x64.msix
#        以及签名公钥 release\msix\ShutdownTimer-CodeSign.cer
# ============================================================
param(
    [string]$Configuration = "Release",
    [string]$Platform = "x64",
    [string]$OutDir = "",
    [string]$SignSubject = "CN=18787",
    [switch]$NoSign
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
if (-not $OutDir) { $OutDir = Join-Path $root "release\msix" }
New-Item -ItemType Directory -Force $OutDir | Out-Null

$dotnet = "E:\dotnet-sdk\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }

$variants = @(
    @{ name = "official"; prefix = "ShutdownTimer";        extra = @("-p:EducationBuild=false", "-p:CustomBuild=false") },
    @{ name = "edu";      prefix = "ShutdownTimer-Edu";    extra = @("-p:EducationBuild=true",  "-p:CustomBuild=false") },
    @{ name = "custom";   prefix = "ShutdownTimer-Custom"; extra = @("-p:EducationBuild=false", "-p:CustomBuild=true") }
)

$results = @()
foreach ($v in $variants) {
    Write-Host "==== 打包 $($v.name) ===="
    Get-Process ShutdownTimer, ShutdownTimer.Updater -ErrorAction SilentlyContinue | ForEach-Object { try { $_.Kill() } catch {} }
    & $dotnet build-server shutdown 2>&1 | Out-Null
    Remove-Item (Join-Path $root "ShutdownTimer\obj") -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $root "ShutdownTimer\bin") -Recurse -Force -ErrorAction SilentlyContinue

    $out = & $dotnet publish (Join-Path $root "ShutdownTimer\ShutdownTimer.csproj") `
        -c $Configuration -p:Platform=$Platform -p:MsixBuild=true @($v.extra) --nologo 2>&1
    if ($LASTEXITCODE -ne 0) {
        $out | Select-Object -Last 15 | ForEach-Object { Write-Host $_ }
        throw "$($v.name): MSIX 构建失败"
    }

    $appPackages = Join-Path $root "ShutdownTimer\bin\$Platform\$Configuration\net8.0-windows10.0.19041.0\win-x64\AppPackages"
    $msix = Get-ChildItem $appPackages -Recurse -Filter "*.msix" -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $msix) { throw "$($v.name): 未找到生成的 msix" }

    # 从 ShutdownTimer_2.2.2.5_x64.msix 提取版本号
    $ver = "0.0.0.0"
    if ($msix.BaseName -match '_(\d+\.\d+\.\d+\.\d+)_') { $ver = $Matches[1] }
    $dest = Join-Path $OutDir "$($v.prefix)-v$ver-x64.msix"
    Copy-Item $msix.FullName $dest -Force
    $results += [pscustomobject]@{
        Name   = $v.name
        File   = $dest
        SizeMB = [math]::Round((Get-Item $dest).Length / 1MB, 1)
    }
}

# ==================== 签名（侧载安装需要） ====================
if (-not $NoSign) {
    $cert = Get-ChildItem "Cert:\CurrentUser\My" -ErrorAction SilentlyContinue |
        Where-Object {
            $_.Subject -eq $SignSubject -and $_.HasPrivateKey -and
            ($_.EnhancedKeyUsageList | Where-Object { $_.ObjectId -eq "1.3.6.1.5.5.7.3.3" })
        } |
        Sort-Object NotAfter -Descending | Select-Object -First 1

    if ($cert) {
        $cer = Join-Path $OutDir "ShutdownTimer-CodeSign.cer"
        Export-Certificate -Cert $cert -FilePath $cer -Force | Out-Null
        Write-Host "证书: $($cert.Subject)  thumbprint=$($cert.Thumbprint)"

        $signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match '\\x64\\' } | Sort-Object FullName -Descending | Select-Object -First 1
        if (-not $signtool) {
            $signtool = Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.windows.sdk.buildtools" -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue |
                Where-Object { $_.FullName -match '\\x64\\' } | Select-Object -First 1
        }

        if ($signtool) {
            foreach ($r in $results) {
                & $signtool.FullName sign /fd SHA256 /sha1 $cert.Thumbprint "$($r.File)" 2>&1 | Out-Null
                if ($LASTEXITCODE -ne 0) { Write-Host "签名失败: $($r.Name)" }
                else { Write-Host "已签名: $($r.Name)" }
            }
        } else {
            Write-Host "未找到 signtool.exe，跳过签名（可用 -NoSign 显式跳过）"
        }
    } else {
        Write-Host "未找到 $SignSubject 的代码签名证书，跳过签名。生成证书示例："
        Write-Host '  New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=18787" -CertStoreLocation Cert:\CurrentUser\My'
    }
}

$results | ForEach-Object { "{0}: {1} ({2} MB)" -f $_.Name, $_.File, $_.SizeMB }
