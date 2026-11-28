# Windows x64 建置

Solution 位於 `src/N_m3u8DL-RE.sln`。主程式、Common、Parser、Tests 均以 `net10.0` 為目標。官方基準沒有 `global.json`，官方工作流程使用 SDK 10.0.300。請先確認 `dotnet --version`。測試會以 `dotnet` 啟動子程序，因此 SDK 目錄須在目前 shell 的 PATH。 [官方工作流程](https://github.com/nilaoda/N_m3u8DL-RE/blob/739eb8572d8a8a00cfc3701201607dbb1668dd5f/.github/workflows/build_latest.yml)

## 原版驗證

在官方基準 checkout 與 SDK 10.0.300 下執行。

```powershell
dotnet clean src/N_m3u8DL-RE.sln -c Release
dotnet build src/N_m3u8DL-RE.sln -c Release
dotnet test src/N_m3u8DL-RE.sln -c Release --no-build
dotnet src/N_m3u8DL-RE/bin/Release/net10.0/N_m3u8DL-RE.dll --no-config --help
dotnet src/N_m3u8DL-RE/bin/Release/net10.0/N_m3u8DL-RE.dll --no-config --version
```

## 修改版 Windows x64

官方的 `dotnet publish src/N_m3u8DL-RE -r win-x64 -c Release` 搭配專案的 `PublishAot=true` 產生 Native AOT EXE。Windows 原生連結需要 Visual C++ 工具鏈與 Windows SDK。此預發行版使用 SDK 10.0.404 與已更新的 .NET runtime 10.0.15 發布為 self-contained、single-file 的 Windows x64 EXE，終端使用者無須另裝 .NET。原生 runtime DLL 由單檔內的內容在啟動時解包。 [Microsoft .NET 10 發行記錄](https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/10.0/releases.json)

```powershell
$out = Join-Path (Split-Path (Get-Location).Path) 'm3u8_download\bin\custom\v0.6.0-httpcompat.1'
$artifacts = Join-Path (Split-Path (Get-Location).Path) 'm3u8_download\logs\build\publish-artifacts'
dotnet publish src/N_m3u8DL-RE -r win-x64 -c Release --self-contained true `
  -p:PublishAot=false -p:PublishSingleFile=true -p:RuntimeFrameworkVersion=10.0.15 `
  -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -p:DebugType=None -p:DebugSymbols=false -p:BuildDate=20261128 `
  --artifacts-path $artifacts -o $out
& (Join-Path $out 'N_m3u8DL-RE.exe') --no-config --version
& (Join-Path $out 'N_m3u8DL-RE.exe') --no-config --help
```

發行 ZIP 的根目錄含 EXE、原專案 MIT 授權、.NET 授權與第三方聲明，以及隨附 NuGet 套件的授權。解壓後直接執行 EXE。一般 HLS 流程在下載或 `--skip-download` 模式下都會先檢查 FFmpeg。請透過 PATH 或 `--ffmpeg-binary-path` 提供它。`--help` 和 `--version` 可在未安裝 FFmpeg 時執行。明確啟用 curl fallback 時，Windows 需有內建 `curl.exe` 7.84 以上，以支援程式讀取伺服器回應標頭。預設 HTTP 路徑由 .NET 處理。
