# 專案狀態

最後更新 2026-11-28。此文件是 N_m3u8DL-RE 個人 fork 的交接入口，包含目前的實作、發行版本、測試與已知限制。

## 目前結果

- 修改版可用於這筆實際 Surrit 樣本的完整下載。使用者以直連設定執行下載後，產出 1,730,369,839 bytes 的 MP4。ffprobe 讀得影片與音訊流，時長 9,116.053333 秒（約 2 小時 31 分 56 秒），與清單顯示時長一致。完整成品已搬進本機專案的 `m3u8_download/downloads`，搬移前後 SHA-256 一致。
- 受控的兩分片測試中，修改版的清單和兩個分片各自先收到 .NET HTTP 403，再由 curl 取得 HTTP 200。FFmpeg 成功合併，程式以 exit 0 結束。PandexLee `v0.6.0-missav.4` 在同一樣本也成功下載兩個分片並合併。兩版輸出的時長均約 8.03 秒。
- 官方基準曾在本機樣本連續收到 403。這筆完整下載沒有逐一核對全部分片的傳輸記錄。伺服器或 CDN 拒絕 .NET 請求的判定、其他來源及其他代理環境仍待驗證。 [完整測試報告](test-report.md)

## 使用方式與輸出位置

`--skip-download` 在解析清單後停止。移除此參數即可下載；加上 `--custom-range 0-1` 可限制為所選串流的前兩個分片。一般 HLS 流程需要 FFmpeg，明確啟用 fallback 時另需 Windows 的 `curl.exe` 7.84 以上。

修改版只在指定 origin 的 GET 回傳 403，且 .NET 請求走直連時，才執行 curl。若日誌顯示 `curl GET skipped because the .NET request uses a proxy`，且該環境允許直連，可在該次執行指定 `--use-system-proxy false`。如有自訂代理參數，該設定仍優先。 [備援設計與指令](http-fallback-design.md)

省略 `--save-dir` 時，成品預設存到啟動 PowerShell 的目前工作目錄。`--save-dir` 可明確指定成品位置，`--tmp-dir` 可指定暫存位置。這次完整下載因啟動目錄而落在專案外，已搬入專案的下載資料夾。

## 程式碼與發行版本

- 開發分支為 `fix/surrit-http-403`。官方基準為 `739eb8572d8a8a00cfc3701201607dbb1668dd5f`。
- `HTTPUtil.SendGetAsync` 把 Manifest 和分片接到共同備援入口。先由 .NET 發送請求，符合條件時以 curl 傳送相同 URL 和必要標頭。curl 回應交回標準解析及下載流程，包含 byte-range 回應驗證。同來源跳轉沿用新版流程，跨來源 curl 跳轉會拒絕。PandexLee 的舊實作採主機尾碼判斷，並使用 curl 自身的代理設定。 [程式碼比較](upstream-vs-fork.md)
- Windows x64 預發行版 `v0.6.0-httpcompat.1` 對應建置提交 `7658ef9ea85eccd9086cfde6e12364188c3779b4`。本機 Windows ZIP 為 .NET 10.0.15 自包含單檔。GitHub 上的 Windows ZIP 已移除。本機 Native AOT 嘗試因缺少 Visual C++ linker 停止。 [建置說明](build-windows.md) · [預發行頁](https://github.com/j0926201370-sys/N_m3u8DL-RE/releases/tag/v0.6.0-httpcompat.1)
- 官方全套測試 937 通過、136 失敗；修改版全套 961 通過、137 失敗。新增的 25 個 fallback 測試均通過。兩版共有 136 個相同失敗，修改版另有一個直播分片超時案例，單獨重測時兩版各 2/2 通過。 [測試明細](test-report.md)

## 本機與公開資料

本機桌面的專案專用資料夾包含 Git checkout、SDK、發行成品、測試資料和整理清單。測試樣本網址、完整日誌、標頭、Manifest、影片、分片和個人路徑僅存本機。GitHub 保留原始碼、測試程式與整理後的技術記錄。Windows EXE 和 ZIP 留在本機。
