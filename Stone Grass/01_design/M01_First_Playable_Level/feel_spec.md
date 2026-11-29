# M01 Feel spec (spawn + va chạm)
Video: Stone Grass.mp4 | fps gốc thực: 24.11 → 1 khung = 41.5 ms (±1 khung) | sheet: screens/feel/*.jpg (feel_01_cut, feel_02_cubes_zoom, feel_04_sell, feel_05_sellpay)
Ghi chú: Fps 0 của script lỗi (metadata 90000 fps), đã dùng -Fps 24. Chưa tạo clip quay chậm.

## 0. Bảng sự kiện
| ID | Loại | Sự kiện | Phần tử | Lần quan sát | Ghi chú |
|---|---|---|---|---|---|
| FEEL-01 | VA CHẠM | Lưỡi cưa chạm cỏ cao | E11, E13, E14 | t=26.6 (feel_01_cut) | cũng lặp mọi giây khi cắt |
| FEEL-02 | SPAWN | Khối cỏ bay vào tháp | E12, E10, E06 | t=26.8 (feel_02_cubes_zoom) | |
| FEEL-03 | SPAWN/trạng thái | Tháp đầy chuyển đỏ nhấp nháy | E10b, E22 | t=153.6 (feel_04_sell) | thời điểm chuyển đỏ chưa chụp, chỉ thấy trạng thái đầy |
| FEEL-04 | VA CHẠM | Xe vào ô SELL: bán | E09, E10, E17, E18, E19, E03 | t=155.4 (feel_05_sellpay) | |

## 1. SPAWN
### FEEL-02 Khối cỏ bay
- Trigger: cỏ bị cưa cắt; số lượng: ~1 khối cho mỗi +1 gauge, thực tế thấy 3–4 khối/460 ms (OBS feel_02 f0–f11, gauge 156→159).
- Xuất phát: vùng cưa (đáy khung) → bay lên cạnh tài xế → ngọn tháp (cao hơn xe ~35% màn hình); hạ vào ngọn tháp.
- Thứ tự/độ lệch: lần lượt, cách nhau ~2–3 khung (80–120 ms) (OBS).
- Đường đi: cung parabol, vừa bay vừa xoay lộn, nhanh lên rồi chậm lại ở đỉnh (INF); mỗi khối bay ~5–6 khung (210–250 ms) (OBS feel_02 f0→f5 một khối).
- Scale: khối ~2% chiều rộng màn, không thấy co/phóng (OBS); alpha 100% (không mờ).
- Màu: xanh lá giống khối trong tháp, có viền đen mảnh.
- Đi kèm: mảnh cỏ nhạt quanh cưa (FEEL-01). Tháp cao thêm ngay khi khối đến (không thấy flash/nảy).
- Số liệu UI: gauge tăng từng đơn vị, mỗi ~150 ms (OBS 156→157 f1, 158 f5, 159 f8); nhãn không "đấm".

## 2. VA CHẠM
### FEEL-01 Cưa cắt cỏ
- Khung chạm: liên tục khi cưa vào cỏ. Cỏ phía trước cưa biến mất ngay, để lại vệt cỏ ngắn sọc (OBS feel_01).
- Phản ứng: mảnh/bụi cỏ nhạt xoáy quanh đĩa, cưa không bị đẩy, xe không rung, không squash. Hạt: xám-trắng nhạt (INF cỏ vụn), sống ~2–3 khung.
- Hit-stop: không có. Rung màn hình: không có.
### FEEL-03 Tháp đầy
- Gauge chạm 360, toàn tháp đỏ (OBS 06_sell_layout, feel_04 f0–f3 đỏ rồi f4–f15 xanh đậm, f16 và f20 đỏ lại: nhấp nháy đỏ↔xanh, chu kỳ không đều ~4–12 khung; INF: nhấp ~0.5 s). Chevron trắng chạy về SELL.
### FEEL-04 Bán
- Tiếp xúc đầu: xe vào mép ô SELL ở t≈2:35.6 (f4 feel_05); nhà máy lộ từ trái f5–f9.
- Kết quả: t=2:35.82 (f10) xu 174→309 (+135) cùng "+13" nổi; f11–f21 tháp thấp dần, khối bay từng cái theo cung từ ngọn tháp vào phễu (f10–f21), hạt cỏ xanh lục xoáy ở phễu từ f12; xu 309→432 ở f18 (+123); chữ "+5$" nổi quanh xe liên tục (f14–f21).
- Số đổi theo bước, không đếm cuốn mượt (INF: nhảy theo từng đợt ~8 khung = 330 ms).
- Hit-stop: không có. Rung màn hình: không có.
- Sau: gauge 0/360, xu cuối 742 tại t=2:39 (storyboard_03); xe rời ô SELL.

## 3. Công thức cảm giác
FEEL-02: t=0 cưa chạm cỏ → +~40 ms khối nảy khỏi cưa → +40–250 ms bay cung qua tài xế → +210 ms hạ vào ngọn tháp, gauge +1, tháp cao thêm; khối mới mỗi 80–120 ms.
FEEL-04: t=0 xe vào pad → +~170 ms camera lộ nhà máy → +~290 ms (f10) xu nhảy +135 và "+13" → +330–840 ms khối lần lượt bay vào phễu, hạt xanh, chữ +5$ → xu nhảy lần 2 ở ~+630 ms.

## 4. Thông số
| Tham số | Giá trị | Nguồn |
|---|---|---|
| Nhịp gauge khi cắt dày | ~1 / 150 ms | OBS feel_02 |
| Bay mỗi khối | 210–250 ms | OBS |
| Khoảng cách khối | 80–120 ms | OBS |
| Xu nhảy khi bán | +135 (f10), +123 (f18) | OBS feel_05 |
| Chu kỳ nhấp đỏ khi đầy | ~0.5 s (không đều) | OBS/INF |

## 5. KHÔNG xảy ra
- Không hit-stop, không rung màn hình, không squash xe, không flash trắng khi cắt/bán, không số bay lên to khi cắt.

## 6. NOT_OBSERVED / NOT_MEASURABLE
- Khung gauge chạm 360 (chuyển đỏ lần đầu); số lượng khối cắt chính xác mỗi giây; âm thanh; cung ngược khi tháp thấp dần cuối cùng (che bởi ad/HUD).
