# 『導姫のカンテラ』の個別取得リスト

Team B 共同開発用　v1.0.0　｜　[初回の手順](QuickStart.md)　[詳細・トラブル対処](Manual.md)

**BGMのMP3を4曲と、ボタンのZIPを1個**用意します。自分で正規に取得した同じデータがあればそのまま使えます。パソコンに保存済みの分は取り直す必要がありません。

## 入れる場所

本体フォルダーで `Tools` → `CanteraRestore` → `Downloads` と開きます。ここに下記をまとめて入れてください。Windowsの「ダウンロード」とは別の場所です。チーム用の `.unitypackage` はここに入れず、Unityでインポートします。

|用途|作品名と正規の配布ページ|作者|探すファイル|
|---|---|---|---|
|タイトル|[神聖なる者](https://opentracks.com/bgm/detail/5461)|しんさんわーくす ／ OpenTracks|`神聖なる者.mp3`|
|遺跡|[背教寺院](https://opentracks.com/bgm/detail/20281)|Heitaro Ashibe ／ OpenTracks|`背教寺院.mp3`|
|リザルト|[行雲流水](https://opentracks.com/bgm/detail/23931)|のる ／ OpenTracks|`行雲流水.mp3`|
|Last Stand|[絶望から見いだした希望](https://www.youtube.com/watch?v=sa7XKGc0H_I)|nons works|`絶望から見いだした希望.mp3`|
|メニュー共通|[ボタン素材 その7](https://kopacurve.blog.fc2.com/blog-entry-548.html)|空想曲線 ／ こ・ぱんだ|`free_button_07_v100.zip`|

1. **OpenTracksの3曲**　各曲ページでタイトルを確かめ、規約を読んでMP3をダウンロードします。通常は1曲につき1回です。
2. **Last Stand**　リンク先で説明欄を開き、作者の「BGM利用規約」と「Download」を確認します。作者が指定した配布先のMP3を使います。動画からの録音や変換はしません。
3. **ボタン**　配布記事にある無料版の「その7」を選びます。ZIPの中の `material/004.png`、`material/001_hover.png`、`material/001_click.png` の3枚が対象です。ZIPのまま使えます。すでに解凍済みの場合も3枚をまとめて入れられます。

**ファイル名は変更しなくて大丈夫です。** ツールはファイルの内容を照合し、提出版と同じものだけを配置します。曲のタグ、音量、保存形式、画像サイズを変更すると照合できません。配布版が変わったりリンク切れになったりしたときは、作品名と表示されたメッセージを山本に伝えてください。

## 次の操作

Unityを閉じ、`Downloads` から1つ上の `CanteraRestore` に戻ります。`Restore.cmd` をダブルクリックして復元します。[詳しい手順](Manual.md)で確認できます。

## 共有のルール

[OpenTracksの再配布条件](https://opentracks.com/help/articles/license-prohibitions/)により、原曲を再利用できる状態で仲間に渡すことも制限されます。[nons worksの利用条件](https://www.youtube.com/@nonsworks/about)と[空想曲線の利用規約](https://kopacurve.blog.fc2.com/?no=394)については、開発中の原本共有の範囲が未確認なので各自取得にしています。GitやDiscordにはこのリストの**作品ページ**を共有してください。取得した原本、ZIPや復元済みの素材は送らないでください。
