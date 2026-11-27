# Kiến trúc three.js sẵn sàng port Unity

Mục tiêu: mỗi file có đúng một "bạn" trong Unity, và phần logic đủ thuần để dịch từng dòng sang C#.

## 1. Lớp và luật phụ thuộc

```text
src/
  core/      EventBus, Coords, Rng, Input            không biết game
  config/    GameConfig.js                           dữ liệu thuần
  gameplay/  LevelModel, GameController, models      luật chơi thuần
  view/      Assets, BitmapFont, Labels, Stage, WorldView, *View, FxSystem   three.js, chỉ đọc gameplay
  ui/        Hud                                     DOM, chỉ đọc gameplay + bus
  dev/       DevBar     main.js nối dây
tools/       simulate.mjs, check_layers.mjs, trace_seed1.txt
public/assets/<Game>/{Art,Data}
```

Phụ thuộc chỉ đi xuống: `view/ui → gameplay → core/config`. `gameplay` không import `view/ui`. Phần thuần (`gameplay`, `config`, `core/{EventBus,Rng,Coords}`) cấm: `three`, `document/window`, `Math.random()`, `Date.now/performance.now`, `setTimeout/RAF` (`check_layers.mjs` kiểm).

## 2. Hợp đồng

- **Sự kiện:** `<danh từ>:<động từ>`, payload phẳng, ghi ở `docs/EVENTS.md`. Chung: `reset`, `state {state}`, `count {count}`, `result:win`, `result:lose`. Thứ tự phát là một phần hành vi.
- **Input:** `{ update(dt), normX ∈ [0,1], consumeTouchStart(), reset(), sync(n) }` (`reset`/`sync` tuỳ chọn); `PointerInput` cho người, `AutopilotInput` (chỉ đọc state công khai) cho test. **Kéo thả theo kiểu tương đối:** vị trí chạm xuống không quan trọng, chỉ độ dịch chuyển mới đổi `normX` (nhấn giữ không kéo thì nhóm đứng yên); game ghi ngược `sync` khi chạm giới hạn đường để không có vùng chết. Độ nhạy là một hệ số nhân lên độ dịch (`stepSensitivity(±1)`, các mức nằm trong config), chỉnh bằng hai nút góc trên của HUD.
- **Controller:** `constructor({config, level, bus, input, rng})`, `tick(dt)` (dt kẹp 0.05), `reset()/restart()`, `state`.
- **Dữ liệu:** số level ở `Data/level.json`, hằng số ở `GameConfig.js`, mỗi số có nhãn nguồn (`OBS/INF/DATA/GAP`). `LevelModel` giữ state chạy (cờ `done`, hp) và tạo lại trong `reset()`; không sửa JSON gốc.

## 3. Hệ trục, thời gian, ngẫu nhiên

- x phải, y lên, z tiến, 1 đơn vị = 1 mét, giây. Vẽ bằng `setThree(obj, x, y, z)` (đặt z âm). Mặt phẳng ngang: `PlaneGeometry` + `rotation.x = -π/2`, đỉnh texture hướng tiến.
- Hệ thống có nhịp cố định dùng bộ tích luỹ: `acc += dt; if (acc >= tick) { acc %= tick; ... }`. Hẹn giờ của luật là biến trong state (`_loseTimer`), không `setTimeout`.
- `rng` truyền vào (mulberry32), thứ tự gọi cố định; sort ổn định (JS mặc định đúng; ghi chú để bản C# dùng `OrderBy`).

## 4. Quy ước view

- Nhân vật/nhãn: `THREE.Sprite` (billboard), pivot nhân vật đáy giữa. Vật nằm dẹt trên đường: mesh phẳng.
- Thứ tự vẽ: vật trong suốt `depthWrite=false`; vật dán mặt đường vẽ trước sprite (`renderOrder` âm); nhãn đếm `depthTest=false` trên cùng.
- Màu hex là sRGB; `Color.setHSL/setRGB` nhận giá trị tuyến tính (nhớ khi đối chiếu màu giữa các engine).
- Chữ từ glyph PNG rời: đáy = baseline, khoảng cách 6% chiều cao, dấu cách 35%, viền = bản sao glyph tô màu ở 16 hướng.
- HUD: `place(el, {x, y, w})` (tâm theo % màn hình từ trên-trái, w theo % chiều rộng); nút có `data-ui-button`.
- FOV dọc cố định; kiểm tối thiểu ba tỉ lệ cùng hướng (ví dụ 9:20, 9:16, 9:21).

## 5. Khuôn một hệ thống gameplay

```js
_checkGates(prev) {                       // điều kiện → đổi state → emit
  for (const g of this.level.gates) {
    if (g.done || !(prev < g.z && this.z >= g.z)) continue;
    /* đổi state */  this.bus.emit('gate:applied', {...});
  }
}
```

Dữ liệu trong `LevelModel` (kèm cờ), phương thức kiểm trong controller, sự kiện cho view. Mỗi hệ thống một phương thức.

## 6. Mẫu đã dùng được (xem `examples/food_run_threejs/`)

| Nhu cầu | Cách làm |
|---|---|
| Đám đông tăng/giảm | model `Crowd` (lưới lục giác từ tâm ra, ease về ô); view dùng sprite |
| Đơn vị mới "nở ra từ giữa" | sinh ở tâm, trễ ngẫu nhiên, ease riêng trong `bloomTime` |
| Hiểm hoạ có nhịp | bộ tích luỹ, mỗi nhịp giết tối đa `max(min, ceil(fraction·n))` |
| Giao tranh theo nhịp | `fight.tick`, trừ `perTick` hai bên |
| Bệ dốc + khe | quỹ đạo tiếp tuyến với dốc; đang bay thì miễn nhiễm hiểm hoạ |
| Chuỗi thắng theo mốc | cờ `once(k, cond, fn)` trong state kết thúc |
| Tấm chắn vỡ đôi | hai nửa UV 0–0.5/0.5–1, bay ra và mờ dần |
| Nhiều level | `levels[]` + `loadLevel(i)/nextLevel()`, sự kiện `level:loaded` để view dựng lại; thông số theo level (`maxCount`, `boss.perTick`) nằm trong JSON |
| Nhóm bay qua khe/bệ nhảy | trạng thái theo nhóm cho từng khe (`null→air→done` / `missed`); độ cao là hàm của z nhóm |
| Ép sát tường | `Crowd.update(dt, groupX)`: ô vượt tường bị đưa vào tường và trượt về phía trước (`wallSpread`) |
| Đội đông | khối lấp kín làn rồi dàn dọc; cỡ đơn vị có sàn theo level |
| Kéo thả | tương đối + `reset/sync` + hệ số độ nhạy (xem PORTABILITY.md §4) |
| Hàng nghìn đơn vị | một `InstancedMesh` ghi lại mỗi khung hình theo thứ tự xa→gần, alpha theo instance (`onBeforeCompile`), trần `maxCount`; không tạo object cho từng đơn vị |

## 7. Bẫy đã gặp

Bản tổng hợp đầy đủ + checklist "sẵn sàng port": `PORTABILITY.md`.


- Vite tải lại trang khi sửa file: mất trạng thái tua; chụp xong mới sửa.
- Khi sửa file bằng script có chuỗi chứa `\n`, kiểm lại file (dễ ra xuống dòng thật trong chuỗi).
- Script PowerShell: tên biến không phân biệt hoa thường (`$W` = `$w`); `Split('\','/')` nhận hai tham số kiểu khác.
- Đường dẫn có dấu cách: dùng `fileURLToPath`, không `URL.pathname`.
