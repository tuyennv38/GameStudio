# Ghi chú port sang Unity: StoneGrass (M01)

Phạm vi: chỉ tài liệu. Việc port làm sau (skill `unity_port_from_threejs`); kiến trúc dưới đây giữ cho port gần như dịch từng dòng.
Hệ trục gameplay như Unity: x phải, y lên, z tiến; hướng xe `h` (rad): hướng đi = `(sin h, cos h)`, h = 0 là +z. `core/Coords.js` lật z chỉ khi vẽ.

## A. Bảng file → thành phần Unity
| three.js | Unity (lớp C# đích) |
|---|---|
| `config/GameConfig.js` | `GameConfig` (static class, double; nhóm `Mower`, `Saws`, `Gauge`, `Sell`, `Progress` là gameplay) |
| `public/assets/StoneGrass/Data/level.json` | TextAsset + parser double-safe → `LevelData` |
| `core/EventBus.js` | `GameEvents` |
| `core/Rng.js` | `Rng` (hiện chưa dùng trong gameplay, giữ cho hợp đồng) |
| `core/Coords.js` | `Coords` (Unity không cần lật) |
| `core/Input.js` | `IGameInput`, `PointerInput` (joystick nổi), `AutopilotInput` |
| `gameplay/Field.js` | `Field` (C# thuần: `byte[] cut`, `int[] cutLog`) |
| `gameplay/LevelModel.js` | `LevelModel` |
| `gameplay/GameController.js` | `GameController` (C# thuần, `Tick(dt)`) |
| `view/Assets.js` | `Assets` (Addressables: 12 GLB/FBX + 8 PNG) |
| `view/Stage.js` | `Stage` (Camera follow + dịch ngang khi bán) |
| `view/WorldView.js` | `WorldView` (+ GrassField GPU instancing, MowerView, TowerView, FlyingBlocksView) |
| `view/FxSystem.js` | `FxSystem` (ParticleSystem: bụi cỏ, hạt phễu) |
| `ui/Hud.js` | `Hud` (Canvas 720x1600, match width, `place({x,y,w,h})`) |
| `dev/DevBar.js` | (bỏ, chỉ debug) |
| `main.js` | `Bootstrap` |

## B. Hợp đồng sự kiện
Xem `docs/EVENTS.md` (trùng bảng): `reset`, `state`, `block:launched`, `gauge:changed`, `gauge:full`, `sell:start`, `sell:blocks`, `sell:paid`, `sell:done`, `sell:cancel`.

## C. Thứ tự cập nhật mỗi khung
`game.tick(dt)` → `stage.update` (camera) → `world.update` (cỏ đã cắt, xe, cưa, rơ-moóc, tháp, khối bay, chevron) → `fx.update` → `hud.update` → render.
Trong `tick`: input → (Idle: chờ chạm) → `_moveMower` → `_cutGrass` → `_launchBlocks` → `_landBlocks` → `_checkSell` → `_sell`.

## D. Cấu hình và dữ liệu
- Gameplay (đổi là đổi trace): `mower.{speed,accel,turnRate,deadzone,startHeading}`, `saws.{radius,forward,startCount,lateral}`, `gauge.{max,yieldPerCell,spawnInterval,flight,poolSize}`, `sell.{blocksPerSec,coinPerBlock,payBatch}`, `progress.{target,stars}` (HUD + `collected`).
- View-only: `camera.*`, `juice.*`, `colors.*`, `models.*`, `sprites.*`.
- `level.json`: `bounds`, `start`, `field{x0,z0,cols,rows,cell}`, `sellPad`, `trolley.back`, `autopilot` (gameplay/trace); `lot`, `water`, `bridge`, `factory`, `barrels`, `plants` (chỉ view). Toàn bộ số bố cục là INF (video không có góc nhìn từ trên xuống).
- Phép tính lưu ý khi port: `Math.sin/cos/atan2/sqrt` (double); `cutDisc` duyệt hàng trước, cột sau (thứ tự `cutLog`); `Math.floor` trên số dương; trace in `toFixed(2)`.

## E. Input
`{ update(dt), dirX, dirZ, touching, consumeTouchStart(), reset(), sync() }`. Joystick nổi (OBS E20): điểm nhấn là tâm vòng, độ lệch từ đó (kẹp bán kính 6 % chiều rộng màn) là hướng; nhấn giữ không kéo thì `dirX=dirZ=0`, xe đứng. `dirZ = -Δy`. Không có nút UI chặn chạm trong luồng chính (nút Shop/Settings chỉ trang trí, chưa gắn `data-ui-button`). Ở Unity: `Feed(pressed, justPressed, pos, screenW)` để test.

## F. Trace chuẩn
`npm run test:sim` → `tools/trace_seed1.txt` (seed 1, autopilot cắt theo làn, đầy 360 rồi bán một lần; dừng ngay sau `sell:done`). Dòng: sự kiện `t<tick> <name> ...`, trạng thái mỗi 30 tick (`t<tick> <state> x z h gauge coins cut`), `end ...`. `node tools/simulate.mjs --seed 1 --saws 3` để thử 3 cưa (chưa có trace chuẩn).

## G. Phần chỉ-view cần dựng riêng ở Unity
| Đối tượng | Gợi ý |
|---|---|
| Cỏ cao (E13) 9216 cọng + cỏ sọc (E14) 4608 ô | `Graphics.DrawMeshInstanced` hoặc 1 mesh gộp + ẩn theo `cutLog`; cọng cỏ = `GrassBlade` (không normal, màu theo instance) |
| Tháp khối (E10/E10b) | 1 mesh instanced, 360 slot cố định (lưới 3x3, cao 0,2 m), hiện `count = gauge`; đỏ↔xanh theo `full` (chu kỳ 0,5 s) |
| Khối bay (FX-02), khối vào phễu (FX-04) | pool 24 + 48; parabol view-only, đích = ô tháp `slot` theo rơ-moóc |
| Bụi cỏ (FX-01), hạt phễu | ParticleSystem pool, sống 0,1 s / 0,5 s |
| Chevron E22 / E21, joystick E20, tay E21 | quad sprite phẳng trên đất + UI; PNG mũi tên trong GLB/PNG hướng XUỐNG nên xoay 180° |
| Nền: đường xám, nước, nền lúa, ô SELL (canvas, chữ dọc), cầu, nhà máy, thùng, cây | mặt phẳng + prefab; GLB không mang màu (xem README) |
| Chữ nổi `+N$` (E19), HUD E01–E07 | icon vẽ bằng code ở bản web (GAP atlas); ở Unity dùng sprite thật nếu đã tách |
| Chiếu sáng | Lambert + hemisphere + directional (không unlit, vì là 3D) |

## H. Đã port / chưa port
Chưa port. Commit nền khi dựng: `6d11343` (thư mục `Stone Grass/` chưa commit, chưa có commit riêng cho three.js bản này). Sau khi người dùng nghiệm thu và commit, ghi hash vào đây để port phần chênh lệch bằng `git diff <commit> -- src`.

## I. GAP và chưa xác minh
Xem `README.md` (mục GAP và Chưa xác minh). Tóm tắt: Win/Lose NOT_OBSERVED; cắt khi đầy NOT_OBSERVED (tạm: không thêm khối); điều kiện sao E04, giá nâng cấp, tốc độ xe, độ trượt, tỉ lệ cỏ→khối đều INF/GAP; icon HUD atlas dựng bằng code; màu mesh lấy từ video.
