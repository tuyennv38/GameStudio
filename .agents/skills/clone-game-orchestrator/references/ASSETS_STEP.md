# Bước 2: từ XAPK ra asset phục vụ gameplay

Mục tiêu: có `02_assets/gameplay/<Nhóm>/*.png` + `MANIFEST.tsv` đủ để dựng demo three.js giống video. Không có XAPK thì bỏ bước này (`SKIPPED`).
Mọi file sinh ra nằm trong `02_assets/raw/` (không chia sẻ); chỉ `gameplay/` được chia sẻ.

## 1. Nhận diện loại game

Giải nén trước (không cần công cụ nặng):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".agents/skills/asset-warehouse/scripts/extract_xapk.ps1" -XapkPath "<xapk>" -OutputDir "<W>/02_assets/raw/01_extracted"
```

Đọc `extraction_summary.json` và tìm dấu hiệu:

| Dấu hiệu trong `merged_payload` | Loại | Hướng |
|---|---|---|
| `libil2cpp.so` + `global-metadata.dat` hoặc `assets/bin/Data` (Unity) | `unity` | §2 |
| `libnative-activity.so`, `libgdx.so`, `libcocos*.so`, gói dữ liệu tự chế (`assets/Bin`, `*.pak`, `*.obb`) | `native` | §3 |
| chỉ có thư mục ảnh (`assets/*.png`) | `native` (đơn giản) | chép/chọn trực tiếp, bỏ tách |

Ghi `mode` vào `pipeline_state.json` và `00_input/INPUT.md`.

## 2. Game Unity: dùng `asset-warehouse`

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".agents/skills/asset-warehouse/scripts/build_warehouse.ps1" -XapkPath "<xapk>" -GameSlug raw -WorkspaceRoot "<W>/02_assets" -ProjectName <Name>
```

Kho nằm ở `<W>/02_assets/raw/` (`01_extracted`, `02_decompiled`, `03_unity_project`, `ASSET_INDEX.txt`, `GAME_PROFILE.json`). Sprite/texture đã được xuất PNG trong project rip. Không đọc cả `ASSET_INDEX.txt`: tìm bằng Grep theo tên, rồi xem **contact sheet** của thư mục ảnh đã rip (§4).

## 3. Engine khác: tách PNG từ gói dữ liệu

```powershell
node .agents/skills/clone-game-orchestrator/scripts/carve_png.mjs --in "<W>/02_assets/raw/01_extracted/merged_payload/assets" --out "<W>/02_assets/raw/png" --min-dim 8 --dedupe
```

- Quét byte của từng file, theo cấu trúc chunk PNG tới IEND, ghi `<seq>_off<offset>_<w>x<h>.png` và `CATALOG.tsv`. `--min-dim 8` bỏ mẫu màu 2×2 (giữ lại bằng cách bỏ cờ nếu cần màu); `--dedupe` bỏ bản trùng byte.
- Food Run: `Bin` (12,5 MB) cho đúng 801 PNG (1351 nếu giữ cả mẫu nhỏ/trùng).
- Asset còn ở dạng khác (atlas + file toạ độ, texture nén) → ghi vào `notes`, hỏi người dùng hướng xử lý; không đoán.

## 4. Đối chiếu với spec và video để chọn asset (không xem file lẻ)

Việc chọn asset **đi theo danh sách phần tử của spec**, không theo cảm giác. Nguồn:
- `01_design/M01_First_Playable_Level/gameplay_spec.md` §1: bảng phần tử, mỗi dòng có **mã `E01`, `E02`...** (cột đầu), mô tả nhận diện, kích thước %, nguồn ảnh. §3b: các hiệu ứng `FX-xx` (hạt/vệt sáng cần asset gì).
- `01_design/.../screens/` và `raw_media/` (ảnh lưới, storyboard, burst có timestamp) để nhìn lại phần tử trong video.
- Contact sheet của kho asset (xem dưới).

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".agents/skills/clone-game-orchestrator/scripts/contact_sheet.ps1" -Dir "<W>/02_assets/raw/png" -OutDir "<W>/02_assets/raw/sheets"
```

Mỗi sheet 12×10 ô, số 4 chữ số trên ô là tiền tố tên file; `INDEX.tsv` ánh xạ số → file. Xem tối đa **10 sheet mỗi vòng**.

**Quy trình đối chiếu, lần lượt từng mã `E##` trong spec:**
1. Đọc dòng spec (hình dạng, màu, kích thước %, trạng thái idle) và, nếu cần, **một** ảnh storyboard/lưới của video có phần tử đó (ngân sách ảnh vẫn tính).
2. Tìm trên contact sheet các ô khớp (hình, màu, tỉ lệ khung hình). Phần tử có nhiều trạng thái/biến thể (mặt cười/sợ/giận, bể vỡ, hiệu ứng) thì lấy đủ các biến thể mà spec dùng; biến thể không dùng thì **không lấy**.
3. Nhiều ứng viên giống nhau: chọn bản khớp nhất với video, ghi ứng viên còn lại vào `usage` ("phương án") hoặc `02_assets/raw/candidates.tsv`; đừng chép cả hai vào `gameplay/` trừ khi spec cần cả hai.
4. Không có ứng viên: phần tử đó là **GAP**: hoặc dựng bằng code có chủ đích (dòng `(code)` trong MANIFEST, ví dụ nền trời gradient, vạch kẻ đường), hoặc ghi GAP vào spec/README và hỏi người dùng nguồn ảnh. Không dùng asset sai vai trò mà không báo.
5. Asset xuất hiện trong video nhưng chưa có mã `E##` trong spec (ví dụ chữ cái glyph rời, hạt FX): thêm dòng vào spec §1 (cấp mã tiếp theo, không đánh số lại) rồi mới gắn asset. Spec chỉ do Designer sửa: ghi yêu cầu cho Designer, đừng tự sửa.
6. Đúng một việc cho mỗi asset được giữ lại: nó phục vụ ít nhất một mã `E##`. Asset không phục vụ phần tử nào thì bỏ.

## 5. Gom vào `02_assets/gameplay/` + `MANIFEST.tsv`

1. Chép PNG đã chọn vào `02_assets/gameplay/<Nhóm>/` với **tên có nghĩa**: `Characters/`, `Obstacles/`, `UI/`, `Fx/`, `Font/`, `Util/` (nhóm khác nếu game cần). **Chỉ chép nguyên byte**, không cắt/đổi màu/đổi kích thước (muốn tô màu thì làm lúc vẽ ở three.js, ghi trong spec).
2. Ghi `MANIFEST.tsv` (tab, có dòng tiêu đề), cột: `id` (seq trong `CATALOG.tsv`) · `dest` (đường dẫn trong `gameplay/`, hoặc `(code)` cho phần tử dựng bằng code có chủ đích) · `size` (`WxH`) · `source_file` (tên file carve) · `element` (mã `E##`, nhiều mã ngăn bằng `/`) · `usage` (mô tả ngắn, ghi cả phương án khác/GAP/CONFLICT) · `evidence` (nơi thấy trong video: `t=5.8 01_layout_grid`).
3. Glyph font rời: nhóm `Font/` tên theo ký tự (`f1_A.png`...), một dòng cho mỗi glyph hoặc một dòng đại diện kèm quy tắc ghép trong `usage`.
4. **Kiểm độ phủ** (cổng của bước này):

   ```powershell
   node .agents/skills/clone-game-orchestrator/scripts/check_asset_coverage.mjs --spec "<W>/01_design/M01_First_Playable_Level/gameplay_spec.md" --manifest "<W>/02_assets/gameplay/MANIFEST.tsv" --assets "<W>/02_assets/gameplay"
   ```

   - **Lỗi (exit 1):** file trong MANIFEST không tồn tại, sai kích thước, `dest` trùng, file PNG mồ côi (không có trong MANIFEST), MANIFEST dùng mã `E##` không có trong spec.
   - **UNCOVERED:** phần tử của spec chưa có asset và chưa khai `(code)`: xử lý theo mục 4.4 rồi chạy lại (thêm `--strict` để coi đó là lỗi).
   - Spec chưa có cột mã `E##` (game cũ): script chỉ kiểm mức file và nhắc thêm cột mã.
5. Báo cáo cho người dùng: số asset theo nhóm, độ phủ (`n/m` phần tử), danh sách phần tử `(code)`/GAP, ứng viên còn lại cần chọn; rồi chờ duyệt. Cập nhật `pipeline_state.json` (`step_2_assets.status`, `coverage`).

## 6. Bàn giao cho bước 3

Bước 3 nhận `ASSETS=<W>/02_assets/gameplay` (có `MANIFEST.tsv` trong đó): `code-threejs` chép nguyên byte sang `03_threejs/public/assets/<Name>/Art/`, dùng cột `dest` làm khoá sprite trong `GameConfig.sprites` và cột `element` để nối sprite với phần tử của spec; phần tử `(code)`/GAP dựng bằng code và ghi vào README. Từ đây asset **không bao giờ** bị sửa ở three.js hay Unity; muốn đổi thì đổi ở `02_assets/gameplay/` (và MANIFEST) rồi chép lại cả hai nơi.
