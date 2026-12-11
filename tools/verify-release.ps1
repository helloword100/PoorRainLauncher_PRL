# 发布前检查：清单、哈希、所有下载 URL。
# 用法：
#   powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1
#   powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1 -SkipNetwork
param(
    [string]$Manifest = "release\update.json",
    [string]$Exe = "dist\PRL.exe",
    [string]$PubKey = "release\public-key.xml",
    [switch]$SkipNetwork
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$failed = 0

function Ok($msg) { Write-Host "  OK   $msg" -ForegroundColor Green }
function Fail($msg) { Write-Host "  FAIL $msg" -ForegroundColor Red; $script:failed++ }

Write-Host "PRL 发布清单检查"
if (-not (Test-Path $Manifest)) { Fail "找不到 $Manifest"; exit 1 }
$text = [IO.File]::ReadAllText((Resolve-Path $Manifest), [Text.Encoding]::UTF8)
$raw = $text | ConvertFrom-Json
$j = $raw
if ($raw.payload) {
    $j = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($raw.payload)) | ConvertFrom-Json
    $tool = "tools\Release\bin\Release\prl-release.exe"
    if ((Test-Path $PubKey) -and (Test-Path $tool)) {
        & $tool verify --in $Manifest --pub $PubKey --exe $Exe | Out-Host
        if ($LASTEXITCODE -ne 0) { Fail "清单签名验证失败" } else { Ok "清单签名有效" }
    } else {
        Fail "缺少公钥 $PubKey 或签名工具 $tool，无法验证签名"
    }
} else {
    Fail "清单不是签名信封（正式发布应使用 prl-release publish 生成）"
}
Write-Host "版本：$($j.version)"

if ($j.app -ne "PRL") { Fail "app 字段不是 PRL" } else { Ok "app=PRL" }
if ($j.version -notmatch '^\d+\.\d+\.\d+$') { Fail "版本号格式错误" } else { Ok "版本号格式" }

$sha = [string]$j.file.sha256
if ($sha -notmatch '^[0-9a-fA-F]{64}$') { Fail "SHA-256 不是 64 位十六进制" }
else { Ok "SHA-256 格式" }

if (Test-Path $Exe) {
    $actual = (Get-FileHash $Exe -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $sha.ToLowerInvariant()) { Fail "exe 哈希与清单不一致：$actual" }
    elseif ([long]$j.file.size -ne (Get-Item $Exe).Length) { Fail "exe 大小与清单不一致" }
    else { Ok "exe 哈希和大小一致" }
} else {
    Fail "找不到 $Exe（请先构建或传入 -Exe）"
}

$urls = @($j.file.urls)
if ($urls.Count -eq 0) { Fail "清单没有下载地址" }
foreach ($u in $urls) {
    if ($u -notmatch '^https://') { Fail "不是 HTTPS：$u"; continue }
    $trusted = ($u -match '^https://github\.com/helloword100/PoorRainLauncher_PRL/releases/(download|latest/download)/') -or
               ($u -match '^https://raw\.githubusercontent\.com/helloword100/PoorRainLauncher_PRL/') -or
               ($u -match '^https://cdn\.jsdelivr\.net/gh/helloword100/PoorRainLauncher_PRL@') -or
               ($u -match '^https://(ghfast\.top|gh-proxy\.com)/https://(raw\.githubusercontent\.com|github\.com)/helloword100/PoorRainLauncher_PRL/')
    if (-not $trusted) { Fail "不在受信任发布域名内：$u" }
    else { Ok "受信任地址：$u" }
    if (-not $SkipNetwork) {
        try {
            $resp = Invoke-WebRequest -UseBasicParsing -Method Head -Uri $u -MaximumRedirection 5 -TimeoutSec 30
            if ($resp.StatusCode -ge 200 -and $resp.StatusCode -lt 400) { Ok "HTTP $($resp.StatusCode)" }
            else { Fail "HTTP $($resp.StatusCode)：$u" }
        } catch {
            Fail "无法访问（$($_.Exception.Message)）：$u"
        }
    }
}

if ($failed -gt 0) { Write-Host "`n失败 $failed 项" -ForegroundColor Red; exit 1 }
Write-Host "`n全部通过" -ForegroundColor Green
