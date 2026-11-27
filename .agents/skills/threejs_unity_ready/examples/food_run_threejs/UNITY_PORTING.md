# Hướng dẫn chuyển sang Unity (6000.3.26f1, URP)

Nguyên tắc tổ chức: **luật chơi tách khỏi render**. `src/gameplay/` không import three.js và chạy được bằng Node
(`npm run test:sim`). Tầng `view/` và `ui/` chỉ lắng nghe sự kiện từ `GameController` qua `EventBus`.
Khi port, giữ nguyên ranh giới này.

## 1. Quy ước chung

| three.js (hiện tại) | Unity |
|---|---|
| Không gian gameplay: x phải, y lên, **z tiến** (`core/Coords.js` lật z khi vẽ) | Trùng hệ trục Unity, **không cần chuyển đổi** |
| 1 đơn vị = 1 mét | 1 Unity unit |
| `bus.on/emit` (`EventBus`) | C# `event Action<T>` hoặc `UnityEvent` |
| `tick(dt)` mỗi frame, dt kẹp 0.05 | `Update()` với `Time.deltaTime` (kẹp 0.05) |
| Màu/vật liệu `MeshBasicMaterial` (unlit) | Shader `Universal Render Pipeline/Unlit` (hoặc `Sprites/Default`) |
| `Sprite` luôn quay mặt camera | `SpriteRenderer` + script `Billboard` (LookAt camera) |
| Camera FOV dọc 60 cố định | `Camera.fieldOfView = 60`, `Camera.orthographic = false` |

## 2. Bảng ánh xạ file → Unity

