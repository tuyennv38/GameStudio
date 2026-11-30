---
name: clone-game-orchestrator
description: Quy trình tổng thể từ video gameplay (và XAPK nếu có) đến project Unity giống hệt bản three.js về asset, gameplay, hiệu ứng: phân tích video → gom asset → dựng demo three.js (sẵn sàng port) → người dùng nghiệm thu/chỉnh → export sang Unity. Điều phối các skill con, giữ cấu trúc thư mục chung và pipeline_state.json. Gọi bằng /clone-game-orchestrator.
argument-hint: "<tên game nói tự nhiên, vd: food run 2> hoặc ROOT=<đường dẫn> (video + xapk để trong thư mục game/00_input) [NAME=<TênGame>] [step <1-5> | continue | sync-unity] [UNITY_VERSION=<chỉ khi tới bước 5>]"
---

# clone-game-orchestrator: video (+ xapk) → three.js → (nghiệm thu) → Unity

**Bước 0 (bắt buộc): kiểm tra công cụ.** Chạy `powershell -NoProfile -ExecutionPolicy Bypass -File .agents/skills/clone-game-orchestrator/scripts/check_env.ps1 -Skill all`. Thiếu thì báo người dùng, hoặc thêm `-Install` để tự cài (winget/tải tool; **không bao giờ tự cài Unity Editor**). Exit 1 = còn thiếu: không chạy tiếp cho tới khi đủ.


`<skill>` = thư mục chứa file này. `<W>` = **thư mục gốc của game** (`ROOT`, ví dụ `Food Run 2/`, đặt ở đâu cũng được; kiểu cũ vẫn dùng được: `workspace_output/<slug>`). Mọi thư mục `00_input … 05_unity` nằm **bên trong** `<W>`. Quy tắc chung: `AGENTS.md`.
Đích cuối: **project Unity giống bản three.js**: cùng asset (từng byte), cùng gameplay (trace), cùng hiệu ứng.

## Sơ đồ

```text
VIDEO ─▶ [1] Phân tích video ──▶ gameplay_spec + checklist
XAPK? ─▶ [2] Gom asset (nếu có xapk) ─▶ 02_assets/gameplay + MANIFEST
              ▼
         [3] Dựng three.js (sẵn sàng port) ─▶ 03_threejs + trace
              ▼
         [4] ▶ CỔNG NGHIỆM THU của người dùng (xem demo, góp ý, sửa vòng lặp) ◀─┐ chỉnh sửa
              ▼ HUMAN_ACCEPTED (chỉ người dùng đặt)                              │
         [5] Export Unity (người dùng gọi, chỉ định phiên bản) ─▶ 05_unity ──────┘ (chỉnh sửa về sau → sync)
```

| Bước | Skill/công cụ dùng | Đầu ra chính | Cổng sang bước sau |
|---|---|---|---|
| 1 | `game-video-analyst` (agent `game-designer-analyst`) | `01_design/`: overview, `gameplay_spec.md`, `acceptance_checklist.md`, ảnh mốc | có spec + checklist, người dùng đã đọc mục GAP |
| 2 | `asset-warehouse` (Unity) **hoặc** `scripts/carve_png.mjs` + `contact_sheet.ps1` (engine khác); bỏ qua nếu không có xapk | `02_assets/gameplay/` + `MANIFEST.tsv` | người dùng duyệt danh sách asset (hoặc `SKIPPED`) |
| 3 | `code-threejs` | `03_threejs/` + trace + `UNITY_PORTING.md` (A–I) | `check:layers`, `test:sim` xanh; `WAITING_HUMAN_REVIEW` |
| 4 | (người dùng) + `code-threejs` ở chế độ sửa | `04_review/REVIEW_LOG.md`, bản three.js đã chỉnh | **người dùng** đặt `HUMAN_ACCEPTED` |
| 5 | `threejs-to-unity` + `scripts/check_asset_parity.mjs` | `05_unity/<Name>/` | parity logic + asset + hiệu ứng (mục "Cổng cuối") |

Quy trình Unity-trước cũ đã bỏ. Chỉ dùng chung `asset-warehouse` và `game-video-analyst`.

## Orchestrator và subagent

Skill này là **orchestrator chạy ở phiên chính**: giữ `pipeline_state.json`, nói chuyện với người dùng, kiểm kết quả. Việc dài/độc lập giao cho subagent trong `.agents/agents/`: bước 1 `game-designer-analyst`, bước 3 và các vòng sửa ở bước 4 `threejs-prototype-developer`, bước 5 `unity-port-engineer`. Bảng "ai làm gì", quy tắc và mẫu prompt: `references/DELEGATION.md`. Phiên chính **kiểm lại** kết quả bằng lệnh (không tin báo cáo suông).
Cài đặt trên máy/repo mới: chạy `.agents/install.ps1` (sinh lối vào `/` và chép subagent sang `.claude/`, con trỏ subagent sang `.cursor/` và `.codex/`; Cursor/Codex tự đọc `.agents/skills`, gọi bằng `/clone-game-orchestrator` hoặc `$clone-game-orchestrator`).

