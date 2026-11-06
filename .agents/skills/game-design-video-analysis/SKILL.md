---
name: game-design-video-analysis
description: Hồ sơ vai Game Designer - Bước 2 thuần thiết kế. Phân tích video gameplay Level 1 bằng storyboard/burst/grid có timestamp, viết gameplay_spec.md + acceptance_checklist.md bằng ngôn ngữ game design (không thuật ngữ kỹ thuật, không đụng kho asset). Áp dụng mọi thể loại game.
---

# Game Designer: Video → `gameplay_spec` + checklist

Đường dẫn trong file này:
- `VT` = `.agents/skills/game-design-video-analysis/scripts/video_tools.ps1`
- `S` = `<W>/00_game_design_study`
- `M` = `S/M01_First_Playable_Level`

Chạy script bằng lệnh `powershell -NoProfile -ExecutionPolicy Bypass -File <script> ...`.

## Quy tắc

- **Thuần game design.**
  - Mô tả những gì người chơi thấy, làm và cảm nhận.
  - Không ghi tên class, prefab, GUID, file asset, code hay thuật ngữ engine.
  - Không mở kho asset (`01_extracted`, `02_decompiled`, `03_unity_project`). Đối chiếu kỹ thuật là việc của Technical Designer.
- **Chỉ xem ảnh do script tạo:**
  - storyboard: tối đa 4 ảnh;
  - ảnh M01 (grid + burst): tối đa 8 ảnh.
  - Không tự cắt frame lẻ.
- **Mọi khẳng định đều có nguồn:** `OBS t=00:12.4 (burst 03_impact f3)`. Nếu là suy luận thì đánh dấu `INF`.
- **Định lượng:**
  - vị trí và kích thước: % màn hình, đọc trên ảnh grid;
  - thời lượng: số frame × (1000/fps) ms, đọc trên burst sheet.
- **Bỏ qua quảng cáo, IAP và popup ngoài core loop.** Video không có cảnh Lose thì ghi `NOT_OBSERVED`.
- **Văn ngắn, dạng bảng.** Không viết văn bay bổng.

## Bước 2: Video → `gameplay_spec.md` + `acceptance_checklist.md`

1. **Overview:**

   ```text
   VT -Mode overview -Video <mp4> -Out S/raw_media
   ```

   Xem các storyboard (tile có in timestamp), kết hợp `scene_cuts.txt` để xác định:
   - khoảng thời gian của M01;
   - thời điểm input đầu tiên, impact, Win và Lose/Miss;
   - các level sau (mỗi level ghi 1 dòng).

2. **Bằng chứng cho M01** (lưu vào `M/screens`):
   - `VT -Mode grid -At <t_layout> -Name 01_layout`: bố cục lúc vào màn. Tạo ra `01_layout_grid.jpg` có lưới và `01_layout_frame.jpg` ảnh sạch. Thêm 1 ảnh grid nữa nếu cần (ví dụ màn Win).
   - `VT -Mode burst -At <t> -Duration 1-2 -Fps 10 -Name <02_input|03_impact|04_win|05_lose>`: mỗi sự kiện chính một sheet.
     - Hiệu ứng nhỏ thì thêm `-Crop "x,y,w,h"` (tỉ lệ 0–1).
     - Hiệu ứng rất nhanh (hit-stop, flash) thì dùng `-Fps 20 -Duration 0.6`.
   - `VT -Mode clip -At <start> -To <end> -Name segment_m01 -Out M/clips`: dành cho người dùng xem, agent không cần xem.
3. **Viết `S/00_GAME_OVERVIEW.md`** (tối đa 25 dòng):
   - thể loại, góc nhìn, core loop;
   - khoảng thời gian M01;
   - các level sau, mỗi level 1 dòng.
4. **Viết `M/gameplay_spec.md`** (mẫu A) và **`M/acceptance_checklist.md`** (mẫu B). Dừng và báo cáo.

## Mẫu A: `gameplay_spec.md`

