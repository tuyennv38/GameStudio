# M01 Gameplay Spec
Video: Stone Grass.mp4 | M01: 00:00 → 02:40 (core loop; bỏ ad/popup) | 720x1600 portrait, 24.11 fps | ảnh: screens/01_layout_grid.jpg, 06_sell_layout_grid.jpg, feel/*
Banner quảng cáo ở đáy (~7% cao) và overlay quảng cáo: BỎ QUA, không dựng.

## 1. Bố cục (01_layout_grid.jpg, 06_sell_layout_grid.jpg)
| Mã | Phần tử | Vị trí tâm (x%,y%) | Neo | Kích thước (w%,h%) | Mô tả nhận diện | Trạng thái Idle | Nguồn |
|---|---|---|---|---|---|---|---|
| E01 | Nút cài đặt (bánh răng) | 7,8 | trên-trái, mép trên 8%, trái 7% | 7,3 | bánh răng xám đen | tĩnh | OBS 01_layout_grid |
| E02 | Bộ đếm gem | 70,7.3 | trên-phải, mép trên 7% | 24,3 | kim cương xanh + pill tối, số trắng | "0" | OBS 01_layout_grid |
| E03 | Bộ đếm xu | 88,7.3 | trên-phải, mép trên 7% | 18,3 | xu vàng "$" + pill tối, số trắng | 0 → 174 → 742 theo bán | OBS 01 grid, storyboard |
| E04 | Thanh tiến độ level + 3 sao | 67,12 | trên, mép trên 12% | 49,3 | nền tối, phần lấp cam; 3 sao đen ở x=70/80/90% | cam lấp ~10–40% (tăng chậm theo cắt) | OBS 06_sell grid |
| E05 | Mốc thưởng dưới sao (cờ ca-rô, xu, gem) | 70/80/91, 15.5 | trên, mép trên 15.5% | 3 mỗi icon | cờ ca-rô, xu vàng, gem xanh nhỏ | tĩnh | OBS 01 grid |
| E06 | Gauge sức chứa dọc "n / 360" | 7,28 | trái, mép trái 4%, y 21–36% | 5,15 | chậu cây cam ở đầu, thanh dọc nền đen, lấp gradient xanh (đáy)→vàng→đỏ (đỉnh) khi đầy, chữ trắng xoay dọc | 0/360 rỗng | OBS 01 & 06 grid |
| E07 | Nút Shop (xe đẩy) | 95,20 | phải, sát mép phải, mép trên 18% | 12,5 | nền xanh dương, giỏ trắng, bị cắt nửa bởi mép | tĩnh | OBS 01 grid |
| E08 | Nút no-ads | 89,22.5 | phải, mép trên 21% | 7,3 | vòng đỏ gạch chéo + chữ ADS (ngoài core, có thể bỏ) | tĩnh | OBS 01 grid |
| E09 | Xe cắt cỏ + tài xế | 50,45 (xe luôn quanh giữa màn, y 38–50%) | giữa | 20,12 | xe nhỏ vàng, mũi trắng kem, 4 bánh đen, tài xế người trắng không mặt, khung bảo hộ vàng | đứng yên khi không kéo | OBS 06_sell grid |
| E10 | Rơ-moóc + tháp khối cỏ | 52,30 (tháp dựng lên, vượt mép trên khi đầy) | bám sau xe | 12,45 | máng vàng sau xe; tháp hộp lưới khối xanh lá đậm, mỗi khối viền đen | 0/360: rơ-moóc trống | OBS 06_sell grid, feel_01 |
| E10b | Tháp đầy (đỏ) | như E10 | | | toàn bộ khối đỏ đậm khi 360/360, nhấp đỏ↔xanh đậm | | OBS 06_sell, feel_04 |
| E11 | Lưỡi cưa | 40,50 trong ảnh 06 (đĩa nằm trước/ dưới xe ~8% phía trước mũi xe) | gắn trước xe | 14,7 | đĩa xám răng cưa, tâm sáu cạnh đỏ | quay liên tục | OBS 01 & feel_01 |
| E11b | Lưỡi cưa thứ 2, 3 (sau nâng cấp) | cạnh E11 ngang hàng | | | cùng kiểu | | OBS storyboard 1:51–2:33 |
| E12 | Khối cỏ bay | sinh tại E11, bay lên ngọn E10 | | 2,1 mỗi khối | hộp xanh lá, xoay lộn | | OBS feel_02 |
| E13 | Cỏ cao (chưa cắt) | phủ ~80% màn | nền | | sợi dày xanh đậm, nền xa vàng (lúa) | lay nhẹ | OBS storyboard 0:03 |
| E14 | Cỏ đã cắt (sọc) | vệt theo đường xe | | rộng bằng cụm cưa | xanh sáng, sọc ngang sáng/tối | | OBS feel_01 |
| E15 | Cầu ván gỗ + nước | 50,25 đầu màn | | 66,17 | ván nâu có đinh, nước xanh bên dưới/cạnh | | OBS 01 grid |
| E16 | Nền đường xám (bãi xuất phát/bán) | 50,60 | | toàn màn | nhựa xám, vệt bánh tối | | OBS 01 grid |
| E17 | Ô SELL | ~25,75 lúc đầu; khi xe vào ~40,50 | | 40,20 | nền đỏ tím sẫm, viền trắng, chữ "SELL" trắng dọc | | OBS feel_05 f0–f9 |
| E18 | Nhà máy thu mua + phễu | 12,45 (lộ từ mép trái) | | 25,30 | tòa nhà xanh dương nhạt, nóc phễu gỗ chứa cỏ | phễu đầy cỏ | OBS feel_05 f6–f21 |
| E19 | Chữ nổi "+5$", "+13.." | cạnh xe/nhà máy | | | chữ vàng-trắng viền nổi lên | | OBS feel_05 f10–f21 |
| E20 | Joystick nổi | tâm theo điểm chạm (vd 78,57); knob lệch theo hướng kéo | tự do | vòng 12,6; knob 6,3 | vòng trắng mảnh + chấm trắng đặc | chỉ hiện khi chạm | OBS storyboard 0:03+ |
| E21 | Bàn tay hướng dẫn + vệt mờ + mũi tên | tay 55,59; vệt 50,50; mũi tên xanh trên ván | | tay 15,7 | tay trắng viền đen; 3 chevron ^ xanh lá trên ván | chỉ lúc mở màn | OBS 01 grid |
| E22 | Chevron chỉ đường tới SELL | trên mặt đất trước xe | | 6,3 mỗi cái | chevron "<" trắng đậm xếp hàng, nhấp nháy | hiện khi đầy | OBS 06_sell, feel_04 |
| E23 | Nhãn "UPGRADE", "SHOP" trên bãi | 95,25 / 95,35 | phải | 7,12 | nhãn tím dọc | | OBS storyboard 1:48 |
| E24 | Cây trồng (hướng dương, cây non) | rải rác | | | cọng xanh/vàng | | OBS feel_01 |
| E25 | Khu nền lục vàng, hàng rào, thùng gỗ | 20,80 khi tới bãi | | 40,15 | viền đá, thùng gỗ | | OBS feel_05 |
- Che nhau: HUD (E01–E08) luôn trên cùng; tháp E10 chui dưới HUD khi vượt lên. Joystick E20 trên gameplay.
- Camera: bám xe, nghiêng 3D; khi về bãi camera trượt cho lộ nhà máy bên trái (OBS feel_05 f0–f6).

## 2. Input & luật
- Input: chạm giữ + kéo bất kỳ đâu → joystick nổi tại điểm chạm (OBS); hướng kéo = hướng xe (INF, xe quay mượt); thả = dừng (INF).
- Luật:
  1) Xe chạy theo hướng kéo, tốc độ ~không đổi (INF); lưỡi cưa luôn quay.
  2) Cỏ chạm lưỡi cưa bị cắt thành cỏ sọc thấp, mỗi cắt sinh khối bay lên rơ-moóc, gauge +1 mỗi ~150 ms khi cắt dày (OBS feel_02: 156→159 trong ~460 ms).
  3) Gauge n/360; n=360 thì tháp đỏ nhấp nháy. Cắt tiếp khi đầy: NOT_OBSERVED.
  4) Lái vào ô SELL: khối bay vào phễu, xu tăng, gauge về 0 (OBS feel_05, storyboard 2:39).
  5) Ngoài core: nút Upgrade mở panel 3 dòng nâng cấp (giá xu hoặc FREE qua quảng cáo); sau đó thêm lưỡi cưa (1→2→3).
- Edge: tutorial hiện đầu màn rồi tắt khi bắt đầu kéo (OBS 0:00→0:03). Xe sát nước vẫn đi tiếp (1:57, 2:18); rơi nước/biên: NOT_OBSERVED.

## 3. Timeline sự kiện
| t | Sự kiện | Animation/quỹ đạo | VFX/Camera/UI | Thời lượng đo | Nguồn |
|---|---|---|---|---|---|
| 0:00 | Idle: xe ở bãi xám, tay hướng dẫn, 0/360 | xe đứng, tay nhấn | tay + mũi tên xanh trên ván | — | OBS 01_layout |
| 0:00–0:03 | Input đầu: xe chạy lên ván vào cỏ | xe tiến, cưa chạm cỏ | joystick nổi hiện, tutorial tắt, camera bám | ~3 s | OBS storyboard_01 |
| 0:03–1:15 | Cắt cỏ liên tục, gauge 7→360 | xe lượn, vệt sọc dài ra | khối bay, tháp cao dần, E04 lấp | ~70 s | OBS storyboard_01 |
| ~1:14–1:16 | Đầy 360 | tháp đỏ nhấp | chevron E22 chỉ về SELL | — | OBS 06_sell grid |
| 1:16–1:20 | Về bãi, bán lần 1 | xem 3b | xu 73→524 | ~5 s | OBS storyboard_02 |
| 1:21+ | Popup Rate us, panel Upgrade, ad thưởng | NGOÀI core | | | OBS |
| 1:48–2:33 | Vòng 2 với 2–3 cưa, gauge 0→360 ≈ 45 s | | | | OBS storyboard_03 |
| 2:33–2:36 | Đầy, chạy về SELL, bán | xem FEEL-03/04 | | | OBS feel_04/05 |
| 2:39 | Gauge 0, xu 742, quay lại bãi | idle | | | OBS storyboard_03 |

## 3b. Animation & FX
| ID | Sự kiện | Phần tử | Chuyển động | Thời lượng/trễ | Lớp hiệu ứng | Thứ tự | Nguồn |
|---|---|---|---|---|---|---|---|
| FX-01 | Cưa cắt cỏ | E11, E13, E14 | cưa quay, cỏ chạm biến thành cỏ sọc | liên tục | bụi/mảnh cỏ nhạt quanh cưa | cỏ→khối | → FEEL-01 |
| FX-02 | Khối nhập tháp, gauge +1 | E12, E10, E06 | cung bay từ cưa lên ngọn tháp | ~170–250 ms/khối | tháp cao thêm, số đếm +1 | khối đến → +1 | → FEEL-02 |
| FX-03 | Đầy 360 | E10b, E06, E22 | tháp đỏ nhấp đỏ↔xanh đậm | xem FEEL-03 | chevron nhấp nháy | cùng lúc | → FEEL-03 |
| FX-04 | Vào SELL & bán | E09, E10, E17, E18, E19, E03 | khối bay cung vào phễu, tháp thấp dần | ~0.5–1 s | chữ +$ nổi, hạt xanh trong phễu, xu tăng | khối→phễu→xu | → FEEL-04 |
| FX-05 | Camera tới bãi | camera | trượt lộ nhà máy | ~0.25 s | | | → FEEL-04 |
Không xảy ra (đã kiểm 24 fps): không hit-stop, không rung màn hình khi cắt hay khi bán.

## 4. Win
NOT_OBSERVED (game vô hạn).
## 5. Lose / Miss
NOT_OBSERVED.
## 6. Chưa chắc chắn
- INF: tốc độ xe, độ trượt khi thả, hành vi khi đầy mà vẫn cắt, giá nâng cấp, điều kiện nhận sao ở E04.
- NOT_OBSERVED: âm thanh, ra biên, thua, nội dung mốc thưởng E05.
