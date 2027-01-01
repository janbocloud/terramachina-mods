<#
  配布するファイルを dist\release に作り、一覧 (catalog.json) を更新する。公開 (push・Releases) はしない。
    powershell -ExecutionPolicy Bypass -File tools\release.ps1

  - 公開先は Directory.Build.props の GitHubRepository。-Repo でも指定できる
  - catalog.json に同じ版がある MOD と管理ツールは、もう公開したものとして作り直さない (作り直すと SHA-256 が変わり、入れられなくなるため)。
    公開する前に作り直すときは -Rebuild を付ける
#>
param([string]$Repo = '', [string]$Out = '', [string]$Catalog = '', [switch]$Rebuild)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not $Out) { $Out = Join-Path $root 'dist\release' }
if (-not $Catalog) { $Catalog = Join-Path $root 'catalog.json' }
if (-not $Repo) {
  $node = ([xml](Get-Content "$root\Directory.Build.props" -Raw -Encoding UTF8)).SelectSingleNode('//GitHubRepository')
  if ($node) { $Repo = $node.InnerText.Trim() }
}
if ($Repo -notmatch '^[A-Za-z0-9-]+/[A-Za-z0-9._-]+$') { throw '公開先のリポジトリが決まっていません。Directory.Build.props の GitHubRepository に「所有者/リポジトリ」を書いてください。' }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

function Build-Project([string]$path, [string[]]$more) {
  $log = & dotnet build $path -c Release -nologo -v q --no-incremental "-p:GitHubRepository=$Repo" @more
  if ($LASTEXITCODE -ne 0) { $log | Out-Host; throw "ビルドに失敗しました: $path" }
}
function Get-Sha([string]$path) { (Get-FileHash $path -Algorithm SHA256).Hash.ToLowerInvariant() }

$old = @{}
$oldManager = $null
if (Test-Path $Catalog) {
  $before = Get-Content $Catalog -Raw -Encoding UTF8 | ConvertFrom-Json
  $oldManager = $before.manager
  foreach ($m in $before.mods) { $old[$m.id] = $m }
}
New-Item -ItemType Directory -Force $Out | Out-Null
$mods = @(); $files = @()

foreach ($dir in Get-ChildItem "$root\mods" -Directory | Sort-Object Name) {
  if (-not (Test-Path "$($dir.FullName)\release.json")) { continue }
  $manifest = Get-Content "$($dir.FullName)\mod.json" -Raw -Encoding UTF8 | ConvertFrom-Json
  $info = Get-Content "$($dir.FullName)\release.json" -Raw -Encoding UTF8 | ConvertFrom-Json
  $tag = "$($dir.Name)-$($manifest.version)"
  $before = $old[$manifest.id]
  if ($before -and $before.version -eq $manifest.version -and -not $Rebuild) {
    $url = $before.url; $sha = $before.sha256
    "そのまま: $tag (公開済み)"
  } else {
    # 前のビルドの残りを配らないように、空のフォルダへ出す
    $stage = Join-Path $Out "stage\$($dir.Name)"
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    Build-Project (Get-ChildItem $dir.FullName -Filter *.csproj).FullName @("-p:DistDir=$Out\stage")
    Copy-Item "$($dir.FullName)\README.md" $stage
    Copy-Item "$root\LICENSE" $stage
    # ゲームのファイルを配らないための確認
    $game = Get-ChildItem $stage -Recurse -File | Where-Object { $_.Name -match '^(TerraMachina|GodotSharp).*\.(dll|exe|pck)$' }
    if ($game) { throw "ゲームのファイルが入っています: $($game.Name -join ', ')" }
    $zip = Join-Path $Out "$tag.zip"
    if (Test-Path $zip) { Remove-Item $zip }
    $archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
    try {
      foreach ($f in Get-ChildItem $stage -Recurse -File) {
        # 区切りは「/」にする (Windows PowerShell の CreateFromDirectory は「\」になる)
        $name = "$($dir.Name)/" + $f.FullName.Substring($stage.Length + 1).Replace('\', '/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f.FullName, $name)
      }
    } finally { $archive.Dispose() }
    $url = "https://github.com/$Repo/releases/download/$tag/$tag.zip"; $sha = Get-Sha $zip
    $files += [pscustomobject]@{ Tag = $tag; File = $zip; Sha256 = $sha }
  }
  $mods += [ordered]@{
    id = $manifest.id; folder = $dir.Name; version = $manifest.version; game = @($info.game); saveSafe = [bool]$info.saveSafe; name = $info.name; description = $info.description
    page = "https://github.com/$Repo/tree/main/mods/$($dir.Name)"; url = $url; sha256 = $sha
  }
}

$version = ([xml](Get-Content "$root\manager\ModManager.csproj" -Raw -Encoding UTF8)).SelectSingleNode('//Version').InnerText.Trim()
if ($oldManager -and $oldManager.version -eq $version -and -not $Rebuild) {
  # 作り直すと SHA-256 が変わり、自動更新できなくなる
  $manager = $oldManager
  "そのまま: manager-$version (公開済み)"
} else {
  Build-Project "$root\manager\ModManager.csproj" @()
  $exe = Join-Path $Out 'TerraMachinaModManager.exe'
  Copy-Item "$root\manager\bin\Release\net48\TerraMachinaModManager.exe" $exe -Force
  $sha = Get-Sha $exe
  $manager = [ordered]@{
    version = $version; page = "https://github.com/$Repo/releases/tag/manager-$version"
    url = "https://github.com/$Repo/releases/download/manager-$version/TerraMachinaModManager.exe"; sha256 = $sha
  }
  $files += [pscustomobject]@{ Tag = "manager-$version"; File = $exe; Sha256 = $sha }
}
if (Test-Path "$Out\stage") { Remove-Item "$Out\stage" -Recurse -Force }

$body = [ordered]@{ schemaVersion = 1; manager = $manager; mods = $mods }
[IO.File]::WriteAllText($Catalog, ($body | ConvertTo-Json -Depth 8) + "`n", (New-Object Text.UTF8Encoding $false))

# 配布物に、PC のフォルダ名や利用者名が残っていないかを見る
# (利用者名は公開先の名前と同じことがあるので、フォルダ名の形で探す)
$words = @("Users\$env:USERNAME", "Users/$env:USERNAME", $root, $root.Replace('\', '/'))
$checks = @($files | ForEach-Object { $_.File }) + $Catalog
foreach ($path in $checks) {
  $streams = if ($path -like '*.zip') { $z = [IO.Compression.ZipFile]::OpenRead($path); $z.Entries | ForEach-Object { $m = New-Object IO.MemoryStream; $s = $_.Open(); $s.CopyTo($m); $s.Dispose(); , $m.ToArray() }; $z.Dispose() } else { , [IO.File]::ReadAllBytes($path) }
  foreach ($bytes in $streams) {
    foreach ($encoding in [Text.Encoding]::UTF8, [Text.Encoding]::Unicode) {
      $text = $encoding.GetString($bytes)
      foreach ($word in $words) { if ($text.IndexOf($word, [StringComparison]::OrdinalIgnoreCase) -ge 0) { throw "配布物に PC の情報が入っています: $path ($word)" } }
    }
  }
}
"一覧: $Catalog"
$files | Format-List
