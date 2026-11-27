# Food Run – M01 prototype (three.js)

Bản dựng lại gameplay Level 1 của Food Run bằng three.js, dùng các PNG tách từ XAPK
(`../05_gameplay_assets`). Source được tổ chức để sau này chuyển sang Unity (xem `UNITY_PORTING.md`).

> Đây là prototype **lấy cảm hứng từ video**, không phải bản khôi phục. Game gốc là C++ native
> (không phải Unity), nên không có mesh, animation, âm thanh, level data hay tham số gốc.
> Mọi giá trị (tốc độ, vị trí cổng, cưa, boss…) đến từ `gameplay_spec.md` / `BUILD_SPEC.md`
> với nhãn `OBS`/`INF` (xem `public/assets/FoodRun/Data/level_m01.json`).

## Chạy

```powershell
cd workspace_output/food_run/06_threejs
npm install        # đã cài sẵn three + vite
npm run dev        # http://localhost:5173
```

- Kéo ngang một ngón/chuột để điều khiển nhóm. Chạm đầu tiên bắt đầu chạy.
- `?autoplay=1`: autopilot tự chơi (chỉ để kiểm thử). `?aspect=9:16|9:20|9:21|free` hoặc nút ở thanh dưới.
- `npm run test:sim`: mô phỏng gameplay không cần trình duyệt (chứng minh `src/gameplay` không phụ thuộc three.js).
- Console: `window.__game` (trạng thái), `window.__bus` (sự kiện).

## Chỉnh theo video và phản hồi (mới nhất)

- **Sinh đơn vị qua cổng:** đối chiếu video (burst 20 fps): một vệt sáng trắng phủ cả nhóm trong ~100 ms và đội hình mới đầy đủ sau ~150 ms. Bản dựng: đơn vị mới sinh ở tâm, trễ ngẫu nhiên ≤ 30 ms, trào ra với `bloomRate 22`; đơn vị cũ bị đẩy ra cùng nhịp (`pushRate 20` trong 0,3 s); hiệu ứng mờ/nở `spawnFade 0,1 s`; vệt sáng phủ cả đội hình (`FxSystem.dust` theo `formationRadius`).
- **Cảm giác sinh (game feel):** mô tả đầy đủ + công thức ở `../00_game_design_study/M01_First_Playable_Level/spawn_spec.md`. Phần OBS lấy từ video quay chậm; phần INF (gợn sóng ≤ 50 ms, nảy 13%, nhãn số phóng ×1,4, sáng cộng mềm) chỉnh ở `GameConfig.juice` (đặt 0 để có bản giống video thuần).
- **Kéo ngang:** nhóm bám theo ngón nhanh hơn ~15% (`run.followSmooth` 0,10 → 0,087 s).
- **Nhảy qua khe/bệ dốc:** **cả nhóm** lên bệ cùng lúc: khi tâm nhóm tới bệ và nằm trên bệ (lề nửa bán kính nhóm), mọi đơn vị cùng cất cánh, bay chung một cung cầu vồng theo z của nhóm (không có đơn vị nào tự rơi/lộn) và cùng chạm đất một lúc. Tâm nhóm trượt bệ thì không ai nhảy, đơn vị nào vào khe sẽ rơi. Không làm mượt riêng từng đơn vị.
- **Cỡ đơn vị:** thu nhỏ theo số lượng đến sàn `unitSize.floor` của level (Level 1: 0,5, đúng cỡ lúc 39 con trong video) rồi giữ nguyên, không nhỏ dần nữa. Level 2 sàn 0,2 và chỉ nhỏ thêm khi quá `hold` 900 con để khối không tràn đường (`Crowd.unitSize`, dữ liệu trong `level_m0N.json`).
- **Khối lớn lấp kín làn:** khối nở ngang tới sát hai mép đường (chừa `crowd.minSteer` 0,4 m để vẫn lái trái/phải chọn cổng được), đơn vị thừa mới dàn dài ra theo chiều sâu (z). Tâm nhóm bị kẹp theo bề rộng thật của khối (`Crowd.packHalfWidth`, `GameController.clampX`) nên không đơn vị nào lan ra ngoài mép đường.
- **Dạt sát tường:** khi tâm nhóm bị đẩy sát mép đường, đơn vị lẽ ra ra ngoài mép được ép vào tường và trượt về phía trước (`wallSpread`), đội hình dàn thành hình nêm lên trên thay vì giữ hình tròn (`Crowd.update(dt, groupX)`).
- **Độ nhạy kéo:** hai nút tròn ở hai góc trên màn hình: "−" (trái) giảm, "+" (phải) tăng độ nhạy của tay/chuột (hệ số 0,5 → 3, mỗi lần bấm đổi 0,1, các bước trong `GameConfig.input.sensitivityLevels`, mặc định ×1). Nhãn ở giữa hiện hệ số hiện tại; lựa chọn được nhớ (localStorage). Hệ số 1 = kéo hết bề ngang màn hình đi hết bề rộng đường. Nút không làm game bắt đầu chạy và không điều khiển đội (`Hud.buildSensitivity`, `PointerInput.stepSensitivity`). Biểu tượng bánh răng dời xuống dưới nút "−".
- **Điều khiển kéo thả tương đối:** nhấn giữ ở đâu mà không kéo thì nhóm đứng yên; chỉ khi kéo nhóm mới di chuyển theo độ dịch (`PointerInput`, `sync`, `reset`).
- **Màu đường:** sáng lóa (`roadStripe #f2f9ff`, `fog #f4faff`, `pillar #a8cdff`).
- **Hình dạng khối khi spawn:** lưới lục giác (`crowd.rowDz 0.9`, `depthStretch 1.0`, `packing 0.85`) đo theo video: 39 đơn vị ≈ 6 x 4.4 bề ngang đơn vị, các hàng chồng ~30% theo chiều sâu.
- Các trace (`trace_seed1.txt`, `trace_m02_seed1.txt`) đã sinh lại vì những thay đổi này ảnh hưởng vị trí đơn vị.

