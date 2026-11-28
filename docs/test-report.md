# Windows 驗證報告

驗證日期為 2026-11-28，環境為 Windows x64、系統 curl 8.13.0、FFmpeg 9.0.2。官方基準為 `739eb8572d8a8a00cfc3701201607dbb1668dd5f`，修改版為 `0.6.0-httpcompat.1`。

## A. 官方基準

SDK 10.0.300 執行 Release clean、build 均成功。原版 DLL 的 `--help` 和 `--version` 都回傳 exit 0。官方 SDK 的還原對 ILCompiler 10.0.8 發出 NU1903 警告。 [Microsoft 安全公告](https://github.com/advisories/GHSA-p3jp-9v83-76w9)

原版使用 `--skip-download` 成功解析 Apple 公開 HLS 測試清單。對本機測試伺服器，成功清單由 .NET 解析，持續拒絕的清單回傳 403 並觸發上游既有重試。 [Apple 的 HLS 測試串流](https://developer.apple.com/streaming/examples/)

## B. 修改版建置與測試

Release build 成功，新增測試 25 通過、0 失敗、0 跳過。其中含 Windows 系統 curl 的 loopback 測試，覆蓋標頭傳輸、exit code 22、同來源重新導向、跨來源重新導向拒絕、超時與取消。範圍測試涵蓋 HTTP 206、`Content-Range` 及實際資料長度。全套結果見下表。

| 測試 | 通過 | 失敗 | 跳過 |
| --- | ---: | ---: | ---: |
| 官方基準，SDK 已在 PATH | 937 | 136 | 0 |
| 修改版全套，SDK 已在 PATH | 961 | 137 | 0 |
| 修改版 fallback 測試 | 25 | 0 | 0 |

兩次全套共有 136 個相同失敗，包含 Windows TLS 暫時金鑰、檔案連結與權限、以及直播測試的逾時等情況。修改版全套另外出現一個直播分片超時測試失敗。獨立重測該測試的兩個參數案例時，原版和修改版均為 2/2 通過。兩套全測仍有失敗。首次未將 SDK 加入 PATH 的基準全測為 900 通過、173 失敗，表格採用修正測試環境後的結果。

在獨立資料夾驗證 Windows x64 單檔版的 `--help`、`--version` 均為 exit 0。官方 Native AOT 的本機嘗試因缺少 Visual C++ linker 停止。ZIP 使用 .NET 10.0.15 self-contained single-file 模式。 [建置與使用方式](build-windows.md)

## C. Manifest、分片與合併

| 來源與模式 | Manifest | 分片 | Merge |
| --- | --- | --- | --- |
| 本機合成 HLS，預設 .NET | 成功解析；拒絕模式保留 403 | — | — |
| 本機合成 HLS，啟用 fallback | .NET 403 後 curl 200，解析成功；持續拒絕時仍回報 403 | 兩個分片，各自 .NET 403 後 curl 成功；伺服器驗證 Referer 與 User-Agent | 產出約 2 秒的 MP4，ffprobe 驗證 |
| Apple 公開 HLS，原版及修改版 | 成功解析 | 每個版本各下載兩個分片，兩個 GET 都是 HTTP 206 | 兩個版本均產出約 19.97 秒的 MP4，ffprobe 驗證 |
| 本機保留的 Surrit 測試，原版 | 同一 URL 與標頭重測為 10 次 .NET 403，exit 1 | 未執行 | 未執行 |
| 本機保留的 Surrit 測試，修改版 | .NET 首次 403，curl 成功取得主清單與子清單，解析成功，exit 0 | 未執行 | 未執行 |

本機保留的 Surrit 測試另以系統 curl 手動重測，HTTP 200 且回應為 601 bytes 的有效 HLS 主清單。此輪驗證該筆主清單可透過新路徑取得。媒體清單及後續下載結果見下節。測試 URL、清單內容、媒體、私人標頭和完整日誌存於本機測試目錄。

## D. 實際 Surrit 分片、合併及 PandexLee 對照

2026-11-28 使用同一筆 720p 媒體清單。清單解析得到 1 條基本媒體流及 2,279 個分片。下載測試以 `--custom-range 0-1` 選取前兩個分片，使用單執行緒，並設 `--download-retry-count 0`。

| 版本與測試條件 | Manifest | 分片與合併 |
| --- | --- | --- |
| 修改版，使用 Windows 的預設代理設定 | .NET 403，共十次。DEBUG 記錄每次因代理路由跳過 curl。 | 未進入分片下載。 |
| 修改版，指定 `--use-system-proxy false` | .NET 403，curl HTTP 200，解析成功。 | 兩個分片各自 .NET 403 後由 curl 取得 HTTP 200。FFmpeg 成功合併，exit 0。 |
| PandexLee `v0.6.0-missav.4`，預設代理設定 | 觸發 curl fallback，解析成功，exit 0。另以停用系統代理重測，清單也成功解析。 | 在預設代理設定下，前兩個分片均觸發 curl fallback，成功合併，exit 0。 |

兩個版本的 MP4 均為 1,087,520 bytes。ffprobe 在兩者均讀得影片及音訊流，時長 8.029344 秒。此輪控制下載範圍為兩個分片及合併。使用者後續的完整成品見下一節。

修改版在 .NET 預計使用代理時保留該路由，因此跳過專為直連執行的 curl。停用系統代理是本次 CLI 測試的明確選擇。PandexLee 使用外部 curl 自身的代理設定，程式沒有相同的代理路由判斷。本樣本中的 PandexLee 成功結果與這個程式差異相符；測試未追蹤 PandexLee 版 curl 的實際網路路由。 [實作比較](upstream-vs-fork.md)

## E. 使用者實機完整下載

在相同樣本的清單解析及兩分片受控測試後，使用者移除 `--skip-download` 進行下載。檢查成品得到 1,730,369,839 bytes 的 MP4。ffprobe 確認影片和音訊流均存在，時長為 9,116.053333 秒，與清單顯示的約 2 小時 31 分 56 秒一致。此輪以成品驗證，並未逐一追蹤所有分片的 HTTP 狀態。

程式省略 `--save-dir` 時使用啟動 PowerShell 的工作目錄。本次產出的 MP4 已移入本機專案的 `m3u8_download/downloads`，並核對搬移前後的 SHA-256。測試網址與影片留在本機。
