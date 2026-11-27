---
name: game-design-video-analysis
description: Hồ sơ vai Game Designer - Bước 2 thuần thiết kế. Phân tích video gameplay Level 1 bằng storyboard/burst/grid có timestamp, viết gameplay_spec.md + acceptance_checklist.md bằng ngôn ngữ game design (không thuật ngữ kỹ thuật, không đụng kho asset). Áp dụng mọi thể loại game.
---

# Game Designer: Video → `gameplay_spec` + checklist

Đường dẫn trong file này:
- `VT` = `.agents/skills/game-design-video-analysis/scripts/video_tools.ps1`
- `S` = `<W>/00_game_design_study` (hoặc thư mục người gọi chỉ định; quy trình `game_video_to_unity` dùng `<W>/01_design`)
- `M` = `S/M01_First_Playable_Level`

Chạy script bằng lệnh `powershell -NoProfile -ExecutionPolicy Bypass -File <script> ...`.

## Quy tắc

- **Thuần game design.**
  - Mô tả những gì người chơi thấy, làm và cảm nhận.
  - Không ghi tên class, prefab, GUID, file asset, code hay thuật ngữ engine.
  - Không mở kho asset (`01_extracted`, `02_decompiled`, `03_unity_project`). Đối chiếu kỹ thuật là việc của Technical Designer.
- **Chỉ xem ảnh do script tạo:**
  - storyboard: tối đa 4 ảnh;
  - ảnh M01 (grid + burst): tối đa 8 ảnh;
  - **Feel pass (Bước 2b): thêm tối đa 12 sheet** (burst ở tốc độ gốc hoặc phóng to), mỗi sự kiện ≤ 2 sheet.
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
4. **Viết `M/gameplay_spec.md`** (mẫu A) và **`M/acceptance_checklist.md`** (mẫu B).
5. **Làm Bước 2b (Feel pass)** bên dưới rồi mới dừng và báo cáo. Không bỏ qua: spawn và va chạm quyết định cảm giác chơi.

## Bước 2b: Feel pass (spawn + va chạm): xem kỹ, quay chậm

Burst 10 fps (100 ms mỗi khung) làm lọt các hiệu ứng 40–100 ms (flash, pop, squash, nảy). Feel pass xem **từng khung ở tốc độ gốc của video** cho mọi sự kiện spawn và va chạm. Đầu ra: `M/feel_spec.md` theo `references/FEEL_SPEC_TEMPLATE.md`.

1. **Liệt kê sự kiện** (từ §3, §4, §5), mỗi cái một ID ổn định `FEEL-01`, `FEEL-02`...:
   - **SPAWN**: mọi thứ xuất hiện/được sinh thêm: đơn vị mới khi ăn cổng hoặc nhặt, địch/vật cản xuất hiện, vật phẩm rơi, hạt và mảnh vỡ, UI pop-in.
   - **VA CHẠM**: mọi tiếp xúc có hậu quả: đội vs địch, vs hiểm hoạ, vs boss, vs rào/tường, nhặt vật phẩm, trúng đạn, ra biên; kể cả tiếp xúc **không** có phản ứng (ghi rõ "không có").
   - Mỗi sự kiện chọn ≥ 1 lần quan sát rõ nhất; nếu có, thêm lần thứ hai ở bối cảnh khác (số lượng nhỏ / lớn) để thấy hiệu ứng có co giãn theo quy mô không.
2. **Chụp ở tốc độ gốc** vào `M/screens/feel/` (lấy mốc t từ storyboard/§3):
   - `VT -Mode burst -At <t-0.2> -Duration 1.0 -Fps 0 -Name feel_<nn>_<tên> -Out M/screens/feel` (`-Fps 0` = fps gốc, ví dụ 24,17 fps = 41,4 ms/khung);
   - hiệu ứng nhỏ/nhanh: thêm một lượt phóng to `-Crop "x,y,w,h" -Duration 0.5 -Fps 0`;
   - bản quay chậm cho người xem: `VT -Mode clip -At <a> -To <b> -Slow 4 -Name feel_<nn> -Out M/clips` (agent không cần xem).
3. **Đo** (xem trường cần ghi trong mẫu): spawn: điểm xuất phát, trigger, số lượng, thứ tự và độ lệch (ms), đường đi và easing, đường cong scale (đầu→đỉnh→cuối, %) và alpha, màu/tint, hiệu ứng đi kèm, thời gian tới trạng thái cuối, thứ có sẵn có bị đẩy không; va chạm: khung chạm đầu tiên, ai/cái gì mất hoặc đổi, kiểu mất (cùng lúc/lần lượt), phản ứng (squash, đẩy lùi, nháy, rung px, hạt), nhịp đổi số, hit-stop (số khung), trạng thái sau.
4. **Viết `M/feel_spec.md`** gồm: bảng sự kiện, khối chi tiết từng FEEL, **công thức cảm giác** (từng bước kèm ms), bảng thông số (OBS/INF), mục "KHÔNG xảy ra" (đã kiểm ở tốc độ gốc), mục NOT_OBSERVED/NOT_MEASURABLE. Ở §3b của spec, dòng FX liên quan ghi thêm `→ FEEL-xx` ở cột Nguồn.
5. Quy tắc đo: ms = số khung × (1000/fps gốc), sai số ±1 khung. Chỉ còn `NOT_MEASURABLE` khi ngắn hơn một khung gốc. Thứ tự và độ trễ của các lớp hiệu ứng phải ghi bằng ms. Không bịa số cho phần bị che; từ mô tả cảm giác chỉ kèm số đo.

## Mẫu A: `gameplay_spec.md`

```markdown
# M01 Gameplay Spec
Video: <file> | M01: mm:ss.s → mm:ss.s | <w>x<h> <orientation> | ảnh: screens/*.jpg

## 1. Bố cục (01_layout_grid.jpg)
| Mã | Phần tử | Vị trí tâm (x%,y%) | Neo (trên/giữa/dưới, cách mép bao nhiêu %) | Kích thước (w%,h%) | Mô tả nhận diện (màu/hình) | Trạng thái Idle | Nguồn |
- **Mã phần tử (`E01`, `E02`...) là cột đầu của mỗi dòng và ổn định**: mọi vai sau tham chiếu bằng mã này (gắn asset ở `MANIFEST.tsv`, code, QA). Mỗi thứ nhìn thấy trong gameplay có một dòng (nhân vật + từng biến thể trạng thái, hiểm hoạ, cổng, nhãn số, nút/HUD, chữ gợi ý, nền/đường). Thêm dòng mới thì cấp mã tiếp theo, không đánh số lại.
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
- Hiệu ứng spawn/va chạm: đo chi tiết ở **Bước 2b (Feel pass, tốc độ gốc)** và ghi `→ FEEL-xx` ở cột Nguồn; hiệu ứng khác ngắn dưới 100 ms thì đo bằng `-Fps 0`, chỉ ghi `NOT_MEASURABLE` khi ngắn hơn một khung gốc.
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
- [ ] Mỗi FEEL-xx của `feel_spec.md` (spawn và va chạm): có/không có, thứ tự lớp hiệu ứng, thời gian ±1 khung gốc, và các mục "KHÔNG xảy ra"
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
