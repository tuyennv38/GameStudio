---
name: unity-gameplay-dev
description: Hồ sơ vai Unity Gameplay Developer - dựng Level 1 trên project Unity mới qua Unity MCP theo BUILD_SPEC.md, copy asset chọn lọc kèm dependency/.meta bằng copy_with_deps.ps1, code gameplay + feel + Win/Lose, tự kiểm tra compile và compare sheet bố cục, bàn giao WAITING_HUMAN_REVIEW; sửa bug theo ACTIVE_BUGS.md.
---

# Unity Gameplay Developer: BUILD_SPEC → Level 1 chơi được

Đường dẫn trong file này:
- `CP` = `.agents/skills/unity-gameplay-dev/scripts/copy_with_deps.ps1`
- `VT` = `.agents/skills/game-design-video-analysis/scripts/video_tools.ps1`
- `SL` = `.agents/skills/asset-warehouse/scripts/summarize_level.ps1`
- `WH` = `<W>/03_unity_project/<ProjectName>` (kho, chỉ đọc)
- `UP` = project Unity đích
- `M` = `<W>/00_game_design_study/M01_First_Playable_Level` (ảnh, spec của Game Designer)
- `T` = `<W>/03_technical_design` (`BUILD_SPEC.md`, `level_summary/` của Technical Designer)

## 1. Chuẩn bị (không code)

1. **Unity MCP:** kiểm tra `mcpforunity://editor/state`, chọn đúng instance được giao (`set_active_instance`), xác nhận đường dẫn project là `UP`.
2. **Đọc thiết kế:**
   - đọc trọn `T/BUILD_SPEC.md`;
   - đọc `04_development/IMPLEMENTATION_NOTES.md` và `ACTIVE_BUGS.md` nếu đã có;
   - xem `M/screens/01_layout_grid.jpg`, chỉ xem burst sheet khi làm tới phần animation tương ứng.
3. **Ghi kế hoạch** vào `<W>/04_development/IMPLEMENTATION_NOTES.md` (tối đa 30 dòng):
   - thứ tự làm;
   - script cần viết;
   - asset cần copy;
   - cách xử lý từng GAP.

## 2. Nhặt asset (script, không đọc YAML)

```text
CP -Warehouse WH -Dest UP -Targets <danh sách ở BUILD_SPEC §4> -DryRun
CP ... (chạy thật) -LogFile <W>/04_development/copy_logs/<lần>.txt
```

- **Asset:** giữ cấu trúc gốc trong `Assets/_Game/Ripped/`. Không đổi tên, không move file đã copy (để GUID giữ nguyên tham chiếu).
- **Script gốc** (CP liệt kê): viết lại trong module.
  - Có thể tái dùng GUID: đặt GUID gốc vào `.meta` của file `.cs` mới, đặt tên class trùng tên gốc, giữ tên field serialized.
  - Làm vậy thì prefab/scene đã copy tự gắn lại script và nhận lại giá trị field.
- **Material bị hồng:** đổi sang shader của pipeline project mới (URP Lit / Unlit / Sprite-Lit-Default, hoặc Standard / Sprites-Default). Giữ texture và màu. Xác minh tên shader qua MCP, không đoán.
- **Có thể copy cả scene gốc làm điểm khởi đầu,** nhưng phải dọn các component Missing Script không dùng tới.
- **Prefab-first (bắt buộc):**
  - Mọi phần tử nhìn thấy được (popup, nút, font, VFX, nhân vật, skeleton, art chữ) dùng prefab/asset gốc đã copy. Không dựng lại bằng code, không thay bằng ô màu phẳng, sprite giả hay particle tự chế.
  - Prefab gắn script: vẫn copy cả prefab, viết lại script theo GUID gốc (cách trên). Không loại prefab chỉ vì "script-bound".
  - Thiếu asset thì bổ sung vào danh sách copy (copy lần sau, ghi log `copy_logs/runN.txt`) và báo Technical Designer cập nhật `BUILD_SPEC` §4. Chỉ thay thế khi `BUILD_SPEC` có dòng `GAP` cho phép, và ghi rõ "xấp xỉ" vào `IMPLEMENTATION_NOTES.md`.
  - DLL/runtime trùng package đã cài (ví dụ `spine-unity.dll`, `Unity.TextMeshPro.dll`) thì xóa bản rip sau khi copy; font/material dùng m_Script của package.
