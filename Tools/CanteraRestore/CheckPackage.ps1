param([Parameter(Position=0)][string] $Package)
$ErrorActionPreference = 'Stop'
function Get-CanteraDigest([string] $fileName) {
    $algorithm = [Security.Cryptography.SHA256]::Create()
    try {
        $inputFile = [IO.File]::OpenRead($fileName)
        try { return [BitConverter]::ToString($algorithm.ComputeHash($inputFile)).Replace('-','') }
        finally { $inputFile.Dispose() }
    } finally { $algorithm.Dispose() }
}
try {
    $root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
    if (Test-Path -LiteralPath "$root\Temp\UnityLockfile") { throw '先にこのプロジェクトのUnityを閉じてください。' }
    if (-not (Test-Path -LiteralPath "$root\Assets\AssetStoreTools\PackageVersions.json" -PathType Leaf)) { throw 'AssetStoreTools を取得してください。' }
    if (-not $Package -or -not (Test-Path -LiteralPath $Package -PathType Leaf)) { throw 'チーム配布の .unitypackage を CheckPackage.cmd にドラッグ＆ドロップしてください。' }
    if ([IO.Path]::GetExtension($Package) -ne '.unitypackage') { throw 'ファイルの種類を確認してください。' }
    if ((Get-CanteraDigest $Package) -ne '7841eac11599be762d1c73aca10b075c0885961bf1087d2e964e132343a280a5') { throw 'チームの v1.0.0 と内容が異なります。インポートを中止してください。' }
    $rows = @(Import-Csv -LiteralPath "$PSScriptRoot\PackageFiles.tsv" -Delimiter ([char]9) -Encoding UTF8)
    if ($rows.Count -ne 84) { throw '照合表が正しくありません。' }
    $conflicts = @()
    $matched = 0
    foreach ($row in $rows) {
        if ($row.path -notmatch '^Assets/' -or $row.path -match '(\.\.|\\|:)') { throw '照合先が正しくありません。' }
        $path = Join-Path $root $row.path
        if ([IO.File]::Exists($path)) {
            if ((Get-CanteraDigest $path) -ne $row.sha256) { $conflicts += $row.path }
            else { $matched++ }
        } elseif ($row.role -eq 'Git' -or [IO.Directory]::Exists($path)) { $conflicts += $row.path }
    }
    if ($conflicts.Count) {
        $conflicts | ForEach-Object { Write-Host "要確認  $_" }
        throw '本体の版違い・不足・編集済みのファイルがあります。上書きせず、該当ファイル名を山本に知らせてください。'
    }
    if ($matched -eq 84) { Write-Host '確認OK。すべて導入済みです。再インポートは不要です。' -ForegroundColor Green }
    else { Write-Host "確認OK。本体と一致しました。Unityでこのパッケージをインポートしてください。追加予定 $((84-$matched)) 件。" -ForegroundColor Green }
    exit 0
} catch {
    Write-Host ("確認を中止しました。"+$_.Exception.Message) -ForegroundColor Red
    exit 1
}
