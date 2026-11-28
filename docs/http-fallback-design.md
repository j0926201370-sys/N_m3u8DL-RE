# curl fallback

```powershell
.\N_m3u8DL-RE.exe $manifest --no-config --skip-download --auto-select `
  --curl-fallback-origin https://media.example --use-system-proxy false `
  --log-level DEBUG -H "Referer: https://player.example/"
```

啟用範圍是單一 origin，即 scheme、host、port 完全相符。接受 HTTPS 與本機測試用的 loopback HTTP。只有已接入的 Manifest 和一般分片 GET 收到 .NET HTTP 403 才會啟動 curl。金鑰、POST、整檔下載和其他狀態沿用原有路徑。省略 `--curl-fallback-origin` 可比較 .NET 行為。

每次符合條件的 GET 最多啟動一次 curl，curl 自己的重試次數是零。外層仍依上游策略重試，首次載入 Manifest 最多十個嘗試，分片依 `--download-retry-count`。有代理路由的請求會記錄跳過 fallback。若來源可以直連，`--use-system-proxy false` 可讓這次執行直連；若有 `--custom-proxy`，它仍優先。Cookie 檔、網路介面綁定及全域限速選項與此模式互斥。一般請求標頭與明確的 `Cookie` 標頭會一併傳遞，預設 Cookie 容器的匹配值可在沒有明確 Cookie 時供 curl 使用。curl 回應的 `Set-Cookie` 不會寫回 .NET 容器。

curl 從標準輸入讀取 URL 與標頭，停用使用者 curl 設定，保持 curl 的預設憑證驗證。Windows 執行系統目錄下的 `curl.exe`。同 origin 的重新導向由上游以 .NET 再次請求，共用原有的跳轉上限。curl 的跨 origin 重新導向視為失敗。錯誤時原始 .NET 403 保留，診斷會記錄 curl 失敗原因。

回應透過帶刪除旗標的暫存檔交回既有解析及下載路徑。每個回應限制在 32 MiB，curl 嘗試上限為 30 秒或較短的設定值，外層取消或直播截止時間也能終止程序。byte range 分片必須收到符合該請求的 HTTP 206 與 `Content-Range`，且內容長度需一致。由於 fallback 先收取完整個別回應，較大的分片、受限速的工作或需依賴 curl 回應新 Cookie 的來源宜使用 .NET 原本的路徑。

偵錯記錄用 `.NET HTTP/…` 和 `curl GET succeeded` 描述實際結果。上游 DEBUG 也會印出 URL 和標頭，使用私人請求時請將紀錄留在本機。

用直連驗證下載時，移除 `--skip-download` 並加上 `--custom-range 0-1`，即可下載所選串流前兩個分片並驗證 FFmpeg 合併。實際來源的條件與結果見 [測試報告](test-report.md)。