## Level 2 (M02, tối đa 2000 đơn vị)

- Dữ liệu `public/assets/FoodRun/Data/level_m02.json` (INF, tự thiết kế vì không có dữ liệu gốc): chuỗi cổng nhân (`×3`, `×4`, `×5`, `×2`) đưa nhóm chạm trần **2000** ở hai đoạn (z≈112 và z≈178); boss 800 (đánh 40/nhịp); tấm chắn 100/350/900.
- Chơi xong Level 1 (màn Win) bấm **NEXT LEVEL** để sang Level 2; sau Level 2 bấm lại thì quay về Level 1. Thua thì TRY AGAIN chơi lại đúng level đang chơi.
- 2000 đơn vị vẽ bằng một `InstancedMesh` (sắp xếp từ xa đến gần mỗi khung hình), mô phỏng mất ~0,1 ms mỗi bước. Trần số lượng là `maxCount` trong file level; kích thước đơn vị thu nhỏ tới `unitSizeMin` để vừa bề ngang đường.
- `npm run test:sim2` tạo `tools/trace_m02_seed1.txt` (tự động chơi thắng, đạt 2000).

## Luồng chơi đã dựng (M01)

Idle (gợi ý "DRAG TO MOVE", bánh răng) → chạy tự động, kéo ngang → 5 hàng cổng `+N`/`×N` (mỗi hàng ăn một làn)
→ **bệ nhảy cam (jump pad) + đoạn đường đứt**: đơn vị nào đứng lên bệ thì bật qua khoảng đứt sang cầu kế tiếp, đơn vị đứng ngoài bệ rơi xuống và mất
→ cưa tuần tra nằm dẹt trên đường (cắt theo nhịp 125 ms) → boss táo (phóng to, cười → giận → hoảng, trừ 1–1 mỗi 125 ms, vỡ 40 mảnh)
→ bệ dốc thứ hai bên trái + hàng cưa chắn → vạch đích → **đường cầu vồng phẳng với 3 tấm chắn hạng #20/#19/#18**: nhóm húc vào, tấm chắn vỡ đôi bay ra hai bên (mỗi tấm tốn 5/10/15 đơn vị; không đủ thì nhóm bị dùng hết ở tấm đó) → khoai tây chiên + "+300", nhóm thành xu
→ thẻ **Level 1 COMPLETED!** (gauge 30%, bộ đếm xu, NEXT LEVEL chỉ hiển thị).
Thua khi nhóm về 0 → 0,4 s → "EVERYONE DIED." + TRY AGAIN (restart).

