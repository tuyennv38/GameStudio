# Kiểm chứng bản three.js

Hai tầng, rẻ đến đắt. Ghi kết quả vào báo cáo.

## 1. Script (không cần trình duyệt)

```powershell
npm run check:layers      # phần thuần không dính three/DOM/Math.random()/đồng hồ thật
npm run test:sim          # autopilot seed 1 → tools/trace_seed1.txt; chạy 2 lần phải giống hệt
```

- Trace: một dòng cho mỗi sự kiện gameplay + một dòng trạng thái mỗi 30 tick (`t<tick> <state> z= x= ...`) + dòng `end`. Thêm `bus.on(...)` cho mọi sự kiện trong `tools/simulate.mjs`.
- Hai lần chạy khác nhau → còn nguồn không xác định (Math.random, đồng hồ, thứ tự duyệt không ổn định).
- Các mốc số liệu của spec phải xuất hiện trong trace; lệch thì ghi lý do vào báo cáo.
- Trace là chuẩn đối chiếu cho bản port sau này; số in bằng `toFixed(2)` (JS in `-0.00` cho số âm rất nhỏ).

## 2. Trình duyệt

- `npm run dev`; `?autoplay=1` cho autopilot, `?aspect=9:20|9:16|9:21|free`, hoặc kéo tay.
- Viewport di động khi chụp (`resize_window` 450×960), trả về `desktop` khi xong.
- Chụp đúng mốc bằng cách tua nhanh rồi đóng băng:

  ```js
  const g = window.__game; g.__real = g.tick.bind(g);
  while (g.z < 78) g.__real(1/60);   // tua tới mốc
  g.tick = () => {};                 // đóng băng mô phỏng, view vẫn cập nhật
  // chờ 2-3 s cho camera bắt kịp rồi chụp
  ```

- Mốc nên chụp: Idle, sau cổng đầu, trước/trong/sau mỗi hiểm hoạ, giao tranh boss, vạch đích, Win, Lose.
- Kiểm thua và chơi lại bằng cách ép chết (`g._killUnits(...)`) và bấm nút thật. Console phải sạch lỗi.
- Ngân sách ảnh: ≤ 8 ảnh mỗi vòng; không xem frame lẻ của video.

## 3. Cách viết báo cáo

- "Đã đối chiếu": ghi đúng lệnh/ảnh đã dùng.
- "Chưa xác minh": âm thanh, hit-stop < 100 ms, cảm giác chơi, kéo chuột/cảm ứng thật, đối chiếu khung hình với video.
- Không dùng "khớp" cho thứ chưa so.
