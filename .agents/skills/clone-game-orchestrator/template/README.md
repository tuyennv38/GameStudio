# {{NAME}} ({{SLUG}})

Video gameplay (+ XAPK nếu có) → tài liệu game play → bản demo three.js → người dùng nghiệm thu → project Unity giống bản three.js (asset, gameplay, hiệu ứng).
Quy trình và quy ước: skill `clone-game-orchestrator` (`.agents/skills/clone-game-orchestrator/`). Trạng thái hiện tại: `pipeline_state.json`.

## Bản đồ thư mục

| Thư mục | Nội dung | Chia sẻ qua git? |
|---|---|---|
| `00_input/` | `INPUT.md` (nguồn video/xapk, fps, phiên bản, ngày lấy) + bản sao hoặc con trỏ tới file gốc | chỉ `INPUT.md` (file nặng bị bỏ qua) |
| `01_design/` | phân tích video: `GAME_OVERVIEW.md`, `M01_First_Playable_Level/{gameplay_spec.md, acceptance_checklist.md, screens/}` | **có** (trừ `raw_media/`) |
| `02_assets/gameplay/` | PNG đã chọn cho gameplay theo nhóm + `MANIFEST.tsv` | **có** |
| `02_assets/raw/` | giải nén/rip/tách PNG, contact sheet (nặng, tạo lại được) | không |
| `03_threejs/` | project three.js (repo riêng, có `package.json`) | **có** (repo riêng hoặc thư mục con) |
| `04_review/` | `REVIEW_LOG.md`, `ACTIVE_BUGS.md`, `ACCEPTANCE.md`, `screens/` | **có** |
| `05_unity/<Namespace>/` | project Unity cuối (repo riêng) | **có** (repo riêng; bỏ qua `Library/` `Temp/`) |
| `logs/` | log script | không |

## Cách mở nhanh

- Xem trạng thái: `pipeline_state.json` (mục `current_step`).
- Chạy demo three.js: `cd 03_threejs && npm install && npm run dev`.
- Kiểm xác định: `npm run check:layers`, `npm run test:sim`.
- Unity: mở `05_unity/<Namespace>` bằng đúng phiên bản ghi trong `pipeline_state.json`.

## Quy tắc chia sẻ

1. Mọi đường dẫn trong tài liệu là **tương đối** theo thư mục game này; không ghi đường dẫn tuyệt đối của máy.
2. Mọi con số/khẳng định trong `01_design` có nhãn nguồn (`OBS`, `INF`, `DATA`, `GAP`).
3. `pipeline_state.json` chỉ do skill điều phối ghi; `HUMAN_ACCEPTED` chỉ do người dùng đặt.
4. Không commit file nặng sinh lại được (`02_assets/raw`, `node_modules`, `Library`, ảnh chụp tạm).