| three.js | Unity | Ghi chú |
|---|---|---|
| `config/GameConfig.js` | `GameConfig : ScriptableObject` (`Assets/FoodRun/Data/`) | Mọi số liệu giữ nguyên tên trường |
| `public/assets/FoodRun/Data/level_m01.json` | `LevelData : ScriptableObject` hoặc `TextAsset` + `JsonUtility` | Cấu trúc JSON ánh xạ 1-1 sang class `[Serializable]` |
| `core/Input.js` `PointerInput` | `IGameInput` + `PointerInput` (Input System: `Pointer.current`) | `normX` ∈ [0,1], `consumeTouchStart()` |
| `core/Input.js` `AutopilotInput` | `AutopilotInput` trong Editor/PlayMode test | Chỉ đọc state công khai |
| `gameplay/Crowd.js` | `CrowdModel` (C# thuần) | Công thức vân hoa (phyllotaxis) giữ nguyên |
| `gameplay/LevelModel.js` | `LevelRuntime` (C# thuần) | `heightAt(z)` cho cầu thang |
| `gameplay/GameController.js` | `GameController : MonoBehaviour` | State machine: Idle→Running↔Fighting→Finished→Win/Lose; sự kiện liệt kê ở mục 4 |
| `view/CrowdView.js` | `CrowdView : MonoBehaviour` + pool `SpriteRenderer` | Fade spawn 0.28 s, squash 0.6 s (FX-10) |
| `view/BossView.js` | `BossView` + Animator/tween squash | Trạng thái mặt: smile/angry/panic/dead |
| `view/WorldView.js` | Prefab `World` (Quad/Cube + Unlit) + prefab `GateRow`, `Saw` | Đường, cổng, gai, vạch đích, cầu thang đều tạo bằng primitive/texture sinh (GAP trong BUILD_SPEC) |
| `view/FxSystem.js` | `ParticleSystem` (bụi qua cổng, 40 mảnh vỡ boss) | Mảnh vỡ: Texture Sheet 2 sprite, burst 40, gravity |
| `view/BitmapFont.js`, `view/Labels.js` | `BitmapText` (ghép SpriteRenderer con) hoặc bake sang TMP SDF font | Quy tắc ghép chữ ở mục 5 |
| `view/Stage.js` | `CameraFollow` (hoặc Cinemachine) | Follow trễ 0.25 s, dolly lên ở FX-11 |
| `ui/Hud.js` | Canvas (Screen Space Overlay, `CanvasScaler` Scale With Screen Size 720×1600, Match = Width) | Anchor theo bảng BUILD_SPEC §1c; hàm `place()` đã ghi sẵn x,y,w theo % |
| `tools/simulate.mjs` | Unit test (Test Framework, EditMode) chạy `GameController` | Kết quả mong đợi: thắng với autopilot |

## 3. Asset

- Copy `public/assets/FoodRun/Art/*` vào `Assets/FoodRun/Art/` (giữ tên thư mục). `MANIFEST.tsv` ghi id catalog gốc.
- Import settings (BUILD_SPEC §4.1): Sprite (2D and UI), Single, PPU 100, Alpha Is Transparency, Filter Bilinear;
  nhân vật pivot Bottom Center, còn lại Center; Mip Maps bật cho sprite thế giới.
- Font glyph (`Art/Font/f1_*.png`): không có file metrics. Quy tắc ghép (đã dùng ở `BitmapFont.js`):
  chiều cao chữ hoa ≈ 90 px, baseline = đáy glyph, khoảng cách 6% chiều cao, dấu cách 35%, `+` căn giữa chiều cao,
  viền = các bản sao glyph tô màu viền dịch 16 hướng.
- Sprite nào cần tô màu (vòng tròn → nhãn số, bánh răng, ô overlay): `SpriteRenderer.color`/`Image.color`, không cần texture mới.

## 4. Hợp đồng sự kiện (giữ nguyên tên khi port)

`reset`, `state {state}`, `count {count}`, `gate:applied {gate, side, op, value, before, after, ids}`,
`unit:killed {id, cause: saw|boss|fall}`, `pad:bounce`, `crowd:squash`, `crowd:wiped`, `boss:state {smile|angry|panic|dead}`, `boss:count {count,max}`,
`level:loaded {index, level}` (đổi level; view dựng lại), `win:finish`, `barrier:break {index,label,cost}`, `barrier:blocked`, `win:fries`, `win:coin {coins}`, `result:win {coins, gauge}`, `result:lose`.

## 4b. Bệ nhảy và đoạn đường đứt

`GameController._checkGaps()`: đơn vị có (x,z) trong hình chữ nhật của bệ thì lấy `air = {takeZ}`, độ cao = parabol `4·h·t·(1-t)` với `t = (z - takeZ) / jumpLength`
(`LevelModel.jumpOffset`); đơn vị có độ cao > 0.35 bỏ qua va chạm cưa (`_isAirborne`); đơn vị trên mặt đất đi vào đoạn đứt thì chết (cause `fall`). Unity: `JumpPad`/`Gap` component + tính độ cao trong `CrowdView`, không dùng Rigidbody.

Hiệu ứng nở: `Crowd.add` sinh đơn vị mới tại tâm nhóm với `delay` ngẫu nhiên (0–0.14 s) rồi trượt ra slot với tốc độ `bloomRate` trong `bloomTime`;
view thêm pop-scale 0.35→1 trong 0.28 s.

## 4c. Đường cầu vồng + tấm chắn

`GameController._tickFinished`: sau vạch đích nhóm chạy trên `runway`; chạm tấm chắn thì trừ `hp` đơn vị và phát `barrier:break` (view tách tấm làm hai nửa, xoay ra ngoài, rơi, mờ dần; Unity: 2 child + tween/Rigidbody giả).
Không đủ đơn vị thì `barrier:blocked`, nhóm bị dùng hết; vẫn thắng. Lưỡi cưa xoay: `transform.Rotate(0, -spin*dt, 0)` trong Unity (trục Y, ngược chiều kim đồng hồ nhìn từ trên xuống, chú ý Unity quay thuận chiều kim đồng hồ khi giá trị dương).

## 5. Cạm bẫy khi port

- three.js `Sprite` có pivot mặc định giữa; code đặt `center(0.5, 0)` cho nhân vật (Bottom Center ở Unity).
- Thứ tự vẽ: sprite trong suốt `depthWrite=false`; badge đếm có `depthTest=false`, `renderOrder=10`.
  Unity: Sorting Layer/Order in Layer cho badge, đừng dựa vào depth.
- Hệ trục: three.js phải dùng `z → -z` (đã gói ở `Coords.js`); trong Unity bỏ hàm này và dùng trực tiếp.
- Cưa va chạm bằng khoảng cách trong mặt phẳng xz theo nhịp 0.125 s, mỗi nhịp giết tối đa `max(2, ceil(0.22·N))`
  (`GameConfig.saw`), không dùng physics engine; trong Unity cũng nên dùng phép tính thuần, không Rigidbody/Collider.
- Thứ tự cập nhật mỗi frame: `game.tick` → camera → world → crowd → boss → fx → render.
- Sương mù (fog) + nền gradient: Unity dùng Fog trong Lighting + quad nền hoặc Skybox Gradient.

## 6. Đề xuất thứ tự port

1. Tạo project Unity 6000.3.26f1 (URP), import PNG theo §3.
2. Port `gameplay/` sang C# thuần + unit test dựa trên `simulate.mjs` (đếm: 1→13→43→86→…→thắng).
3. Dựng prefab view (Crowd, Boss, Gate, Saw, World) và nối sự kiện.
4. Dựng Canvas HUD theo anchor; kiểm 3 aspect 9:20, 9:16, 9:21.
5. Ghi hình theo pha và so với video (quy trình FrameRecorder / make_phase_sheets của GameStudio).

## Nhiều level và đám đông lớn (đã port sang Unity)

- `GameController` có `levels[]`, `loadLevel(i)`, `nextLevel()` (vòng lại level đầu); `LevelModel.maxCount` (trần), `boss.perTick` theo level. Dữ liệu: `level_m01.json`, `level_m02.json`; danh sách ở `config/Levels.js`.
- Bản three.js vẽ đám đông bằng `InstancedMesh` + thuộc tính alpha theo từng instance. Bản Unity: một mesh động gồm các quad billboard, sắp xếp xa→gần mỗi khung, alpha ở vertex color, "wash trắng" của đơn vị mới ở uv2.x (shader `FoodRun/UnlitFog`).
- Chuẩn đối chiếu: `trace_seed1.txt` (Level 1, không đổi) và `trace_m02_seed1.txt`.

## Bản Unity đã đồng bộ

Bản Unity (`05_unity_playable/FoodRun`) đã port: spawn (đẩy nhanh, vệt sáng theo đội hình), `followSmooth 0,087`, nhảy cả nhóm cùng cung, lưới hình khối (`rowDz/depthStretch/packing`), nhiều level + `maxCount` + `boss.perTick`, đám đông bằng mesh gộp, nút NEXT LEVEL. ParityTest L1 (86 dòng) và L2 (108 dòng) đều khớp trace three.js.


### Cập nhật jump + hình khối (đã port sang Unity)
- `GameController._checkGaps`: trạng thái theo từng khe (`air/done/missed`), cả nhóm cất cánh/hạ cánh một lúc; `CrowdView` không còn làm mượt độ cao từng đơn vị.
- `Crowd`: lưới tạo từ config (`rowDz`, `depthStretch`, `packing`); `unitSizeMin 0.12`. Trace L1/L2 đã tạo lại; bản Unity đã port cùng thay đổi và khớp trace.

## Hợp đồng bàn giao (A–I, cho skill `unity_port_from_threejs`)

### A. Bảng file → thành phần Unity
Xem bảng §2 phía trên. Lớp C# đích trùng tên file: `Crowd`, `LevelModel`, `GameController`, `GameEvents`, `Rng`, `PointerInput/AutopilotInput`, `CrowdView`, `BossView`, `WorldView`, `FxSystem`, `Hud`, `Bootstrap`.

### B. Hợp đồng sự kiện
Xem `docs/EVENTS.md` / §4. Thêm `level:loaded {index, level}` (view dựng lại).

### C. Thứ tự cập nhật mỗi khung
`game.tick` → camera → world → crowd → boss → fx → hud.

### D. Cấu hình và dữ liệu
Gameplay: `run.*`, `crowd.*` (`unitSize*`, `packing`, `rowDz`, `depthStretch`, `wallMargin`, `wallSpread`, `bloom*`, `push*`), `saw`, `fight`, `win`. Level: `maxCount`, `unitSize{floor,hold}`, `boss.perTick`, `gaps[]`, `runway`. View-only: `crowd.spawnFade`, `juice.*`.

### E. Input
`{ update, normX, consumeTouchStart, reset, sync }`; kéo thả tương đối; độ nhạy 0,5–3 bước 0,1 (`GameConfig.input`), hai nút góc trên chặn chạm (`data-ui-button` ↔ `IsOverButton`).

### F. Trace chuẩn
`npm run test:sim` → `tools/trace_seed1.txt` (level 1), `npm run test:sim2` → `tools/trace_m02_seed1.txt` (level 2); seed 1; dòng: sự kiện + `t<tick> <state> z= x= n=` mỗi 30 tick + `end`.

### G. Phần chỉ-view cần dựng riêng ở Unity
Đám đông = một mesh động sắp xếp xa→gần (alpha theo đỉnh, "wash trắng" qua kênh phụ chỉ cho vật liệu đám đông); nhãn số = `LiveBadge` (không tạo texture mới cho mỗi số); FX pool; HUD cache chữ; bóng/nhãn bám trọng tâm khối.

### H. Đã port / chưa port
Commit three.js đã port gần nhất: `ad619fd` (cây làm việc sạch lúc port, 2026-11-27). Unity: đã đối chiếu trên cây làm việc sau commit `2a9a6a2`; phần đường nhảy bám dốc (ramp + parabol tiếp tuyến theo z từng đơn vị, bỏ `jump.lag`, `GetJumpState` có `Slope`, mesh dốc/viền/mặt đứng, co giãn theo độ dốc, bóng từng đơn vị gộp một mesh), `level_m01/02/03.json` và 3 trace `--fixed` chưa được commit ở repo Unity. Phần sau `ad619fd` (nếu có): dùng `git diff ad619fd -- src tools public`.
Đã port trong đợt này: `Crowd` (kích thước theo tiến độ, bột nhào ép tường, neo đầu, `_assign`, lỗ + gom cục bộ), `LevelModel.vary/cameraScale`, độ khó ngẫu nhiên + chế độ dễ (`Losses/Easy`, `level:varied`), `boss:hit`, `unit:killed.src`, bọt (`FxSystem.Foam/Pop`), ghost theo nguyên nhân chết, bóng từng đơn vị, camera theo `cameraScale`, level 3 (`MoreLevels`, `ParityTest.Run(3)`). Trace parity: `--fixed` (`GameConfig.DifficultyRandomize=false` trong `ParityTest.Replay`).
Khác biệt có chủ ý: `Crowd` giữ nguyên thứ tự phép tính của JS nhưng dùng sắp xếp trộn ổn định có so sánh nội tuyến, chọn n phần tử nhỏ nhất bằng quickselect (cùng tập với "sort rồi lấy n đầu"), và dựng thứ tự `_order/_rank` khi cần (`EnsureOrder`) để giảm chi phí bố cục lại; tint đơn vị mới dùng bình phương/căn bậc hai thay cho giải mã sRGB (project Gamma); `ParityTest` in số bằng `toFixed(2)` chính xác (BigInteger) vì "F2" của Mono làm tròn khác ở x.xx5.

### I. GAP và chưa xác minh
Xem README. Chưa xác minh: âm thanh, hit-stop, cảm giác chơi, chạm thật trên thiết bị.
