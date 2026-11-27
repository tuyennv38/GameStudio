# Bước 4 (nghiệm thu) và Cổng cuối (bước 5)

## 1. Bước 4: vòng lặp nghiệm thu bản three.js

**Chuẩn bị:** server demo chạy (`npm run dev`, truy cập `http://localhost:5173/`, điện thoại cùng Wi-Fi qua địa chỉ LAN vì Vite chạy `--host`); `04_review/REVIEW_LOG.md` đã có; gate = `WAITING_HUMAN_REVIEW`.
Gửi người dùng: địa chỉ demo, các mục "chưa xác minh" của README, và `acceptance_checklist.md` (người dùng tự tick).

**Mỗi vòng:**
1. Người dùng gửi góp ý (chữ/ảnh). Ghi **nguyên văn** vào `REVIEW_LOG.md` (cột "Góp ý"), phân loại `BUG` / `TWEAK` / `THIẾU-SPEC` / `ĐỔI-Ý`.
2. Hỏi lại **một lần** nếu có điểm mơ hồ đổi cách làm (đưa lựa chọn mặc định); còn lại tự quyết và nêu giả định.
3. Sửa bằng `threejs_unity_ready` (chế độ "sửa bug" hoặc "bổ sung từ ảnh tham chiếu"). Mọi quy tắc của skill đó vẫn áp dụng (PORTABILITY.md): hiệu ứng ảnh hưởng số liệu → gameplay (vào trace); thuần thẩm mỹ → `juice`.
4. Kiểm: `npm run check:layers`, `npm run test:sim` (+ `test:sim2`... cho mọi level), xem trên trình duyệt (≤ 8 ảnh/vòng). Số liệu trace đổi do chủ ý thì tạo lại trace.
5. Cập nhật `UNITY_PORTING.md` (mục G/H nếu đổi view/gameplay), commit sạch. Đặt bug `FIXED_PENDING_HUMAN_REVIEW`, báo người dùng cái gì đã đổi và cái gì chưa kiểm.
6. Spec sai/thiếu so với video: sửa `gameplay_spec.md` **chỉ khi có bằng chứng từ video** (dùng `game-design-video-analysis`); không sửa spec để bug biến mất.

**Kết thúc vòng lặp:** người dùng nói rõ chấp nhận → ghi `HUMAN_ACCEPTED` (kèm ngày, commit three.js) vào state và `04_review/ACCEPTANCE.md`. Không có lời chấp nhận rõ ràng thì không sang bước 5.

## 2. Bước 5: Cổng cuối (Unity giống three.js)

Chạy sau khi `unity_port_from_threejs` báo xong. Bốn kiểm tra, mỗi cái cần bằng chứng (ánh xạ, gameplay, asset, hiệu ứng):

| Loại | Kiểm bằng | Đạt khi |
|---|---|---|
| **Ánh xạ (cấu trúc)** | `node <unity_skill>/scripts/check_mapping.mjs --threejs <W>/03_threejs --unity-scripts <W>/05_unity/<Name>/Assets/<Name>/Scripts --unity-data <W>/05_unity/<Name>/Assets/<Name>/Data` (ngoại lệ tên: `03_threejs/UNITY_PORT_MAP.json`) | `MAPPING OK` (cùng lớp, phương thức, sự kiện, hằng số cấu hình đúng giá trị, JSON giống byte) |
| **Gameplay (logic)** | `unity_port_from_threejs/scripts/offline_parity.mjs` + `ParityTest.Run(n)` trong Editor, cho **mọi level** | `PARITY OK`, 0 dòng lệch ở mọi trace |
| **Asset** | `node <skill>/scripts/check_asset_parity.mjs --threejs-art <W>/03_threejs/public/assets/<Name>/Art --unity-art <W>/05_unity/<Name>/Assets/<Name>/Art --config <W>/03_threejs/src/config/GameConfig.js` | `ASSET PARITY OK` (cùng PNG từng byte, mọi sprite của `GameConfig` có ở cả hai nơi) |
| **Hiệu ứng** | danh sách ở mục G của `UNITY_PORTING.md`: với mỗi hiệu ứng, chụp cùng một mốc ở three.js và Unity (cùng seed/`DebugStep`) và so cạnh nhau; đo thời gian/rác bằng `Bootstrap.DebugStepTimed` | từng hiệu ứng có cặp ảnh đã xem + nhận xét; không khung > 8 ms ở level lớn nhất |

Ghi kết quả vào `pipeline_state.json` (`step_5_unity.parity`), đặt `last_ported_threejs_commit`, `status = DONE` chỉ khi cả bốn đạt; phần chưa kiểm ghi vào "Chưa xác minh".

### Mẫu báo cáo cuối

```text
Game <Name> (<slug>): three.js commit <hash> → Unity <phiên bản> (<hash>)
Gameplay: PARITY OK (L1 86/86, L2 108/108 dòng) - offline + Editor
Asset: ASSET PARITY OK (110/110 PNG giống byte)
Hiệu ứng: <n>/<m> đã so ảnh; khung tệ nhất <x> ms (autopilot, level lớn nhất)
Chưa xác minh: âm thanh, hit-stop, cảm giác chơi, chạm thật, Android
Việc người dùng cần làm: chơi thử bản Unity, nghiệm thu
```

## 3. Chỉnh sửa sau khi đã có bản Unity

Mọi chỉnh sửa gameplay/hiệu ứng làm ở **three.js trước** (nguồn sự thật), nghiệm thu lại (bước 4), rồi `sync` sang Unity (`unity_port_from_threejs` chế độ `sync`, port phần chênh lệch từ `last_ported_threejs_commit`) và chạy lại Cổng cuối. Không sửa tay riêng ở Unity (sẽ lệch trace/hiệu ứng).