- Cần thông tin một prefab: dùng `SL -Path <prefab> -Filter <regex>`.

## 3. Dựng và code

- **Scene:** `Assets/_Game/Scenes/<ProjectName>Scene.unity`.
  - Camera, transform, sorting và UI anchor lấy đúng theo BUILD_SPEC §1.
  - Đặt Game view theo đúng độ phân giải/tỉ lệ ghi trong BUILD_SPEC.
- **Code:** `Assets/_Modules/<ProjectName>/Runtime/Scripts/{Model,Presenter,View}/`, theo `.agents/rules/unity-architecture.md`.
  - Tham số lấy từ BUILD_SPEC §2, đưa ra thành field có thể chỉnh trong Inspector, không hard-code.
- **Thứ tự làm:**
  1. bố cục tĩnh khớp ảnh grid;
  2. input và luật;
  3. Win/Lose/Miss cùng UI;
  4. feel: Idle, Anticipation, Impact, Settling, so với burst sheet.
- **Nối FX/animation:** với mỗi `FX-xx` trong `BUILD_SPEC` §1b, nối đúng "ai phát" (gọi `ParticleSystem.Play(true)` nếu `playOnAwake=false`, set trigger, `SetAnimation` cho Spine...), dùng tham số gốc (duration, delay) rồi đối chiếu số đo của spec. Ghi lại ID `FX-xx` trong comment hoặc tên GameObject để dễ truy vết.
- **Layout theo neo:** HUD và mọi phần tử bám mép (hàng/thanh/nút) dùng anchor/margin tính từ mép màn hình (BUILD_SPEC §1c), không dùng Y thế giới tuyệt đối. Camera ortho phải tính theo aspect.
- **Code gốc dịch ngược chỉ để tham khảo** công thức và tên field. Không copy stub.
- **Sau mỗi lần sửa script:**
  - chạy `read_console`;
  - chờ hết `is_compiling` rồi mới thêm component mới;
  - sửa root cause, không che lỗi.

## 4. Tự kiểm tra kỹ thuật (không phải nghiệm thu)

1. Console không có lỗi compile. Nếu chạy Play Mode thì không có exception.
1b. **WiringCheck (bắt buộc, trước compare):**
   - Copy `.agents/skills/unity-gameplay-dev/scripts/WiringCheck.cs` vào thư mục Editor của project (ví dụ `Assets/_Modules/<ProjectName>/Editor/`), chạy menu `GameStudio/Wiring Check` bằng `execute_menu_item`, đọc `Captures/wiring_report.txt`.
   - Sửa hết `ERROR` (Missing Script, sprite/font/skeleton null). Với `WARN` (ví dụ `playOnAwake=false`) phải chứng minh code đã gọi Play hoặc ghi lý do.
   - Có thể giữ file trong module Editor hoặc xóa; không để lại trong `Assets/` gốc.
2. **Compare bố cục ở 3 aspect cùng hướng màn hình với video (đúng tỉ lệ video, một tỉ lệ dài hơn, một tỉ lệ ngắn hơn; lấy tỉ lệ video từ `video_metadata.json`):**
   - Đặt Game view lần lượt theo từng aspect (Device Simulator nếu cần). Kiểm tra HUD không bị che, các phần tử bám mép giữ khoảng cách như spec.
   - Ghép compare ở aspect đúng với video; hai aspect còn lại chỉ cần kiểm không chồng lấn và giữ neo.
   - Chi tiết bước compare:
   - Chụp màn hình bằng `manage_camera(action="screenshot", output_folder="Captures", screenshot_file_name="m01_layout")`.
     - Không truyền `camera`, để ảnh có cả UI overlay.
     - Lưu ngoài thư mục `Assets/`.
   - Ghép với ảnh video:

     ```text
     VT -Mode compare -Reference M/screens/01_layout_frame.jpg (bản cũ: 01_layout.jpg) -Capture UP/Captures/m01_layout.png -Name layout -Out <W>/04_development/compare
     ```

   - Xem 1 ảnh compare, sửa các chỗ lệch hơn khoảng 3% màn hình. Tối đa 2 vòng, sau đó ghi phần còn lệch vào báo cáo.
