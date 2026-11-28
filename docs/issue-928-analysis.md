# Issue #928 的 HTTP 403

回報者於 2026-07-03 表示原本可取得的 HLS 清單開始回傳 403。PandexLee 在 7 月回覆已推出修正版。回報者後續仍貼出 curl exit code 22 和連續 403，說明早期 fallback 並未在所有情境成功。維護者 nilaoda 在 2026-09-29 示範以 `-H "Referer: https://missav.ws"` 取得清單，並將 issue 標記為完成。 [Issue #928](https://github.com/nilaoda/N_m3u8DL-RE/issues/928)

使用者的先前 Windows 實驗記錄了官方 Release 20260628 加上 Referer 仍得到 403。curl 8.13.0 使用相同 URL、Referer 和 User-Agent 得到 200 與約 74 KB 的 `#EXTM3U` 清單。省略 Referer 時 curl 得到 403。改動已實測的 User-Agent、Cache-Control、Accept-Encoding 與 Accept 後，curl 仍可取得 200。重測結果與適用範圍見 [測試報告](test-report.md)。

此機的 Windows curl 8.13.0 使用 Schannel，`curl --version` 的功能列表沒有 HTTP2。因此，在所述實驗中，HTTP/2 並非 curl 成功的前提。公開討論的 TLS 或 HTTP/2 推測沒有伺服器端記錄佐證。可能相關的變數包括應用的 TLS 實作、請求標頭在傳輸層的實際呈現、重新導向、代理與 CDN 規則。

後續若可使用具測試權限的固定樣本，記錄兩個客戶端的最終來源、HTTP 版本、狀態與有無 Referer，並請來源維運方對應伺服器端判定。重測資料保留於本機。
