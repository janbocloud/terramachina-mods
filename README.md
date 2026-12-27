# TerraMachina MODs

ゲーム「TerraMachina」の非公式 MOD です。
ゲームのファイルは含みません。

| MOD | できること | 確認したゲームの版 |
| --- | --- | --- |
| [blueprint-share](mods/blueprint-share/README.md) | ブループリントツールの設計図を、文字列とファイルで書き出し・取り込みする | v1.0.5 |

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

2. ビルドすると、`dist/mods/blueprint-share` に MOD ができる。

   ```powershell
   dotnet build mods/blueprint-share -c Release
   ```

3. 形式・検証・取り込みのテスト（ゲームの DLL を使う。画面は出ない）。
   後ろにセーブの `world-v8.json` を書くと、その中の設計図でも往復を確かめる（読むだけで、書き換えない）。

   ```powershell
   dotnet run --project tests/blueprint-share -c Release
   ```

   攻略サイトの生産プランナーが作った設計図（JSON のフォルダ）を、ゲームの検証に通すこともできる。

   ```powershell
   dotnet run --project tests/blueprint-share -c Release -- --planner フォルダ
   ```
