# Dựng view, HUD, input trong Unity (mẫu đã tối ưu)

Phần này không vào trace nên không cần dịch từng dòng, nhưng phải đúng mẫu để không giật. Mã mẫu: `template/` (chung) và `examples_food_run_unity/Scripts/` (đầy đủ).

## 1. Đám đông hàng nghìn đơn vị: một mesh động (`CrowdView`)

- Một `Mesh` gồm `Capacity` quad (alive + bóng ma của đơn vị vừa chết), index buffer cố định; mỗi khung ghi lại đỉnh/uv/màu và chỉ vẽ `n` quad bằng `SetSubMesh(0, new SubMeshDescriptor(0, n*6))`.
- Billboard bằng tay: `right = cam.rotation * Vector3.right`, `up = cam.rotation * Vector3.up`; gốc quad ở đáy giữa.
- Sắp xếp xa→gần mỗi khung (`Array.Sort(keys, order, 0, n)` với khoá `-bình_phương_khoảng_cách`) để blending đúng, không cần depth write.
- **Cập nhật mesh phải ghi đủ độ dài vertex** (`SetVertices(arr, 0, arr.Length, flags)`): ghi ít hơn làm index buffer tham chiếu vượt vertex và Unity báo lỗi mỗi khung. Dùng cờ `DontRecalculateBounds | DontValidateIndices | DontNotifyMeshUsers`, đặt `bounds` lớn một lần.
- Alpha theo đỉnh qua `Color32`; hiệu ứng "bạc trắng" của đơn vị mới qua `uv2.x`, shader đọc **chỉ khi vật liệu bật `_UseWash`** (nếu không, mọi mesh khác bị làm sáng).
- Pose/đơn vị cho "bóng ma khi chết": `Stack<Pose>` dùng lại; ghost là `struct` trong `List`, xoá bằng hoán đổi với phần tử cuối (thứ tự không quan trọng vì đã sắp theo độ sâu).
- Bóng đổ và nhãn số bám **trọng tâm** của khối (đội bị ép sát tường không còn đối xứng quanh tâm nhóm).

## 2. Nhãn số đổi liên tục: `Labels.LiveBadge`

- Không dựng `Painter + Texture2D + Sprite` cho mỗi số (≈15 ms, ≈1 MB mỗi lần). Dựng sẵn vòng tròn + chữ số theo số chữ số (1..5) khi khởi động; đổi số = chép byte vào texture dùng lại, `SetPixels32 + Apply(false)`.
- Mỗi view có `LiveBadge` riêng theo màu (đội: navy, boss: đỏ). Kiểm `if (value != cached)` bằng số nguyên trước khi `ToString()` (tránh rác mỗi khung).

## 3. Đối tượng sinh/xoá liên tục: pool

- `Unit` trong `Crowd` (reset đủ trường khi lấy ra), `Pose` trong `CrowdView`, mục FX trong `FxSystem` (`Prewarm(64)` lúc vào màn).
- Không `Instantiate/Destroy` khi đang chơi; không `GameObject.CreatePrimitive` rồi huỷ (huỷ trễ một khung → vật hiện ra một khung: dùng `Resources.GetBuiltinResource<Mesh>("Cube.fbx")`).
- Texture sinh bằng code (tiêu đề thắng, số xu, phần trăm): cache theo chuỗi, dựng trước trong hàng đợi "warm" (mỗi khung một việc), không dựng đúng lúc hiện.
- `Painter`: dùng lại buffer upload (`WriteTo`), lớp tĩnh dựng một lần rồi `CopyFrom` (đường nền của thanh tiến độ), `StrokeArc` chỉ duyệt vành khuyên.

## 4. HUD (uGUI, `ScreenSpaceCamera`)

- `CanvasScaler` 720×1600 match width; vị trí `x%, y%, w%` như `place()`. Kích thước canvas đọc từ `camera.pixelWidth/Height`, không từ `Canvas.rect`.
- Nút bấm tự xử lý bằng hit-test (`RectTransformUtility`), không phụ thuộc EventSystem:
  - nút điều khiển liên tục (độ nhạy +/−): kích hoạt **khi chạm xuống**, vùng chạm to hơn hình vẽ (≈ +55% mỗi phía, `ScreenPointToLocalPointInRectangle`), giữ để lặp (0,4 s rồi mỗi 0,12 s), thu nhỏ khi giữ;
  - nút hành động (NEXT LEVEL, TRY AGAIN): nhấn và nhả đều trong nút.
  - `PointerInput.IsOverButton` trả `true` cho mọi vùng nút để nút không bắt đầu/lái cuộc chơi.
- Chữ: bitmap font không có mọi ký tự (ví dụ không có "×" hay "−"): dùng "X", hoặc vẽ ký hiệu bằng hình (thanh trắng trên nền tròn).

## 5. Input

- Project dùng Input Manager cũ hay Input System: `PointerInput.Read` có nhánh `#if ENABLE_INPUT_SYSTEM`. Không giả lập được chuột ảo khi chỉ có Input Manager cũ, nên tách `Feed(pressed, justPressed, pos, screenWidth)` để kiểm bằng cách đưa vị trí vào.
- Kéo thả **tương đối** + `Reset()` + `Sync()` + độ nhạy (`PlayerPrefs`), đúng hợp đồng mục E.
- Android: nếu build báo "Active Input Handling Both", chọn Old hoặc New (kèm backend).

## 6. Shader/vật liệu và màu

- `FoodRun/UnlitFog`-kiểu: màu × texture × màu đỉnh, sương mù tuyến tính, blend thường; `Blend/ZWrite/ZTest` đặt từ C# (`Mats.Make`).
- Project ở **Gamma** để khớp three.js. Màu hex dùng thẳng; `setHSL/setRGB` của three.js nhận giá trị tuyến tính → mã hoá sRGB (`Enc`) khi dựng màu ở C#.
- Hiệu ứng riêng của một loại vật (wash, flash) bật theo vật liệu (`_UseWash`), không bao giờ toàn cục.

## 7. Thứ tự cập nhật

`Bootstrap.StepFrame` đúng như mục C: gameplay → camera → world → crowd → boss → fx → hud. Có `Debug*` (Settle, RunFor, RunUntil, FastForwardTo, StepTimed) để kiểm khi Editor mất focus.

## 8. Edit Mode preview

`[ExecuteAlways]` trên `Bootstrap`/`Billboard`; dùng `Dispose.Kill` (Destroy hoặc DestroyImmediate theo chế độ); không chạy mô phỏng trong `Update` khi không Play. Đã có chi tiết trong `UNITY_PORT.md` §7.
