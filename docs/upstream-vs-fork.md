# 官方與社群版本的 HTTP 路徑

| 版本 | 基準 | 請求流程 |
| --- | --- | --- |
| 官方 `v0.6.0-beta` | `df70f0b3da0c630bd413bf617e758051f6b64757` | `HttpClientHandler`，手動處理重新導向，`EnsureSuccessStatusCode` 將 403 轉成例外。Client 預設為 HTTP/2 與 `RequestVersionOrHigher`，但直接建立的 request 並未複製這兩項設定。 |
| PandexLee `v0.6.0-missav.4` | `7bee5b33963f1c2615340a2fdd7cd54801efe19f` | 舊版的 Manifest 方法及分片下載捕捉 `HttpRequestException`，以主機尾碼判斷是否使用 curl。 |
| 官方 `main` | `739eb8572d8a8a00cfc3701201607dbb1668dd5f` | `SocketsHttpHandler`、Cookie handler、回應偵錯記錄、明確的 request factory。預設 HTTP/1.1，`--http-version 2` 可嘗試 HTTP/2 並協商到 1.1。 |

PandexLee 的核心提交新增 `Common/Util/CurlUtil.cs` 與 `Tests/Common/Util/CurlUtilTests.cs`，修改 `Common/Util/HTTPUtil.cs`、`Util/DownloadUtil.cs`、`CommandLine/CommandInvoker.cs`、`N_m3u8DL-RE.csproj`。curl 透過外部程序執行，設定 headers、range、解壓與重新導向，從 stdout 串流存檔並檢查 exit code。核心提交在 curl 回傳非零時嘗試刪除輸出並拋出例外，程序失敗時嘗試終止。舊 fallback 回傳原始清單 URL，curl 跳轉後的最終 URL 未交給清單解析器。該 tag 另外包含瀏覽器舊 URL protocol 的解析與登錄。 [核心提交](https://github.com/PandexLee/N_m3u8DL-RE/commit/2465339375dcd8ff48a11e9ee12a1a41068ea88e)

目前的 `Program.cs` 設定 HTTP 版本、全域超時、代理、網路介面及 Cookie 檔，再將 `-H` 標頭傳給 parser 和下載流程。`StreamExtractor.cs` 使用 `HTTPUtil.GetWebSourceResultAsync`，由上游的內容檢測判斷格式和保留最終 URL。VOD 的 `SimpleDownloadManager` 經由 `SimpleDownloader` 呼叫 `DownloadUtil`，由其處理分片、byte range、限速、下載中斷及檔案寫入。高階下載流程仍負責解密與合併。 [官方 main 基準](https://github.com/nilaoda/N_m3u8DL-RE/tree/739eb8572d8a8a00cfc3701201607dbb1668dd5f)

本分支移植 .NET 優先、必要時以第二個 HTTP 客戶端重試的構想，沿用上游的 Manifest 解析和分片寫入，並以確切 origin 與 403 縮小觸發範圍。舊版協定登錄、尾碼規則、所有 HTTP 例外均重試、curl 自動跨來源重新導向與舊版 HTTP 方法均留在社群版。 [實作細節](http-fallback-design.md)

## 程式碼如何移植，以及同一樣本的結果

- `CommandInvoker` 解析 `--curl-fallback-origin`，`Program` 將其配置給 `HTTPUtil`。範圍由 scheme、host 和 port 共同決定。
- `HTTPUtil.SendGetAsync` 先呼叫 .NET。對明確來源的 GET 403，且 .NET 使用直連時，最多啟動一次 curl。若 curl 失敗，保留 .NET 的 403，DEBUG 記錄失敗原因。Manifest 的 `GetWebSourceResultAsync` 和分片的 `DownloadUtil` 都使用此入口。
- `CurlFallback` 將 URL 和有效請求標頭由 stdin 傳入系統 curl，限制回應大小與等待時間，並將暫存串流包成 `HttpResponseMessage`。同來源重新導向由原流程接續；跨來源重新導向會拒絕。byte-range 分片驗證 HTTP 206、`Content-Range` 和實際長度。Manifest 仍走現行的格式判斷與解析，分片仍走原有寫入及合併流程。
- PandexLee 的舊版在幾個 HTTP 方法個別捕獲 `HttpRequestException`，以 `EndsWith("surrit.com")` 選擇來源。Manifest 分支讀回 bytes 並用 UTF-8 解碼，分片分支讓 curl 寫入目標檔，curl 自行處理重新導向並使用自己的代理設定。當時的補丁建在 `v0.6.0-beta` 附近；現行 main 改用共享請求工廠和 `WebSourceResult`，所以需要重新接入這兩條路徑。
- 同一實際樣本上，PandexLee 與修改版都成功解析清單並合併兩個分片。修改版的失敗情境是啟用系統代理時觸發本分支的跳過規則；加入 `--use-system-proxy false` 後成功。 [對照結果](test-report.md#d-實際-surrit-分片合併及-pandexlee-對照)
