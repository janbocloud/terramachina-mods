# TerraMachina MOD 管理ツール

TerraMachina の MOD を、導入・更新・有効と無効の切り替え・削除する Windows のアプリ。
Windows 10・11 で動く。
ほかに入れるものはなく、`TerraMachinaModManager.exe` を好きな場所に置いて開く。

## 初めて開くとき

署名のないアプリなので、「Windows によって PC が保護されました」と出ることがある。
開く前に、ファイルが配布元のものと同じかを確かめられる。

1. ダウンロードしたフォルダで、次のコマンドを実行する。

   ```powershell
   Get-FileHash .\TerraMachinaModManager.exe -Algorithm SHA256
   ```

2. 出てきた値が、ダウンロードしたページに書いてある SHA-256 と同じことを確かめる。
3. 同じなら、警告の「詳細情報」→「実行」を押す。

## できること

| 操作 | 動き |
| --- | --- |
| 導入・更新 | 配布元から zip を取り、SHA-256 が一覧と同じときだけ入れる。失敗したら前の版に戻す。 |
| zip から追加 | ほかの人が作った MOD を入れる。zip を画面にドラッグしてもよい。安全かどうかは確認できない。 |
| 有効・無効 | MOD のフォルダを `mods` と `mods-disabled` の間で移す。MOD の中身は変えない。 |
| 削除 | MOD のフォルダをごみ箱に移す。 |
| 説明を見る | 攻略サイトの MOD のページを、ブラウザーで開く。 |
| ゲームを起動 | Steam から起動する。 |
| メニュー | 設定（言語）・使い方・バグ報告・リンク・クレジット。 |

- 言語は、選ぶまでは Windows の表示言語に合わせる（日本語なら日本語、ほかは英語）。
- ゲームの実行中は、MOD を変更できない。
- 通信できないときも、入れてある MOD の管理はできる。
- 通信するのは、一覧と zip を取るときだけ（GitHub）。
- 「バグ報告」は、管理ツールの版と、入れてある MOD の ID・版・有効か無効かを書き込んだ GitHub の Issues の画面を、ブラウザーで開く。
  送信はしない。
  フォルダの場所や利用者名は書き込まない。
- MOD の場所は `%APPDATA%\Godot\app_userdata\TerraMachina\mods`。
  ゲームと同じく、環境変数 `TERRAMACHINA_MODS_DIR` があればその場所を使う。
- 一覧の控えと言語の設定は `%LOCALAPPDATA%\TerraMachinaModManager` に置く。
  アプリをやめるときは、exe とこのフォルダを消す。

## 作り

- `Core/` は画面のない処理で、`tests/manager` から確かめる。
- 左上のゲームのロゴは、この PC の Steam がライブラリ用に持っている画像（`appcache/librarycache/5339480`）を読む。
  配布物にゲームの画像を入れないため。見つからないときは、文字の題名を出す。
- 展開と入れ替えは、`mods` のとなりの `mods-work` で行う。
  途中で終わったときは、次に開いたときに元の MOD へ戻す。
- zip は、フォルダの外へ出る名前・Windows で使えない名前・多すぎるファイル・大きすぎる中身を断る。
- 一覧と zip の URL は、公開先のリポジトリの中だけを受け付ける。

動作を確かめるときは、普段の MOD に触れないように場所を変えて開ける。

```powershell
.\TerraMachinaModManager.exe --mods C:\test\mods --data C:\test\data --catalog C:\test\release --lang ja
```

`--catalog` には、`catalog.json` と zip を置いたフォルダを書く。
