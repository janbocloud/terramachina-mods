# TerraMachina MODs

ゲーム「TerraMachina」の非公式 MOD です。
ゲームのファイルは含みません。

| MOD | できること | 動作確認済 |
| --- | --- | --- |
| [blueprint-share](mods/blueprint-share/README.md) | ブループリントツールの設計図を、文字列とファイルで書き出し・取り込みする | v1.0.5・v1.0.6 |
| [creative-mode](mods/creative-mode/README.md) | 選んだセーブデータで、アイテムの取り出し・自由飛行・破壊モード・研究の全解放などを使えるようにする | v1.0.6 |
| [inventory-refill](mods/inventory-refill/README.md) | 持ち物のアイテムの個数を覚えておき、減った分を、倉庫を開いたときに自動で補充する | v1.1.0 |
| [save-copy](mods/save-copy/README.md) | セーブデータをコピーできるようにする | v1.0.6 |
| [slot-extension](mods/slot-extension/README.md) | スロット 1～10 をページで切り替えて、持ち物の 60 マスすべてを、持ち物の画面を開かずに使えるようにする | v1.0.6 |
| [strata-label](mods/strata-label/README.md) | 倉庫の原料の右上に、どのディメンションのどの階層で採れたものかを表示する | v1.0.6 |
| [teleport](mods/teleport/README.md) | ディメンションの電力を使って、画面やマップのカーソルの位置へテレポートする | v1.1.0 |
| [terramachina-wiki-mod](mods/terramachina-wiki-mod/README.md) | 攻略サイトの「植物の圧搾量」で読み込むファイルを、ゲームから書き出す | v1.0.5・v1.0.6 |
| [warehouse-sort](mods/warehouse-sort/README.md) | 倉庫の工業素材を並べ替え（バイオは条件の組み合わせ）、原料を種類・金属・ディメンション・階層で絞り込めるようにする | v1.0.6 |

MOD は、[MOD 管理ツール](manager/README.md)（Windows のアプリ）で入れられる。
ダウンロードは [Releases](https://github.com/janbocloud/terramachina-mods/releases) から。

## バグ報告

[Issues](https://github.com/janbocloud/terramachina-mods/issues) に書いてください。
MOD 管理ツールの「メニュー」→「バグ報告」から開くと、管理ツールと MOD の版が書き込まれた状態になります。
送信には GitHub のアカウントが必要です。

## ビルド

必要なもの：.NET 8 以降の SDK、TerraMachina 本体。

1. ゲームが既定の場所に無いときは、このフォルダに `Local.props` を作って場所を書く（Git には入らない）。

   ```xml
   <Project>
     <PropertyGroup>
       <GameDir>D:\SteamLibrary\steamapps\common\Terra Machina</GameDir>
     </PropertyGroup>
   </Project>
   ```

2. ビルドすると、`dist/mods` に MOD ができる。

   ```powershell
   dotnet build mods/blueprint-share -c Release
   ```

   ```powershell
   dotnet build mods/creative-mode -c Release
   ```

   ```powershell
   dotnet build mods/inventory-refill -c Release
   ```

   ```powershell
   dotnet build mods/save-copy -c Release
   ```

   ```powershell
   dotnet build mods/slot-extension -c Release
   ```

   ```powershell
   dotnet build mods/teleport -c Release
   ```

   ```powershell
   dotnet build mods/terramachina-wiki-mod -c Release
   ```

   ```powershell
   dotnet build mods/strata-label -c Release
   ```

   ```powershell
   dotnet build mods/warehouse-sort -c Release
   ```

   creative-mode・inventory-refill・save-copy・slot-extension・strata-label・teleport・warehouse-sort は、`shared/Mod.props`（共通のビルド設定）と `shared/loader`（MOD の入口）を使う。
   新しい MOD もこれを使う。
   同じ関数を 2 つの MOD がパッチすると、あとの MOD のパッチしか効かない。
   パッチを足すときは、ほかの MOD が使っていない関数かを `mods` の中で検索して確かめる。

3. 形式・検証・取り込みのテスト（ゲームの DLL を使う。画面は出ない）。
   後ろにセーブの `world-v8.json` を書くと、その中の設計図でも往復を確かめる（読むだけで、書き換えない）。

   ```powershell
   dotnet run --project tests/blueprint-share -c Release
   ```

   攻略サイトの生産プランナーが作った設計図（JSON のフォルダ）を、ゲームの検証に通すこともできる。

   ```powershell
   dotnet run --project tests/blueprint-share -c Release -- --planner フォルダ
   ```

   `terramachina-wiki-mod` のテスト。
   後ろに `--site` とサイトの `codex.json` を書くと、品種とスラッグの対応がサイトと同じかも確かめる。

   ```powershell
   dotnet run --project tests/terramachina-wiki-mod -c Release
   ```

4. MOD 管理ツールのビルドとテスト（ゲーム本体は不要。一時フォルダだけを使う）。

   ```powershell
   dotnet build manager -c Release
   ```

   ```powershell
   dotnet run --project tests/manager -c Release
   ```

## 公開

1. 公開先は `Directory.Build.props` の `GitHubRepository`（所有者/リポジトリ）。
2. 新しい版を出すときは、MOD なら `mod.json` の `version`、管理ツールなら `manager/ModManager.csproj` の `Version` を上げる。
   MOD の名前・説明・動作確認済のゲームの版は、MOD のフォルダの `release.json` に書く。
   creative-mode・inventory-refill・save-copy・slot-extension・strata-label・teleport・warehouse-sort では、これが `info.json` として MOD のフォルダにも入り、一覧に載っていないときの名前と説明になる。
3. 配布するファイルと一覧を作る。

   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\release.ps1
   ```

   `dist/release` に zip と exe ができ、`catalog.json` が書き換わる。
   `catalog.json` に同じ版がある MOD と管理ツールは、公開済みとして作り直さない。
   公開する前に作り直すときは `-Rebuild` を付ける。
   同じ版のまま中身を差し替えると SHA-256 が合わなくなり、導入や管理ツールの自動更新ができなくなる。

4. GitHub の Releases に、表示されたタグの名前でファイルを載せる。
   説明に SHA-256 を書く。
5. 新しい MOD は、攻略サイトに `/mods/{MOD のフォルダ名}/` のページを先に作る。
   管理ツールの「説明を見る」は、このページ（英語は `/en/mods/{MOD のフォルダ名}/`）を開く。
   `catalog.json` の `page` は GitHub のままにする。攻略サイトの URL にすると、管理ツール 1.2.1 以前で一覧を読み込めなくなる。
6. `catalog.json` をコミットして `main` に push する。
   管理ツールは `main` の `catalog.json` を読むので、必ずファイルを載せたあとにする。

## ライセンス

[MIT](LICENSE)。
MOD に入っている Harmony も MIT で、ライセンス文は zip の `THIRD-PARTY.txt` にある。
ゲームの名称・画像などの権利は、各権利者に帰属する。
