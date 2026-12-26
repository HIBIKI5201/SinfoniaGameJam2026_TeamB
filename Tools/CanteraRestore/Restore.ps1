#requires -Version 5.1
<#
  導姫のカンテラ / Team B · CanteraRestore 1.0
  Windows PowerShell 5.1. Does not access a server or run Unity or Git.
  Sources are untrusted. Only manifest-approved content is ever written.
#>
[CmdletBinding(DefaultParameterSetName = 'Window')]
param(
    [Parameter(ParameterSetName = 'Apply', Mandatory)][switch]$Apply,
    [Parameter(ParameterSetName = 'Check', Mandatory)][switch]$Check,
    [string]$Project,
    [string]$Source
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
Add-Type -AssemblyName System.IO.Compression
if (!$Project) { $Project = Join-Path $PSScriptRoot '..\..' }
if (!$Source) { $Source = Join-Path $PSScriptRoot 'Downloads' }
$script:Root = [IO.Path]::GetFullPath($Project).TrimEnd('\')
$script:Media = [IO.Path]::GetFullPath($Source).TrimEnd('\')
$script:Tool = [IO.Path]::GetFullPath($PSScriptRoot)
$script:Encoding = [Text.UTF8Encoding]::new($true)
$script:Lines = [Collections.Generic.List[string]]::new()
$script:Log = ''
$script:Code = 1

function Add-ReportLine([string]$Text) {
    $script:Lines.Add($Text)
}
function Get-BytesHash([byte[]]$Data) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($Data)).Replace('-', '').ToLowerInvariant() }
    finally { $sha.Dispose() }
}
function Get-PathHash([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '').ToLowerInvariant() }
    finally { $sha.Dispose(); $stream.Dispose() }
}
function Test-Reparse([string]$Path) {
    return (([IO.File]::GetAttributes($Path) -band [IO.FileAttributes]::ReparsePoint) -ne 0)
}
function Get-ProjectPath([string]$Base, [string]$Relative) {
    if ($Relative -match '(^[/\\]|\\|[:*?"<>|]|[. ](/|$)|//|/$)' -or !$Relative) {
        throw "不正な配置先を検出しました。$Relative"
    }
    $path = $Base
    foreach ($part in $Relative.Split('/')) {
        $path = [IO.Path]::Combine($path, $part)
        if (([IO.Directory]::Exists($path) -or [IO.File]::Exists($path)) -and (Test-Reparse $path)) {
            throw "リンクを経由する書き込みは行いません。$Relative"
        }
    }
    return $path
}
function Assert-EditorClosed {
    if ([IO.File]::Exists([IO.Path]::Combine($script:Root, 'Temp\UnityLockfile'))) {
        throw 'このプロジェクトは Unity で開いています（UnityLockfile）。Unity を閉じてからもう一度実行してください。'
    }
}
function Get-AssetList {
    $manifest = Join-Path $script:Tool 'Assets.tsv'
    $rows = @(Import-Csv -LiteralPath $manifest -Encoding UTF8 -Delimiter ([char]9))
    if ($rows.Count -ne 115) { throw 'Assets.tsv を読み取れません。ツール一式を確認してください。' }
    $seen = @{}
    foreach ($r in $rows) {
        if ($seen.ContainsKey($r.path) -or $r.path -notmatch '^Assets/AssetStoreTools/(CanteraAudio|CanteraUI|FantasticUI|KarsioriChests|SzadiArt)(/|\.meta$)' -or
            $r.path -notmatch '\.(mp3|png|ttf|otf|asset|txt|meta)$' -or
            $r.sha256 -notmatch '^[0-9a-f]{64}$' -or $r.guid -notmatch '^[0-9a-f]{32}$' -or $r.kind -notin 'Git','Package','Local','Template' -or
            ($r.kind -eq 'Template' -and $r.path -notmatch '\.meta$') -or
            ($r.kind -eq 'Local' -and $r.path -notmatch '\.(mp3|png)$')) { throw "台帳の形式に問題があります。$($r.path)" }
        $seen[$r.path] = $true
    }
    return $rows
}

