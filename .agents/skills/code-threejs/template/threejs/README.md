# __GAME__ - prototype three.js

Dựng từ kịch bản Game Designer và asset đã gom; kiến trúc logic-thuần-tách-render để port Unity về sau (xem `UNITY_PORTING.md`).

## Chạy
```powershell
npm install
npm run dev          # http://localhost:5173  (?autoplay=1, ?aspect=9:20|9:16|9:21|free)
npm run test:sim     # mô phỏng không cần trình duyệt, ghi tools/trace_seed1.txt
npm run check:layers # phần thuần không dính three/DOM/Math.random/đồng hồ
```

## Luồng chơi đã dựng
(điền)

## Chưa có dữ liệu / GAP
(điền: mục NOT_OBSERVED/GAP của kịch bản, phần dựng bằng code vì thiếu asset)

## Chưa xác minh
Âm thanh, hit-stop < 100 ms, cảm giác chơi, so khung hình với video, cảm ứng thật. (cập nhật khi đã kiểm)
