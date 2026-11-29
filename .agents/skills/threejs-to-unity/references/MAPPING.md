# Ánh xạ chuẩn three.js ↔ Unity

Mục tiêu: bản Unity có **cùng cấu trúc, cùng tên, cùng số liệu** với bản three.js, để mở hai bên cạnh nhau là đối chiếu được và để máy kiểm được. Ngoại lệ chỉ được khai báo trong `UNITY_PORT_MAP.json` (đặt ở gốc project three.js), không để ngầm.
Kiểm bằng: `node scripts/check_mapping.mjs --threejs <project> --unity-scripts <Assets/<Name>/Scripts> --unity-data <Assets/<Name>/Data>` → `MAPPING OK` hoặc danh sách lệch.

## 1. Thư mục và file

| three.js | Unity (`Assets/<Name>/Scripts/…`) | Quy tắc |
|---|---|---|
| `src/core/` | `Core/` + `Input/` | `EventBus.js` → `GameEvents.cs`; `Rng.js` → `Rng.cs`; `Input.js` → `Input/GameInputs.cs` (PointerInput, AutopilotInput); `Coords.js` không có (Unity cùng hệ trục) |
| `src/config/GameConfig.js` | `Config/GameConfig.cs` | `static class`, hằng `const` |
| `src/config/Levels.js` + `public/assets/<Name>/Data/*.json` | `Data/*.json` (TextAsset) + bảng asset (`MoreLevels`) | JSON **giống từng byte** |
| `src/gameplay/<X>.js` | `Gameplay/<X>.cs` | cùng tên lớp, C# thuần (không `UnityEngine`) |
| `src/view/<X>View.js`, `FxSystem.js`, `WorldView.js` | `View/<X>View.cs`, … | cùng tên lớp |
| `src/view/Assets.js` / `Stage.js` / `BitmapFont.js`+`Labels.js` | `View/<Name>Assets.cs` / `StageCam.cs` / `TextKit.cs` | ngoại lệ thường gặp: khai báo trong map |
| `src/ui/Hud.js` | `UI/Hud.cs` | |
| `src/main.js` | `Bootstrap.cs` | cùng thứ tự khởi tạo và cập nhật mỗi khung |
| `src/dev/*` | bỏ qua | `ignoreClasses` |
| `public/assets/<Name>/Art/**` | `Assets/<Name>/Art/**` | PNG giống từng byte (`check_asset_parity.mjs`) |
| `tools/trace_*.txt` | `Tests/trace_*.txt` | `offline_parity.mjs` / `ParityTest` |

## 2. Lớp và thành viên

| JS | C# | Ví dụ |
|---|---|---|
| `class Foo` | `class Foo` | `Crowd` → `Crowd` |
| phương thức `bar()` / `_bar()` | `Bar()` (bỏ `_`, viết hoa chữ đầu; riêng tư vẫn riêng tư) | `_checkGaps` → `CheckGaps`, `tick` → `Tick` |
| getter `get baz()` | thuộc tính `Baz` | `clampX` → `ClampX`, `count` → `Count` |
| trường `this.fooBar` | trường/thuộc tính `FooBar` | `this.levelIndex` → `LevelIndex` |
| tham số mặc định `f(a, b = 1)` | tham số tuỳ chọn `F(a, b = 1)` | `add(n, {burst})` → `Add(n, burst = true)` |
| `bus.emit('a:b', {...})` | `Events.EmitAB(args)` + `event ... AB` | `gate:applied` → `EmitGateApplied` |
| `bus.on('a:b', f)` | `ev.AB += f` | |
| `level.json` trường `fooBar` | trường/thuộc tính `FooBar` đọc bằng `MiniJson` | `roadHalfWidth` → `RoadHalfWidth` |
| sprite key `'Characters/x.png'` | cùng đường dẫn trong bảng asset | |

Phần JS-only (`EventBus.on/emit`, helper chỉ dùng trong JS) khai báo `ignoreMethods`; phần thay đổi tên có chủ ý khai báo `methods` / `classes`.

## 3. Cấu hình

`GameConfig.js` lồng nhau → `GameConfig.cs` phẳng. Tên mặc định: `Pascal(key)` hoặc `Pascal(section) + Pascal(key)`:

| JS | C# |
|---|---|
| `run.speed` | `RunSpeed` |
| `crowd.unitSizeMax` | `UnitSizeMax` (phần `crowd.` có thể bỏ) |
| `saw.tick` | `SawTick` |
| `juice.ripple` | `JuiceRipple` |

Khác quy tắc (ví dụ `camera.fov` → `CamFov`, `input.defaultIndex` → `SensDefaultIndex`) thì ghi vào `config` của map. **Giá trị phải bằng nhau**: script so số, lệch thì báo. Mảng, chuỗi, màu, sprite, `design.*` (tham chiếu bố cục HUD) không bắt buộc: khai `ignoreConfig`.

## 4. Quy ước thay thế (khác biệt có chủ ý, đã chấp nhận)

| three.js | Unity |
|---|---|
| `EventBus` (chuỗi tên) | `GameEvents` (event có kiểu) |
| `InstancedMesh` đám đông | một mesh động sắp xếp xa→gần |
| canvas 2D / DOM HUD | uGUI `ScreenSpaceCamera` + `Painter` |
| localStorage | PlayerPrefs |
| three.js `Sprite` | `SpriteRenderer` + `Billboard` hoặc quad trong mesh gộp |
| `setHSL/setRGB` tuyến tính | mã hoá sRGB (project Gamma) |

## 5. Quy trình dùng bản ánh xạ

1. Tạo/cập nhật `UNITY_PORT_MAP.json` ở project three.js (chỉ các ngoại lệ).
2. Chạy `check_mapping.mjs`. **Danh sách lệch chính là việc phải port** (thành viên/sự kiện/hằng số/dữ liệu mới bên three.js). Port xong chạy lại tới `MAPPING OK`.
3. Chạy `offline_parity.mjs` (hành vi) rồi kiểm view/ảnh. Ánh xạ đúng chưa đủ: cần cả parity.
4. Mỗi lần three.js thêm tính năng: thêm vào ánh xạ nếu tên khác quy tắc, rồi `sync`.

## 6. Script kiểm chưa phủ

Kiểm tên, giá trị cấu hình và dữ liệu; **không** kiểm nội dung hàm (đó là việc của parity), view/HUD (kiểm bằng ảnh/đo), và các lớp view chỉ kiểm sự tồn tại của lớp, không kiểm phương thức. Hàm JS nằm ngoài lớp (hàm module) không bị kiểm.
