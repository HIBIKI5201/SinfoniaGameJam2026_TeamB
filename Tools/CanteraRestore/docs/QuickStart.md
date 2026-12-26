# 『導姫のカンテラ』を初めて開くとき

Team B 共同開発用　v1.0.0　｜　Windows 10 / 11　｜　Unity **6000.3.28f1**

**山本から「両方のmainに統合しました」と連絡が来てから**始めてください。チームの素材リポジトリを開けること、使用する素材の利用権があることを確認します。[初参加の人・権限の確認](Manual.md)

## 1　ゲームを取得する

1. SourceTreeで「クローン」を選び、下のURLを貼ります。保存先は `C:\GameJam\TeamB` など新しいフォルダーにします。ブランチは `main`。サブモジュールも取得する項目があればオンにします。
2. 取得した本体の「ターミナル」を開き、下の2行を1行ずつ実行します。すでに取得できている場合も確認に使えます。
3. `Assets/AssetStoreTools` の行に `-`・`+`・`U` が付かなければOK。本体フォルダーにある `Setup.bat` を実行してUnityの版を確認します。

**クローン元**

```text
https://github.com/HIBIKI5201/SinfoniaGameJam2026_TeamB.git
```

**ターミナルに貼る2行**

```sh
git submodule update --init --recursive
git submodule status --recursive
```

ここまでで、音声の一部とボタン画像がなくてもゲームの開発を始められます。提出版と同じ素材を使う人は次へ進みます。手元に作業中の変更がある場合は[詳細手順](Manual.md)を先に読んでください。

## 2　チーム用パッケージを1回入れる

1. 山本から受け取った `Cantera_DevelopmentAssets_v1.0.0.unitypackage` をプロジェクトの外に保存します。
2. Unityを閉じたまま、そのファイルを本体の `Tools\CanteraRestore\CheckPackage.cmd` にドラッグ＆ドロップします。確認が通ったら次へ。エラーが出たら上書きせず山本に連絡してください。
3. Unity Hubで本体フォルダーを開き、初回の読み込みが終わるまで待ちます。Unity上部の **Assets → Import Package → Custom Package…** でチーム用のファイルを選び、**Import** を1回押します。
4. 読み込みが終わったらUnity Editorを閉じます。

## 3　BGMとボタンを戻す

1. **[ダウンロード先一覧](DownloadList.md)** から **MP3を4曲、ボタンのZIPを1個**用意します。自分で正規に入手済みの同じファイルがあれば再取得は不要です。
2. 5個まとめて本体の `Tools\CanteraRestore\Downloads` に入れます。ZIPの解凍や名前の変更は不要です。
3. 1つ上のフォルダーに戻り、**`Restore.cmd` をダブルクリック →「復元開始」**。**「115 / 115 件一致」**が出れば完了です。
4. Unityで同じ本体を開き直し、`Assets/Scenes/SatoScene/TitleScene.unity` を開いて再生します。タイトルBGM、ボタンにカーソルを合わせたときの絵柄、決定音を確認してください。

**素材やパッケージはGitにもDiscordにも上げません。** 困ったら[よくあるエラーと対処](Manual.md)を確認し、どの手順で何と表示されたかを山本に伝えてください。
