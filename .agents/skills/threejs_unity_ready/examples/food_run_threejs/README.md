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
