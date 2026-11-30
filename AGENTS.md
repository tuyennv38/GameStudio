# GameStudio — Video (+ XAPK) → three.js → (nghiệm thu) → Unity

File này là **nguồn quy tắc duy nhất** cho Claude Code, Cursor và Codex. Các file khác chỉ mô tả cách làm từng vai, không lặp lại quy tắc ở đây.

## 0. Quy trình

Lối vào duy nhất: `/clone-game-orchestrator` (điều phối `game-video-analyst` → `asset-warehouse`/`carve_png` → `code-threejs` → người dùng nghiệm thu → `threejs-to-unity`). Thư mục chuẩn: `.agents/skills/clone-game-orchestrator/references/LAYOUT.md`.

Orchestrator chạy ở phiên chính, giao subagent `game-designer-analyst` (bước 1), `threejs-prototype-developer` (bước 3 và sửa ở bước 4), `unity-port-engineer` (bước 5); chi tiết ở `.agents/skills/clone-game-orchestrator/references/DELEGATION.md`.

**Vị trí tài nguyên:** mọi skill, subagent và quy tắc nằm trong `.agents/` (đơn vị mang đi, xem `.agents/README.md`); `.claude/skills`, `.claude/agents`, `.cursor/agents`, `.cursor/rules` và `.codex/agents` là bản sinh ra bởi `.agents/install.ps1` (Cursor và Codex tự đọc `.agents/skills` và `AGENTS.md`) (chạy lại sau khi sửa trong `.agents`; `-Check` để kiểm tra, `-Prune` xoá lối vào thừa).

## 1. Nguyên tắc cốt lõi

1. **Dữ liệu gốc là nguồn sự thật, video dùng để kiểm chứng.** Vị trí, scale, tham số lấy từ asset/Scene/Prefab trong kho (nếu có XAPK); video bổ sung thứ tự sự kiện, timing, game feel, Win/Lose.
2. **Không dựng game từ văn mô tả.** Mỗi phần tử nhìn thấy được gắn với asset (MANIFEST) hoặc dòng `(code)`/`GAP` có lý do, kèm ảnh bằng chứng có timestamp.
3. **Việc nào xác định được thì giao cho script.** LLM không đọc YAML Scene/Prefab, không đọc cả `ASSET_INDEX.txt`, không quét lại kho, không xem từng frame lẻ.
4. **Chỉ làm Level đầu (`M01_First_Playable_Level`)**, trừ khi người dùng giao thêm.
5. **Xong việc được giao thì dừng, báo cáo và chờ người dùng** ở mỗi cổng. Không tự chuyển sang bước sau trừ khi người dùng yêu cầu rõ.
6. **Asset-first:** mọi phần tử nhìn thấy được dùng asset/tham số gốc trong kho. Không thay bằng đồ tạm khi kho đã có; muốn thay thì ghi `GAP` nêu lý do. Asset không bị sửa ở three.js hay Unity (copy nguyên byte, kiểm bằng `check_asset_parity.mjs`).
7. **Đã nối dây không có nghĩa là chạy đúng.** Kiểm bằng script hoặc khung hình thật trước khi bàn giao.

## 2. Công cụ chung

| Script | Việc |
|---|---|
| `.agents/skills/asset-warehouse/scripts/build_warehouse.ps1` | Giải nén XAPK, dịch ngược, rip asset Unity |
| `.agents/skills/asset-warehouse/scripts/summarize_level.ps1` | Tóm tắt Scene/Prefab/.asset |
| `.agents/skills/game-video-analyst/scripts/video_tools.ps1` | `overview` / `burst` / `grid` / `clip` / `compare` |
| `.agents/skills/clone-game-orchestrator/scripts/*` | `init_workspace`, `find_game`, `carve_png`, `contact_sheet`, `mesh_to_glb`, `check_asset_coverage`, `check_asset_parity` |
| `.agents/skills/threejs-to-unity/scripts/*` | `create_unity_project.ps1`, `init_unity_port.ps1`, `offline_parity`, `check_mapping` |

Windows PowerShell 5.1 và Node.js; bước 5 cần thêm .NET SDK.

## 3. Ngân sách token (bắt buộc)

- **Ảnh:** chỉ xem storyboard, burst, grid, contact sheet hoặc compare sheet do script tạo. Không xem frame/asset lẻ. Hạn mức theo từng skill con (video ≤ 12 ảnh feel pass, contact sheet ≤ 10 ảnh/vòng, three.js ≤ 8 ảnh/vòng).
- **File lớn:** dùng Grep với `head_limit`, hoặc Read với `offset`/`limit`. Output dài thì ghi ra file, không in ra console.
- **Code dịch ngược:** chỉ Grep theo tên class/field, không đọc cả `dump.cs`.
- **Báo cáo của subagent:** tối đa 15 dòng (trạng thái, đường dẫn, bằng chứng, giới hạn, việc còn thiếu). Phiên chính kiểm lại bằng lệnh, không tin báo cáo suông.
- Mỗi subagent chỉ đọc hồ sơ vai của mình và các file đầu vào được chỉ định.

## 4. Trạng thái và nghiệm thu (do con người quyết định)

- Nghiệm thu chỉ do con người quyết định; không dùng QA tự động hay vòng agent ↔ agent để nghiệm thu.
- Báo cáo bàn giao tách hai mục: *Đã đối chiếu bằng khung hình/script* và *Chưa xác minh* (âm thanh, hit-stop, cảm giác chơi, chạm thật, Android). Không viết "khớp" cho phần chưa so.
- Bàn giao bằng `WAITING_HUMAN_REVIEW`. Chưa chạy được hoặc còn blocker thì dùng `PARTIAL`/`BLOCKED`.
- Bug do người dùng báo ghi **nguyên văn** vào `04_review/REVIEW_LOG.md`. Sửa xong đặt `FIXED_PENDING_HUMAN_REVIEW`; chỉ đóng khi người dùng xác nhận.
- `HUMAN_ACCEPTED` chỉ được đặt khi người dùng xác nhận rõ ràng. Chỉ orchestrator ghi `pipeline_state.json`.

## 5. Giới hạn an toàn

- Không mở project export của AssetRipper làm project Unity đích, và không cài MCP vào đó.
- Không move hoặc xóa dữ liệu trong kho. Không xóa đầu ra đã có nếu người dùng chưa yêu cầu.
- Không tự commit/push. Không thêm package ngoài `three`, `vite` và (bước 5) URP/Input System/MCP for Unity (`com.coplaydev.unity-mcp`) và gói bước 5 thật sự cần.
- **Phiên bản Unity do người dùng chỉ định mỗi lần.** `GAME_PROFILE.json` chỉ là gợi ý. Không tự chọn, không tự đổi phiên bản của project có sẵn, không tự cài Editor mới.
- Project Unity đích nằm trong `<W>/05_unity/<Name>`, ngoài kho rip. Orchestrator không tự bật bridge MCP: bước đó do người dùng làm trong Editor.
