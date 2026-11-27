# Cấu trúc thư mục chuẩn (dễ chia sẻ, thống nhất)

Mỗi game là **một thư mục tự đủ** (gọi là `<W>`), đặt ở đâu cũng được, ví dụ `Food Run 2/` với `00_input/` chứa video + xapk; các thư mục còn lại **tự tạo bên trong nó** bằng `scripts/init_workspace.ps1 -Root "Food Run 2"` (kiểu cũ `workspace_output/<slug>/` vẫn dùng được). Số thứ tự thư mục = thứ tự bước.

```text
<W>/
  README.md                 bản đồ thư mục + cách mở nhanh (từ template)
  pipeline_state.json       trạng thái 5 bước (STATE.md)
  .gitignore                bỏ file nặng/sinh lại được
  00_input/                 INPUT.md; (tuỳ chọn) chép mp4/xapk vào đây (đã ignore)
  01_design/                bước 1: phân tích video
    GAME_OVERVIEW.md  video_metadata.json
    M01_First_Playable_Level/{gameplay_spec.md, acceptance_checklist.md, screens/, clips/}
    raw_media/              storyboard/burst/grid thô (ignore)
  02_assets/                bước 2
    gameplay/<Nhóm>/*.png   asset đã chọn cho gameplay (khớp phần tử E## của spec) + MANIFEST.tsv   ← chia sẻ
    raw/                    giải nén, rip, PNG tách, contact sheet (ignore, tạo lại được)
  03_threejs/               bước 3: project three.js (package.json, src/, tools/, UNITY_PORTING.md)
  04_review/                bước 4: REVIEW_LOG.md, ACTIVE_BUGS.md, ACCEPTANCE.md, screens/
  05_unity/<Name>/          bước 5: project Unity (Assets/<Name>/...)
  logs/                     log script (ignore)
```

## Tìm thư mục game từ tên nói tự nhiên

`node scripts/find_game.mjs "food run 2"` (hoặc `--list`) tìm thư mục game bằng so khớp mờ (hoa/thường, dấu cách, `_ - +`, gõ sai nhẹ) trong thư mục hiện tại, gốc repo, `workspace_output/` và `--base <dir>`. Thư mục tính là game khi có `pipeline_state.json` (đã khởi tạo), có `00_input/` (đã chuẩn bị) hoặc chứa video/xapk (đầu vào thô). Mã thoát: 0 = một kết quả rõ ràng, 3 = nhiều ứng viên (hỏi người dùng), 4 = không có (hỏi tạo mới). Game có cả thư mục đầu vào thô lẫn thư mục pipeline (như Food Run cũ) được gộp thành một ứng viên.

## Quy ước

| Điều | Quy ước |
|---|---|
| Tên | `slug` = `[a-z0-9_]`; `Name` = PascalCase (namespace C#, thư mục asset, thư mục `Art/` của three.js và Unity) |
| Đường dẫn trong tài liệu | **tương đối** theo `<W>` (không ghi `D:\...`) |
| Nguồn sự thật của asset | `02_assets/gameplay/` → chép **nguyên byte** vào `03_threejs/public/assets/<Name>/Art/` → chép nguyên byte vào `05_unity/<Name>/Assets/<Name>/Art/` (kiểm bằng `check_asset_parity.mjs`) |
| Nguồn sự thật của gameplay | `03_threejs/src` + `tools/trace_*.txt`; Unity chỉ là bản dịch |
| Nhãn nguồn | mọi số liệu có `OBS` / `INF` / `DATA` / `GAP` |
| Một repo hay nhiều | mặc định **một repo cho cả `<W>`** (`-GitInit`); `.gitignore` đã bỏ phần nặng. Nếu `03_threejs`/`05_unity` đã là repo riêng thì thêm chúng vào `.gitignore` của repo ngoài và ghi commit tương ứng vào `pipeline_state.json` |
| Chia sẻ | gửi repo (hoặc zip thư mục sau khi bỏ phần ignore). Người nhận chạy: `npm install && npm run dev` ở `03_threejs`; mở `05_unity/<Name>` bằng đúng phiên bản ghi trong `pipeline_state.json` |

## Chia sẻ qua git: cái gì vào, cái gì không

- **Vào:** `README.md`, `pipeline_state.json`, `00_input/INPUT.md`, `01_design` (trừ `raw_media/`), `02_assets/gameplay`, `03_threejs` (trừ `node_modules`, `dist`), `04_review`, `05_unity` (trừ `Library`, `Temp`, `Logs`, `UserSettings`, ảnh chụp).
- **Không:** video/xapk gốc, `02_assets/raw`, `01_design/raw_media`, `logs`, mọi thứ sinh lại được.
- Trước khi chia sẻ: chạy `node scripts/check_asset_parity.mjs ...` (nếu có bước 5) và đảm bảo `README.md` + `pipeline_state.json` khớp thực tế.

## Ánh xạ từ bố cục cũ (Food Run) sang chuẩn

| Cũ (`workspace_output/food_run/`) | Chuẩn |
|---|---|
| `00_game_design_study/` | `01_design/` |
| `01_extracted/`, `02_decompiled/`, `03_unity_project/` (rip) | `02_assets/raw/` |
| `05_gameplay_assets/` (+ `MANIFEST.tsv`) | `02_assets/gameplay/` |
| `03_technical_design/` | không còn (bước Binding thuộc quy trình Unity-trước) |
| `06_threejs/` | `03_threejs/` |
| `05_unity_playable/FoodRun/` | `05_unity/FoodRun/` |
| `04_development/` | `04_review/` |

Game cũ **giữ nguyên bố cục** (không di chuyển để khỏi hỏng đường dẫn/repo lồng nhau); khi cần chuẩn hoá, di chuyển theo bảng trên bằng một lần sửa có chủ đích rồi cập nhật `pipeline_state.json`. Skill luôn đọc đường dẫn từ `pipeline_state.json`, nên game cũ vẫn dùng được nếu state trỏ đúng.