## Cấu trúc

```text
public/assets/FoodRun/
  Art/{Characters,Obstacles,UI,Fx,Util,Font}/*.png   copy từ ../05_gameplay_assets (MANIFEST.tsv: id gốc, nguồn)
  Data/level_m01.json                                 dữ liệu level (cổng, cưa, boss, đích, cầu thang)
src/
  config/GameConfig.js     hằng số chỉnh được + đường dẫn sprite       ↔ ScriptableObject GameConfig
  core/                    EventBus, Coords, Input (Pointer/Autopilot) ↔ C# events, IGameInput
  gameplay/                LUẬT CHƠI THUẦN, không import three.js      ↔ C# thuần (model) + GameController
    Crowd.js  LevelModel.js  GameController.js
  view/                    render three.js (sprite, mesh, camera)       ↔ MonoBehaviour/Prefab
  ui/Hud.js                HUD DOM anchor theo %                        ↔ Canvas + RectTransform anchors
  dev/DevBar.js            tiện ích dev
tools/simulate.mjs         mô phỏng headless
```

## Bổ sung từ ảnh tham chiếu của bạn

- Lưỡi cưa nằm dẹt trên mặt đường và **tự xoay ngược chiều kim đồng hồ** (`GameConfig.saw.spin`, rad/s).
- Bệ nhảy là **dốc thấp nghiêng ~30°** (`jump.rampAngleDeg`): đơn vị trượt lên dốc rồi bay ra theo đúng góc dốc (cung parabol tiếp tuyến), co lại khi lên dốc, giãn khi rời bệ, co khi hạ cánh.
- Cuối màn là đường cầu vồng + tấm chắn vỡ đôi, thay cho cầu thang (`runway` trong `level_m01.json`; số tiền hạng và hp tấm chắn là INF).
- Qua cổng `+N`/`×N`: đơn vị mới sinh ra **từ giữa nhóm rồi tràn ra** vị trí của chúng (`GameConfig.crowd.bloom*`), kèm hiệu ứng nở to dần.
- Đơn vị đang bay qua đoạn đứt **miễn nhiễm với lưỡi cưa** đặt trong đoạn đó (`gap_saw` trong `level_m01.json`).
- Đoạn đường đứt (nền xanh) + bệ nhảy cam/hồng có 3 mũi tên trắng; vị trí, kích thước, độ cao nhảy là INF (`level_m01.json` → `gaps`). Spec/BUILD_SPEC cũ chưa có phần tử này.

## Những gì KHÔNG có / cần bạn quyết định

- Burger mặc định dùng `burger_unit_c` (tròn, vẻ mặt hoảng) vì chưa có PNG "cười má hồng" như video; đổi ở `GameConfig.sprites.burger`.
- Boss: `apple_boss_a` = giận, `apple_boss_b` = hoảng (chưa phân biệt chắc, GAP-10).
- Xu: dựng bằng vòng tròn trắng tô đỏ + số "1" (xu PNG gốc là vàng chữ "$").
- Không có: âm thanh, mô hình 3D, animation gốc, đường/cổng/cầu thang gốc (dựng bằng code), quy tắc ra % gauge, level 2+.
- Chưa đối chiếu theo khung hình với video (chưa chạy qa/phase sheet). Chưa kiểm hit-stop/cảm giác chơi.
