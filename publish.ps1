# PRL 2.0 的打包脚本。
#
# 注意：PRL 默认没有内置更新公钥与更新源，也不发布签名清单。
# 如果你要启用自更新：
#   1. 用 tools/Release 生成一对 RSA 钥匙；
#   2. 把公钥填进 src/PRL/Branding.cs 的 TrustedKeys；
#   3. 用 tools/Release 的 publish 命令生成 update.json；
#   4. 把 exe 与 update.json 上传到你自己的镜像。
# 不要复用 OpenLauncher 的更新源，否则 PRL 会被替换成上游启动器。
param(
    [string]$Version = "2.0.0"
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
& "$root\build.ps1"
if ($LASTEXITCODE -ne 0) { throw "打包失败" }

Write-Host ""
Write-Host "PRL $Version 已打包到 dist\PRL。"
Write-Host "当前未配置签名更新清单；需要联网更新时请先阅读 docs/发布与接手.md。"
