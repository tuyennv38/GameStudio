# StoneGrass - prototype three.js (M01)

Dựng từ `01_design/M01_First_Playable_Level/{gameplay_spec,feel_spec}.md` và asset đã duyệt `02_assets/gameplay`. Kiến trúc logic-thuần-tách-render để port Unity (xem `UNITY_PORTING.md`).

## Chạy
```powershell
npm install
npm run dev          # http://localhost:5173 (nếu bận thì Vite tự đổi cổng; ?autoplay=1, ?aspect=9:20|9:16|9:21|free, ?saws=1|2|3)
npm run test:sim     # mô phỏng không cần trình duyệt, ghi tools/trace_seed1.txt
npm run check:layers # phần thuần không dính three/DOM/Math.random/đồng hồ
```

## Luồng chơi đã dựng
- Màn hình chờ (Idle): xe ở bãi xám, bàn tay + 3 chevron xanh trên cầu, gauge 0/360. Chạm giữ + kéo bất kỳ đâu: joystick nổi tại điểm chạm, tay tắt, xe quay mượt theo hướng kéo và chạy tốc độ không đổi; thả = dừng.
- Cưa phía trước xe cắt mọi ô cỏ chạm đĩa (ô 0,5 m): cỏ cao biến mất, để lại sọc sáng/tối. Mỗi ô cắt = 0,28 khối; khối rời cưa cách nhau 0,15 s, bay cung 0,23 s lên ngọn tháp trên rơ-moóc, gauge +1 khi đáp.
- Gauge 360/360: tháp đỏ nhấp nháy đỏ↔xanh đậm (0,5 s), chevron trắng nhấp chỉ về ô SELL.
- Xe vào ô SELL (có khối): camera trượt sang để lộ nhà máy, tháp thấp dần, khối bay vào phễu, xu tăng theo đợt 0,33 s kèm chữ nổi `+N$`; gauge về 0 thì quay lại cắt.
- Không có Win/Lose (game vô hạn). Số cưa 1→2→3 chỉ xem thử bằng nút `saws:` ở thanh dev (nâng cấp nằm ngoài luồng chính).

## Màu (GLB không mang màu thật)
Đa số GLB có màu đỉnh xám (Mower, Trolley, Saw, Bridge, Barrel, props); `Factory.glb` và `GrassBlade.glb` không có màu. Màu lấy từ video/spec và gán trong view (`GameConfig.colors`, `WorldView.RECOLOR`): xe vàng, mũi/khung kem, rơ-moóc vàng, cầu nâu, nhà máy xanh dương nhạt, cỏ xanh (hai sắc), cỏ cắt xanh sáng sọc, đường xám, nước xanh, ô SELL đỏ tím viền trắng. Chưa so màu với video; các cụm xám cùng sắc độ trong một mesh không tách riêng được.

## Dựng bằng code (MANIFEST `(code)`)
HUD: bánh răng E01, icon gem E02, xu E03, mốc thưởng E05, gauge dọc E06 + chữ xoay, nút Shop E07 (vẽ canvas, GAP vì sprite nằm trong atlas sactx chưa tách). Tháp khối + khối bay E10b/E12 (hộp), nền đường E16, ô SELL E17 (canvas, chữ dọc), chữ nổi E19 (DOM). Tâm sáu cạnh đỏ của cưa (trụ 6 cạnh). Bỏ: E08 no-ads, E23 nhãn UPGRADE/SHOP (ngoài core, theo MANIFEST).

## Chưa có dữ liệu / GAP
- Win/Lose, rơi nước/ra biên, cắt khi gauge đầy, nâng cấp (giá, cưa 2-3), điều kiện sáng sao E04, nội dung mốc thưởng E05: NOT_OBSERVED. Tạm: biên chặn cứng (INF), khi đầy vẫn cắt cỏ nhưng không sinh khối (GAP), sao sáng theo tỉ lệ `progress.stars` (GAP), thanh E04 = khối đã thu / 1800 (GAP).
- Bố cục thế giới (kích thước ruộng, vị trí cầu/ô SELL/nhà máy, tỉ lệ model) là INF từ phần trăm màn hình của spec vì video chỉ có góc nhìn camera bám; không có cảnh nhìn từ trên xuống.
- Tốc độ xe 5,5 m/s, độ trượt, tỉ lệ ô→khối 0,28, tốc độ bán 240 khối/s, 1,25 xu/khối: INF (calibrate: đầy 360 sau ~70 s autopilot khớp OBS 0:03-1:15; bán 360 khối = 450 xu, OBS 73→524 ≈ +451). Nhịp trả xu 0,33 s theo OBS nhưng mỗi đợt ~100 xu so với 135/123 OBS (INF).
- Nhà máy: GLB không có phễu gỗ riêng nhìn thấy được; điểm rơi khối = nóc nhà máy (INF). Cỏ lay nhẹ (E13) chưa dựng. Hướng mũi xe của `Mower.glb` đã xác định bằng mắt trên trình duyệt (`juice.mowerModelYaw`).

## Chưa xác minh
Âm thanh; hit-stop (spec: không có) và rung màn hình (không có, không thêm); cảm giác chơi; kéo/chạm thật trên thiết bị (chỉ thử bằng PointerEvent giả lập); so khung hình và màu với video; bố cục ở 3 tỉ lệ chỉ xem 9:20 và 9:16 bằng mắt, chưa đo sai lệch %; nhịp FEEL-02/04 chỉ xác nhận bằng số trace, chưa so ảnh từng khung gốc 41,5 ms.