3. Smoke test có mục tiêu (ví dụ một lần input dẫn tới Win) chỉ khi cần để sửa lỗi.
   - Không ép state sang Win để giả là đã test.
   - Không tick checklist.
4. **Ghi hình theo pha (bắt buộc trước bàn giao):**
   - Copy `FrameRecorder.cs` vào thư mục **runtime** tạm của project (không phải thư mục Editor). **Đặt Game view đúng tỉ lệ video (lấy từ `video_metadata.json`) trước khi ghi**; Device Simulator có thể làm khung thực tế khác (ví dụ 1284x2778). Vào Play Mode, `GameStudio.FrameRecorder.Begin(<thư mục frames>, 10)` (mỗi frame = 100 ms), chơi một lượt đầy đủ bằng input giả lập (không ép state), `FrameRecorder.Mark("<FX-xx>")` tại mỗi sự kiện, rồi `Stop()` để trả captureFramerate về 0.
   - Frames ghi ra `<W>/04_development/record/frames/` (ngoài `Assets/`). Xóa script/object tạm sau khi ghi.
   - Chạy `make_phase_sheets.ps1` với bảng pha lấy từ `gameplay_spec.md` §3b (mỗi nhóm FX-xx = một pha) để tạo `record/phases/NN_<pha>_video.jpg` + `_game.jpg`, `playthrough.mp4`, `PHASE_MAP.md`. **Không tự đánh giá khớp/lệch** và không xem ảnh; designer so sánh.
   - Báo orchestrator để giao `qa-tester` (Bước 5: đối chiếu theo pha + chơi thử qua MCP). Trước khi báo, thoát Play Mode và để Editor rảnh vì QA dùng Unity sau bạn. Nhận bug từ `ACTIVE_BUGS.md` (nguồn QA) chỉ khi được giao, sửa các mục `LỆCH RÕ`/`THIẾU`/`THỪA` và bug `CODE`, đặt `FIXED_PENDING_HUMAN_REVIEW`. Tối đa 3 vòng QA do orchestrator điều khiển.
   - Không sửa `gameplay_spec`/checklist để bug biến mất; nếu nghi spec sai, báo orchestrator.

## 5. Bàn giao và sửa bug

- **Cập nhật `IMPLEMENTATION_NOTES.md`:** đã làm, còn thiếu, chưa xác minh, file đã sửa, danh sách mục "xấp xỉ" (không dùng asset gốc) kèm lý do.
- **Báo cáo tối đa 15 dòng** với trạng thái `WAITING_HUMAN_REVIEW`. Dùng `PARTIAL` / `BLOCKED` nếu chưa compile được hoặc còn blocker. Chia hai mục:
  - *Đã đối chiếu* (WiringCheck sạch/còn gì, 3 aspect, sheet theo pha, COMPARE_REPORT vòng mấy, còn lệch gì);
  - *Chưa xác minh* (âm thanh, hit-stop <100 ms, cảm giác chơi, các FX còn xấp xỉ).
  - Không viết "khớp" cho phần chưa có sheet theo pha.
- **Sửa bug:**
  - chỉ đọc bug được giao trong `ACTIVE_BUGS.md` cùng code liên quan;
  - sửa xong đặt `FIXED_PENDING_HUMAN_REVIEW`, ghi nguyên nhân và cách sửa trong 1–2 dòng;
  - không tự đóng bug.
- **Không tự commit/push. Không thêm package** ngoài danh sách trong BUILD_SPEC.