# Candidate data is kept in memory and limited to the known file sizes.
# A ZIP entry name is never used to create a file or a directory.
function Read-Candidate([IO.Stream]$Stream, [long]$Length, [hashtable]$Scan) {
    $data = [byte[]]::new([int]$Length)
    $pos = 0
    while ($pos -lt $data.Length) {
        $read = $Stream.Read($data, $pos, $data.Length - $pos)
        if ($read -eq 0) { return }
        $pos += $read
    }
    if ($Stream.ReadByte() -ne -1) { return }
    $hash = Get-BytesHash $data
    if (!$Scan.Wanted.ContainsKey($hash)) { return }
    if ($Scan.Found.ContainsKey($hash)) { $Scan.Duplicates++; return }
    $Scan.Found[$hash] = $data
}
function Read-AssetZip([string]$Path, [hashtable]$Scan) {
    if ([IO.FileInfo]::new($Path).Length -gt 256MB) { Add-ReportLine '［除外］256 MB を超える ZIP です。必要な配布ファイルだけを入れてください。'; return }
    $stream = [IO.File]::OpenRead($Path)
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Read, $true)
        try {
            if ($zip.Entries.Count -gt 10000) { Add-ReportLine '［除外］ZIP 内の件数が上限を超えています。'; return }
            foreach ($entry in $zip.Entries) {
                if ($entry.FullName -match '(^[/\\]|:|(^|[/\\])\.\.?([/\\]|$))') { $Scan.Unsafe++; continue }
                if (!$Scan.Sizes.ContainsKey([long]$entry.Length)) { continue }
                $Scan.Bytes += $entry.Length
                if ($Scan.Bytes -gt 512MB) { Add-ReportLine '［除外］ZIP の読み取り上限に達しました。余分な ZIP を外してください。'; break }
                try {
                    $data = $entry.Open()
                    try { Read-Candidate $data $entry.Length $Scan }
                    finally { $data.Dispose() }
                } catch { Add-ReportLine '［除外］ZIP 内に読み取れない項目がありました。' }
            }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
}
function Get-LocalInputs($Wanted) {
    $scan = @{Wanted=@{}; Sizes=@{}; Found=@{}; Duplicates=0; Unsafe=0; Bytes=0L}
    foreach ($r in $Wanted) {
        $scan.Wanted[$r.sha256] = $true
        $scan.Sizes[[long]$r.bytes] = $true
    }
    if (![IO.Directory]::Exists($script:Media)) {
        Add-ReportLine '［案内］入力フォルダーがありません。Downloads に取得したファイルを入れてください。'
        return $scan
    }
    if ((Test-Reparse $script:Media) -or $script:Root -eq $script:Media -or
        ($script:Root + '\').StartsWith($script:Media + '\',[StringComparison]::OrdinalIgnoreCase) -or
        ($script:Media + '\').StartsWith(($script:Root + '\Assets\'),[StringComparison]::OrdinalIgnoreCase)) {
        throw '入力先にはツール内の Downloads または別の専用フォルダーを指定してください。'
    }
    $dirs = [Collections.Generic.Stack[string]]::new()
    $dirs.Push($script:Media)
    while ($dirs.Count -gt 0) {
        $folder = [IO.DirectoryInfo]::new($dirs.Pop())
        foreach ($item in $folder.GetFileSystemInfos()) {
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { $scan.Unsafe++; continue }
            if ($item -is [IO.DirectoryInfo]) { $dirs.Push($item.FullName); continue }
            try {
                if ($item.Extension -eq '.zip') { Read-AssetZip $item.FullName $scan }
                elseif ($scan.Sizes.ContainsKey([long]$item.Length)) {
                    $stream = $item.OpenRead()
                    try { Read-Candidate $stream $item.Length $scan }
                    finally { $stream.Dispose() }
                }
            } catch { Add-ReportLine "［除外］読み取れません。$($item.Name)（破損・暗号化・使用中の可能性）" }
        }
    }
    if ($scan.Duplicates) { Add-ReportLine "［重複］同一内容 $($scan.Duplicates) 件は重ねて配置しません。" }
    if ($scan.Unsafe) { Add-ReportLine "［除外］不正なパスまたはリンク $($scan.Unsafe) 件を読み飛ばしました。" }
    return $scan
}

function Write-NewAsset($Row, [byte[]]$Data) {
    Assert-EditorClosed
    $dest = Get-ProjectPath $script:Root $Row.path
    $dir = [IO.Path]::GetDirectoryName($dest)
    [void][IO.Directory]::CreateDirectory($dir)
    $tmp = [IO.Path]::Combine($dir, ([Guid]::NewGuid().ToString('N') + '.tmp'))
    $stream = [IO.File]::Open($tmp, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
    try {
        try { $stream.Write($Data, 0, $Data.Length) } finally { $stream.Dispose() }
        if ((Get-PathHash $tmp) -ne $Row.sha256) { throw "検証に失敗しました。$($Row.path)" }
        Assert-EditorClosed
        # Move is local to the destination folder and fails on an existing file.
        [IO.File]::Move($tmp, $dest)
    }
    finally {
        if ([IO.File]::Exists($tmp)) { [IO.File]::Delete($tmp) }
    }
}

function Invoke-CanteraRestore([bool]$Write) {
    $script:Lines.Clear()
    $script:Code = 1
    $script:Log = ''
    try {
        $logs = Get-ProjectPath $script:Tool 'Logs'
        [void][IO.Directory]::CreateDirectory($logs)
        $script:Log = [IO.Path]::Combine($logs, ('Restore-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-' + $PID + '.log'))
        Add-ReportLine ("導姫のカンテラ  1.0    " + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
        if ($Write) { Add-ReportLine '【復元】必要な原本と設定を照合しています。' } else { Add-ReportLine '【事前確認】配置を変更しません。' }
        if (![IO.File]::Exists((Get-ProjectPath $script:Root 'ProjectSettings/ProjectVersion.txt'))) {
            throw 'Unity プロジェクトが見つかりません。取得した本体の Tools\CanteraRestore から起動してください。'
        }
        $store = Get-ProjectPath $script:Root 'Assets/AssetStoreTools'
        if (![IO.Directory]::Exists($store) -or ![IO.File]::Exists((Get-ProjectPath $store 'README.md')) -or
            ![IO.File]::Exists((Get-ProjectPath $store 'PackageVersions.json'))) {
            throw 'AssetStoreTools が未取得です。サブモジュールを初期化・更新してください。'
        }
        Assert-EditorClosed
        $rows = @(Get-AssetList)
        $needed = [Collections.Generic.List[object]]::new()
        $missing = [Collections.Generic.List[object]]::new()
        $pending = @{}
        $issues = 0
        $matched = 0
        foreach ($r in $rows) {
            $dest = Get-ProjectPath $script:Root $r.path
            if ([IO.File]::Exists($dest)) {
                if ((Get-PathHash $dest) -eq $r.sha256) { $matched++ }
                else { $issues++; Add-ReportLine "［競合］既存ファイルの SHA-256 が異なります。上書きしません。$($r.path)" }
                continue
            }
            if ([IO.Directory]::Exists($dest)) { $issues++; Add-ReportLine "［競合］ファイル名と同名のフォルダーがあります。$($r.path)"; continue }
            $parent = [IO.Path]::GetDirectoryName($dest)
            while ($parent.Length -gt $script:Root.Length) {
                if ([IO.File]::Exists($parent)) { throw "配置フォルダーと同名のファイルがあります。$($r.path)" }
                $parent = [IO.Path]::GetDirectoryName($parent)
            }
            switch ($r.kind) {
                'Local' { $missing.Add($r); $needed.Add($r) }
                'Template' {
                    $path = Get-ProjectPath $script:Tool ("Templates/" + $r.guid + ".meta.txt")
                    if (![IO.File]::Exists($path) -or (Get-PathHash $path) -ne $r.sha256) {
                        $issues++; Add-ReportLine "［設定エラー］Git からツール一式を再取得してください。$($r.path)"
                    } else {
                        $pending[$r.sha256] = [IO.File]::ReadAllBytes($path)
                        $needed.Add($r)
                    }
                }
                'Package' { $issues++; Add-ReportLine "［Package 未導入］チーム専用の UnityPackage をインポートしてください。$($r.path)" }
                'Git' { $issues++; Add-ReportLine "［Git 不足］本体とサブモジュールの版を確認してください。$($r.path)" }
            }
        }
        if ($missing.Count) {
            $scan = Get-LocalInputs $missing
            foreach ($r in $missing) {
                if (!$scan.Found.ContainsKey($r.sha256)) {
                    $issues++
                    Add-ReportLine "［原本不足・別バージョン］$($r.title)    $($r.original)"
                    Add-ReportLine "  $($r.url)"
                } else {
                    $pending[$r.sha256] = $scan.Found[$r.sha256]
                    Add-ReportLine "［原本一致］$($r.title) → $([IO.Path]::GetFileName($r.path))"
                }
            }
        }
        Add-ReportLine "一致済み $matched / 115    配置候補 $($pending.Count)    要確認 $issues"
        if ($issues) {
            Add-ReportLine '中止しました。素材・設定ファイルの書き込みはありません。不足や競合を解消して再実行してください。'
            $script:Code = 2
        } elseif (!$Write) {
            Add-ReportLine '事前確認 OK。復元を開始できます。'
            $script:Code = 0
        } else {
            foreach ($r in $needed) {
                Write-NewAsset $r $pending[$r.sha256]
                Add-ReportLine "［配置］$($r.path)"
            }
            foreach ($r in $rows) {
                if ((Get-PathHash (Get-ProjectPath $script:Root $r.path)) -ne $r.sha256) {
                    throw "配置後の照合に失敗しました。$($r.path)"
                }
            }
            Add-ReportLine "復元完了  115 / 115 件一致（SHA-256）。新規 $($needed.Count) 件。Unity を開いてください。"
            $script:Code = 0
        }
    } catch {
        Add-ReportLine ('［停止］' + $_.Exception.Message)
        Add-ReportLine '既存のファイルは上書きしません。問題を解消後、もう一度実行できます。'
    }
    if ($script:Log) {
        try {
            [IO.File]::WriteAllLines($script:Log, $script:Lines.ToArray(), $script:Encoding)
        } catch { Add-ReportLine 'ログを保存できませんでした。画面の内容を確認してください。' }
    }
}

if ($Apply -or $Check) {
    Invoke-CanteraRestore ([bool]$Apply)
    $script:Lines
    exit $script:Code
}

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
$form = [Windows.Forms.Form]::new()
$form.Text = '導姫のカンテラ  ｜  素材の復元'
$form.StartPosition = 'CenterScreen'
$form.Font = [Drawing.Font]::new('Yu Gothic UI', 10)
$form.BackColor = [Drawing.ColorTranslator]::FromHtml('#F4F6F7')
$form.ForeColor = [Drawing.ColorTranslator]::FromHtml('#193B3B')
$form.ClientSize = [Drawing.Size]::new(808, 592)
$form.MinimumSize = [Drawing.Size]::new(824, 630)
$form.AutoScaleMode = 'Dpi'
function New-FormItem([string]$Type, [string]$Text, $X, $Y, $W, $H) {
    $item = New-Object ('System.Windows.Forms.' + $Type)
    $item.Text = $Text
    $item.SetBounds($X, $Y, $W, $H)
    $form.Controls.Add($item)
    return $item
}
$header = New-FormItem 'Label' '導姫のカンテラ  ｜  素材の復元' 24 14 680 40
$header.Font = [Drawing.Font]::new('Yu Gothic UI', 16, [Drawing.FontStyle]::Bold)
[void](New-FormItem 'Label' '1. チーム用 UnityPackage を取り込み、Unity を閉じます。' 26 59 760 24)
[void](New-FormItem 'Label' '2. 下の配布元で入手した 4 曲とボタンの ZIP を入力フォルダーに入れます。' 26 84 760 24)
[void](New-FormItem 'Label' '3.「復元開始」を押します。名前の変更・ZIP の展開・Inspector の設定は不要です。' 26 109 760 24)
$linkRow = New-FormItem 'FlowLayoutPanel' '' 22 147 760 38
$linkRow.WrapContents = $false
$links = @(
    @('神聖なる者', 'https://opentracks.com/bgm/detail/5461'),
    @('背教寺院', 'https://opentracks.com/bgm/detail/20281'),
    @('行雲流水', 'https://opentracks.com/bgm/detail/23931'),
    @('絶望から見いだした希望（説明欄）', 'https://www.youtube.com/watch?v=sa7XKGc0H_I'),
    @('ボタン素材 その7', 'https://kopacurve.blog.fc2.com/blog-entry-548.html')
)
foreach ($pair in $links) {
    $link = [Windows.Forms.LinkLabel]::new()
    $link.AutoSize = $true
    $link.Text = $pair[0]
    $link.Tag = $pair[1]
    $link.LinkColor = [Drawing.ColorTranslator]::FromHtml('#16647A')
    $link.Margin = [Windows.Forms.Padding]::new(4, 3, 14, 2)
    $link.Add_LinkClicked({ Open-ToolLocation $this.Tag })
    $linkRow.Controls.Add($link)
}
function Open-ToolLocation([string]$Location) {
    try { [void][Diagnostics.Process]::Start($Location) }
    catch { [void][Windows.Forms.MessageBox]::Show($_.Exception.Message, '開けませんでした') }
}
$inbox = New-FormItem 'Button' '入力フォルダー' 24 188 166 44
$inspect = New-FormItem 'Button' '事前確認' 202 188 138 44
$run = New-FormItem 'Button' '復元開始' 352 188 194 44
$run.FlatStyle = 'Flat'
$run.Font = [Drawing.Font]::new('Yu Gothic UI', 11, [Drawing.FontStyle]::Bold)
$run.BackColor = [Drawing.ColorTranslator]::FromHtml('#146559')
$run.ForeColor = [Drawing.Color]::White
$history = New-FormItem 'Button' 'ログを開く' 650 188 134 44
$history.Anchor = 'Top, Right'
$state = New-FormItem 'Label' '既存ファイルは上書きしません。必要な素材が揃ってから復元します。' 24 249 760 28
$state.Font = [Drawing.Font]::new('Yu Gothic UI', 10, [Drawing.FontStyle]::Bold)
$box = New-FormItem 'TextBox' '' 24 284 760 284
$box.Multiline = $true
$box.ReadOnly = $true
$box.ScrollBars = 'Vertical'
$box.Anchor = 'Top, Bottom, Left, Right'
$box.BackColor = [Drawing.Color]::White
$box.Lines = @("プロジェクト  $script:Root", '', "入力フォルダー  $script:Media", '', '取得済みの同じ素材をお持ちの場合は再ダウンロード不要です。', '原本をコピーするか、取得した ZIP をそのまま入れてください。', '「絶望から見いだした希望」は動画説明欄にある作者指定の配布先を使用します。')
$inbox.Add_Click({ Open-ToolLocation $script:Media })
$history.Add_Click({
    if ($script:Log -and [IO.File]::Exists($script:Log)) { Open-ToolLocation $script:Log }
    else { [void][Windows.Forms.MessageBox]::Show('事前確認または復元を実行するとログが保存されます。', 'ログ') }
})
function Show-RestoreResult([bool]$Write) {
    $run.Enabled = $false
    $inspect.Enabled = $false
    $form.UseWaitCursor = $true
    $state.Text = '照合中です。このままお待ちください。'
    $form.Refresh()
    try {
        Invoke-CanteraRestore $Write
        $box.Lines = $script:Lines.ToArray()
        if ($script:Code -ne 0) {
            $state.ForeColor = [Drawing.ColorTranslator]::FromHtml('#9B3925')
            $state.Text = '確認が必要です。下の一覧を確認してください。'
            $box.Select(0,0)
        } else {
            $state.ForeColor = [Drawing.ColorTranslator]::FromHtml('#146559')
            $state.Text = $script:Lines[$script:Lines.Count - 1]
            $box.Select($box.TextLength,0)
        }
        $box.ScrollToCaret()
    } finally {
        $run.Enabled = $true
        $inspect.Enabled = $true
        $form.UseWaitCursor = $false
    }
}
$run.Add_Click({ Show-RestoreResult $true })
$inspect.Add_Click({ Show-RestoreResult $false })
try { [void]$form.ShowDialog() } finally { $form.Dispose() }