```markdown
# M01 Gameplay Spec
Video: <file> | M01: mm:ss.s → mm:ss.s | <w>x<h> <orientation> | ảnh: screens/*.jpg

## 1. Bố cục (01_layout_grid.jpg)
| Phần tử | Vị trí tâm (x%,y%) | Neo (trên/giữa/dưới, cách mép bao nhiêu %) | Kích thước (w%,h%) | Mô tả nhận diện (màu/hình) | Trạng thái Idle | Nguồn |
- Phần tử nào bám mép (HUD, thanh, hàng phần tử, nút) thì ghi neo và khoảng cách đến mép, không chỉ ghi y%: lúc kiểm ở màn dài hơn (tỉ lệ khác) vị trí này phải giữ nguyên.
- Ghi rõ phần tử nào được phép che phần tử nào (ví dụ phần tử gameplay không được che HUD).
## 2. Input & luật
- Input: <tap / hold / drag / swipe...>, vùng tác động, ngưỡng.
- Luật từng bước: 1) ... 2) ...
- Edge case: input khi đang chạy animation, chạm sai vùng, ra ngoài biên.
## 3. Timeline sự kiện (burst sheets)
| t | Sự kiện | Animation/quỹ đạo | VFX/Camera/UI | Thời lượng đo (frame→ms) | Nguồn |
| Idle | ... |
| Anticipation/Action | ... |
| Impact | ... (hit-stop, shake, flash, particles, squash) |
| Settling | ... |
## 3b. Animation & FX theo sự kiện (bắt buộc, mỗi sự kiện ở §3 và §4 có ≥1 dòng)
| ID | Sự kiện | Phần tử | Chuyển động (hướng, đường cong thẳng/cong, nảy/squash, scale đầu→cuối) | Thời lượng và trễ (ms, từ burst) | Lớp hiệu ứng (flash, vòng sóng, hạt, vệt, khói, rung, glow, text pop) | Thứ tự hiện (cái nào trước/sau, đồng thời hay lệch bao nhiêu ms) | Nguồn (sheet+frame) |
- Dùng đúng một ID ổn định (`FX-01`, `FX-02`...) để các vai sau tham chiếu và để làm tên pha ghi hình.
- Hiệu ứng ngắn dưới 100 ms: ghi `NOT_MEASURABLE_AT_10FPS`, hoặc đo bằng burst 20 fps nếu quan trọng.
- Thứ tự hiện của UI (Win, thoại, popup): liệt kê từng thành phần theo thứ tự và độ trễ.
- Cái gì **không** xảy ra cũng ghi (ví dụ "không có hit-stop") để tránh developer thêm thừa.
## 4. Win
Điều kiện | chuỗi hiệu ứng | delay trước UI | thành phần UI và vị trí % | nút → chuyển tiếp
## 5. Lose / Miss
Điều kiện | phản ứng | retry tại chỗ hay Game Over | UI (hoặc NOT_OBSERVED)
## 6. Chưa chắc chắn
- INF/NOT_OBSERVED: ...
```

## Mẫu B: `acceptance_checklist.md` (người dùng tự đánh dấu, agent không được tick)

```markdown
# M01 Checklist (đối chiếu clips/segment_m01.mp4 + screens/)
- [ ] Bố cục khớp 01_layout_grid.jpg (sai lệch < ~3% màn hình) ở 3 tỉ lệ; HUD không bị che
- [ ] Input: <thao tác> phản hồi đúng; edge case: <...>
- [ ] Idle / Action / Impact / Settling đúng theo burst sheet (thời lượng ± 1 frame)
- [ ] Mỗi dòng §3b: FX-01 <mô tả> | FX-02 ... (mỗi FX một mục: có/không có, thời lượng ±1 frame, thứ tự đúng)
- [ ] Win: <điều kiện> → <hiệu ứng> → UI sau <x>s → nút <...> (từng thành phần UI đúng hình dạng, font, thứ tự hiện)
- [ ] Lose/Miss: <...> (hoặc ghi NOT_OBSERVED)
- [ ] Âm thanh/hit-stop (người dùng nghe/cảm nhận, không đo được bằng script)
```

## Đối chiếu theo pha (sau Bước 4; do `qa-tester` thực hiện ở Bước 5 Phần A, hoặc designer mới nếu orchestrator giao riêng)

Đây là kiểm tra kỹ thuật, **không phải nghiệm thu**. Không đọc code, không sửa spec.

- Đầu vào: `<W>/04_development/record/PHASE_MAP.md` và `record/phases/NN_<pha>_video.jpg` + `NN_<pha>_game.jpg` (burst 10 fps, cùng số frame, 1 frame = 100 ms), `rec_log.txt`.
- Được xem toàn bộ các cặp sheet (ngoại lệ ngân sách ảnh). Không xem frame lẻ.
- Mỗi dòng §3b của spec (FX-xx) phải có kết luận: `KHỚP` / `LỆCH NHẸ` / `LỆCH RÕ` / `THIẾU` / `THỪA` kèm sheet + frame. Nhịp tap thoại/kéo do kịch bản không tính là lỗi timing.
- Lệch tỉ lệ khung ghi so với video: ghi chú, đừng coi là lỗi animation.
- Đầu ra: `record/COMPARE_REPORT.md` gồm bảng theo pha, danh sách "Khác biệt cần sửa" theo độ ưu tiên ảnh hưởng cảm giác chơi, và mục "Không đánh giá được" (âm thanh, hit-stop dưới 100 ms...). Báo cáo ≤15 dòng.
