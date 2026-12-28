#!/bin/zsh

# このスクリプトがあるディレクトリのパスを取得（Windowsの %~dp0 に相当）
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"

# PowerShell (pwsh-preview) で同じフォルダ内の Restore.ps1 を引数を渡して実行
pwsh-preview -NoProfile -File "$SCRIPT_DIR/Restore_Mac.ps1" "$@"

# 終了コード（エラーレベル）を取得
rc=$?

# エラーが発生し、かつ引数が指定されていない場合は一時停止（pauseに相当）
if [ $rc -ne 0 ] && [ $# -eq 0 ]; then
    read -k 1 "?続行するには何かキーを押してください..."
    echo ""
fi

exit $rc
