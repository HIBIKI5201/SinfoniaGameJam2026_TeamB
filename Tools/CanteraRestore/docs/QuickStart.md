# 『導姫のカンテラ』開発再開の手順

Windows ／ Unity **6000.3.28f1**

## 1　SourceTreeで更新

Unityを閉じ、本体の `main` をプル。サブモジュール `Assets/AssetStoreTools` も本体の指定版に更新します。

**完全版を導入済みなら、通常の更新はここまで。** 初めて素材を揃える場合は次へ。

## 2　UnityPackageをインポート

チーム用パッケージを `Tools/CanteraRestore/CheckPackage.cmd` にドラッグ。確認OKが出たらUnityで **Assets → Import Package → Custom Package…** から取り込みます。

## 3　BGMとボタンを用意

[ダウンロード一覧を開く](DownloadList.md) → MP3 4曲とZIP 1個を `Tools/CanteraRestore/Downloads` に入れます。

<a id="restore"></a>

## 4　復元

Unityを閉じ、`Tools/CanteraRestore/Restore.cmd` をダブルクリック → **復元開始**。

**「115 / 115 件一致」** が出たらUnityを開いて完了です。