## Đầu vào và điều phối

| Biến | Là gì |
|---|---|
| `ROOT` (tuỳ chọn) | thư mục gốc của game; **bình thường chỉ cần nói tên** (xem dưới), không phải nhớ đường dẫn (tên và vị trí tuỳ ý, ví dụ `Food Run 2`). Bạn chỉ cần đặt **video gameplay** (bắt buộc) và **`.xapk/.apk`** (tuỳ chọn; không có thì bỏ bước 2) vào `ROOT/00_input/`; các thư mục 01…05 tự tạo trong `ROOT` |
| `NAME` | tên PascalCase (namespace C#, thư mục asset); mặc định suy ra từ tên thư mục (`Food Run 2` → `FoodRun2`) |
| `VIDEO`, `XAPK` | chỉ cần khi file không nằm trong `ROOT/00_input` (đường dẫn tới file; có thể chép vào bằng `-CopyInputs`) |
| `UNITY_VERSION` | chỉ cần ở bước 5, **do người dùng chỉ định** |

**Bạn không cần nhớ tên thư mục hay đường dẫn**: chỉ nói tên game theo cách tự nhiên ("food run 2", "tiếp tục game food run", "foodrun2"). Skill tìm thư mục bằng `node <skill>/scripts/find_game.mjs "<điều bạn nói>"` (so khớp mờ: không phân biệt hoa thường, dấu cách, `_`, `-`, `+`; chịu được gõ sai nhẹ; tìm ở thư mục hiện tại, gốc repo và `workspace_output/`):
- **một kết quả rõ ràng** (exit 0): dùng luôn và nói lại "dùng thư mục X";
- **nhiều ứng viên** (exit 3): liệt kê (kèm trạng thái và bước đang dở) và hỏi chọn cái nào, hoặc tạo game mới;
- **không thấy** (exit 4): hỏi muốn tạo mới ở đâu (mặc định: thư mục `<tên>` ngay cạnh `.agents`), rồi chạy `init_workspace.ps1`;
- bạn không nói tên nào ("tiếp tục đi"): chạy `find_game.mjs --list`; chỉ có một game đang dở thì dùng nó, nhiều game thì hỏi.
Video/xapk tự tìm trong `<thư mục game>/00_input` (rồi ở gốc và thư mục con cấp 1) trước khi hỏi.

0. **Tìm thư mục game** từ tên bạn nói (`scripts/find_game.mjs`, xem trên); chưa có thì tạo mới.
1. **Khởi tạo (lần đầu):** `powershell -NoProfile -ExecutionPolicy Bypass -File <skill>/scripts/init_workspace.ps1 -Root "<ROOT>" [-Name <Name>] [-AdoptInputs] [-GitInit]` → tạo `01_design`, `02_assets`, `03_threejs`, `04_review`, `05_unity`, `logs` **ngay trong ROOT**, tự tìm video/xapk (trong `00_input`; nằm rải rác thì `-AdoptInputs` chuyển vào `00_input`), ghi `README.md`, `pipeline_state.json`, `.gitignore`. Kiểu cũ: `-Slug <slug>` tạo `workspace_output/<slug>`. Xem `references/LAYOUT.md`.
2. **Tiếp tục:** đọc `<W>/pipeline_state.json` (`references/STATE.md`) và làm tiếp đúng bước đang dở; không làm lại bước đã `READY/DONE`.
3. **Dừng ở mỗi cổng:** xong việc được giao thì báo cáo (≤ 15 dòng) và chờ. Không tự sang bước sau trừ khi người dùng yêu cầu rõ ("làm hết đến bước 3" là một yêu cầu rõ).
4. Chỉ phiên điều phối ghi `pipeline_state.json`.

## Bước 1: phân tích video

Giao subagent `game-designer-analyst` (làm cả **Feel pass**: spawn và va chạm quay chậm ở tốc độ gốc → `feel_spec.md`; mẫu prompt: `references/DELEGATION.md`; nếu chưa có agent thì tự làm theo `game-video-analyst/SKILL.md`), nói rõ **ghi đè đường dẫn**: `S = <W>/01_design` (mặc định của skill con là `<W>/00_game_design_study`), video = `<VIDEO>`. Chỉ Level đầu (`M01_First_Playable_Level`) trừ khi người dùng giao thêm. Thuần game design: không đụng kho asset.
Sau khi xong: kiểm `gameplay_spec.md` + `acceptance_checklist.md` + `feel_spec.md` tồn tại (feel_spec có mọi sự kiện spawn/va chạm của spec §3–§5); liệt kê GAP/NOT_OBSERVED cho người dùng; cập nhật state.

## Bước 2: gom asset (chỉ khi có XAPK)

Theo `references/ASSETS_STEP.md`: nhận diện loại game (Unity hay engine khác) → rip/tách PNG vào `02_assets/raw/` → xem **contact sheet** (không xem file lẻ) → **đối chiếu từng phần tử `E##` của spec (§1) và ảnh video** để chọn đúng asset phục vụ gameplay (không xem file lẻ) → chép nguyên byte vào `02_assets/gameplay/<Nhóm>/` + `MANIFEST.tsv` (id, dest, size, source_file, element, usage, evidence) → kiểm độ phủ bằng `scripts/check_asset_coverage.mjs` (phần tử nào chưa có asset thì `(code)` có chủ đích hoặc GAP). Người dùng duyệt danh sách. Thư mục `02_assets/gameplay/` chính là thứ bước 3 nhận (`ASSETS=`). Không có XAPK: `step_2_assets = SKIPPED`; bước 3 dựng bằng code (ghi GAP) hoặc hỏi người dùng nguồn ảnh.

## Bước 3: dựng three.js

Giao subagent `threejs-prototype-developer` (chạy `code-threejs`; mẫu prompt ở `references/DELEGATION.md`) với `SPEC=<W>/01_design/M01_First_Playable_Level/gameplay_spec.md ASSETS=<W>/02_assets/gameplay OUT=<W>/03_threejs NAME=<Name>`. Skill đó lo kiến trúc sẵn sàng port, trace, `UNITY_PORTING.md` đủ A–I. Điều phối chỉ kiểm: `check:layers` + `test:sim` xanh, README có GAP/chưa xác minh. Mở server cho người dùng thử (`npm run dev`, `--host` để thử trên điện thoại) và đặt `step_4_review.gate = WAITING_HUMAN_REVIEW`.

## Bước 4: nghiệm thu và chỉnh sửa (vòng lặp)

`references/REVIEW_AND_FINAL.md` §1. Tóm tắt: mỗi góp ý ghi **nguyên văn** vào `04_review/REVIEW_LOG.md`; sửa bằng subagent `threejs-prototype-developer` (skill `code-threejs`, chế độ "sửa bug"/"bổ sung từ ảnh"); sau mỗi vòng chạy lại `test:sim` mọi level, cập nhật `UNITY_PORTING.md` mục H, commit sạch, rồi đặt bug `FIXED_PENDING_HUMAN_REVIEW`. **Chỉ người dùng** chốt `HUMAN_ACCEPTED`; không tự tick checklist, không viết "đạt".

## Bước 5: export sang Unity

Chỉ khi `HUMAN_ACCEPTED` **và** người dùng yêu cầu. Cần `UNITY_VERSION` từ người dùng (không tự chọn). Giao subagent `unity-port-engineer` (chạy `threejs-to-unity`; chỉ một agent dùng Unity MCP tại một thời điểm) với `THREEJS=<W>/03_threejs UNITY=<W>/05_unity/<Name> NAME=<Name> UNITY_VERSION=<...>` (`sync` nếu đã port trước đó). Xong thì chạy **Cổng cuối** (`references/REVIEW_AND_FINAL.md` §2): parity logic, parity asset (`scripts/check_asset_parity.mjs`), parity hiệu ứng. Chỉnh sửa three.js về sau → quay lại bước 4 rồi `sync-unity`.

## Báo cáo (≤ 15 dòng, mỗi lần dừng)

- Bước đang ở, trạng thái từng bước (từ `pipeline_state.json`), đường dẫn đầu ra chính.
- **Đã đối chiếu** (lệnh/ảnh) và **Chưa xác minh** (âm thanh, hit-stop, cảm giác chơi, chạm thật, Android). Không viết "khớp" cho phần chưa so.
- Việc người dùng cần làm tiếp (duyệt asset, xem demo, chỉ định phiên bản Unity...).

## Giới hạn

- Ngân sách ảnh: theo từng skill con (video ≤ 12 ảnh, contact sheet ≤ 10 ảnh/vòng, three.js ≤ 8 ảnh/vòng). Không xem frame/asset lẻ.
- Không tự commit/push; không đổi phiên bản Unity; không mở project Unity khác; không cài package ngoài `three`, `vite`, và (bước 5) URP/Input System/MCP for Unity.
- Mọi đường dẫn ghi trong tài liệu là **tương đối** theo `<W>`.
