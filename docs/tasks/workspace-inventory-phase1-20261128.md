# Codex 任務：本機 N_m3u8DL-RE 專案完整盤點（Phase 1，禁止整理）

## 目標與交接
ChatGPT 需要取得使用者本機專案資料夾的**完整**檔案／目錄清單，先審核結構、重複檔、不同版本 EXE、原始碼、編譯產物、影片與日誌，**再決定**如何整理。這一階段只盤點及發布報告，不搬移、不刪除、不重新命名、不覆蓋現有檔案。

主要位置：
- `D:\桌面\codex_dev1\m3u8_download`（既有測試工作區）
- `D:\桌面\codex_dev1\N_m3u8DL-RE-dev`（先確認是否為實際 Git checkout）
- `D:\桌面\codex_dev1`（確認其下其他與 N_m3u8DL-RE 相關的專案資料夾／檔案）

以上是**候選**位置；請以實際存在的目錄為準，不要假設名稱一定相符。先列出 `codex_dev1` 第一層，再完整掃描與 N_m3u8DL-RE 相關的目錄。不要掃描其他磁碟、桌面上無關目錄或使用者家目錄。

## 絕對限制
1. 本階段只進行唯讀檔案盤點與必要 Git 報告輸出；允許在**專案 Git repo** 新增審查報告並 commit/push，不得改動本機受盤點資料。
2. **禁止刪除、移動、重新命名、清理、覆蓋、合併、解壓、編譯、執行 EXE 或下載影片**；也不要修改其他 Repo 的 Git 工作樹、清理未追蹤檔、執行 `git clean` 或 `git reset --hard`。
3. 清單不得因為檔案太大、隱藏屬性、特殊副檔名或不認得用途就省略任何檔案。使用者明確要求完整盤點，不必因一般檔名／路徑敏感性而省略。
4. 不要將實際影片、BIN/EXE/ZIP、完整 Log、Cookie、Token、密碼檔或原始下載資料複製進 GitHub；**完整盤點指完整檔案清單與 metadata，不是公開備份所有檔案內容**。GitHub 僅儲存清單及技術分析。
5. 如果遇到權限不足、reparse point / symlink、無法讀取或太大量檔案，必須列出未能完整盤點的路徑及原因；不能悄悄跳過。Symlink 記錄本身及目的地，但不要跟隨到掃描範圍外。
6. 不要替 ChatGPT 決定最終資料夾架構，也不要提前執行整理。

## 全量清單（機器可閱讀）
產出按頂層目錄分割的 UTF-8 CSV 或 TSV，確保**所有相關專案目錄**的每一個 File、Directory 都有一筆紀錄，包含隱藏檔、Git metadata、bin/obj、下載影片及 temp，僅對列出失敗的路徑允許例外。

至少包含欄位：
- `scope_root`、`relative_path`、`item_type`（file/directory/symlink）
- `size_bytes`（檔案）、`last_write_time_utc`、`extension`
- `attributes` / `link_target`（若有）
- `category_guess`（Source、Git metadata、Build、Runtime、Release、Downloaded Media、Manifest、Logs、Scripts、Temp、Dependency、Unknown）
- `category_confidence`（high/medium/low）
- `hash_sha256`（必要時只針對 EXE、DLL、ZIP、M3U8、腳本與候選重複檔計算；>100 MiB 檔案可填 `not-calculated-large-file`，不因此省略清單）

清單應按相對路徑排序，不可只輸出 `tree /F` 的節錄。若某份清單超過 GitHub 單檔合理大小，分割成多個 CSV/TSV 檔，並在索引寫明各檔範圍、檔案數及合計。盡量避免反覆雜湊大型影片。對於大目錄可批次串流列舉以免記憶體爆量。

## 人類易讀報告
產出：
1. `INDEX.md`：盤點時間、掃描根目錄、總檔案／資料夾數、總大小、未完成項與所有子報告連結。
2. `tree-summary.md`：至少頂層 3～5 層的完整資料夾架構，逐頂層資料夾檔案數與總大小；大型資料夾用數量摘要，但完整細目必須存在 CSV/TSV。
3. `classification.md`：每類檔案的用途和候選整理方向，特別區分官方、PandexLee、Codex 自建 EXE；Git checkout；SDK；FFmpeg/curl；下載影片；M3U8；temp；log；備份。
4. `duplicates.md`：同名不同版本、同雜湊重複檔、可能過期 Build/ZIP、任何可疑混放現象。不要把同名檔案直接判成重複，必須分清不同 SHA、版本。
5. `git-checkouts.md`：每個 Git checkout 的絕對路徑、origin/upstream、branch、HEAD SHA、`git status --short`，區分 tracked、untracked 和 ignored；此報告只讀，不要變更 repo。
6. `proposed-actions.md`：擬議的 MOVE / KEEP / ARCHIVE / DELETE CANDIDATE／UNKNOWN 分類與原因、預計目的路徑、潛在風險及可逆方式。**僅提案，不執行**。未知檔案不得列為可刪。
7. `scan-errors.md`：列舉失敗與權限問題；若無錯誤請明確寫零件。

請附上能驗證全量性的摘要：各分割清單檔案數合計應等於掃描出的全域檔案數；目錄數同理。另確認 CSV/TSV 無截斷、無重複列舉。可以額外附 PowerShell 盤點腳本於報告目錄，但不要要求使用者手動匯出清單。

## 提交方式
- Repo：`j0926201370-sys/N_m3u8DL-RE`
- 以既有 `fix/surrit-http-403` 為基礎建立獨立審核分支 `audit/workspace-inventory-20261128`（存在則先檢查，不要覆蓋既有資料）。
- 將所有盤點報告及 CSV/TSV 放在 `docs/workspace-audit/2026-11-28/`。
- 只 commit 這些報告與盤點腳本；不得提交影片、BIN、暫存檔、完整日誌或任意其他本機資料。
- Push 該 audit 分支，不要直接 Merge 到 main 或修正分支。
- 最後回覆完整 GitHub **INDEX.md** URL、分支、Commit SHA、掃描根目錄、掃描總數、未成功掃描的路徑與原因。

**Phase 1 結束條件：報告已推送，等待 ChatGPT 查看並提出 Phase 2 的確切搬移／刪除指令。不要在 Phase 1 自行整理。**
