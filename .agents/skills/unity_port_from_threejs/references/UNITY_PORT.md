# Port từ three.js sang Unity (chi tiết tạo project, template, kiểm Editor)

> Lối vào là `SKILL.md`. Dịch logic: `JS_TO_CSHARP.md`. View/HUD/input mẫu tối ưu: `VIEW_PATTERNS.md`. Kiểm: `VERIFY.md` (có parity offline). Tài liệu này giữ phần tạo project, chép template và bẫy Food Run ban đầu.

Điều kiện vào: bản three.js đã qua `check_layers` + `test:sim`, người dùng đã chỉ định phiên bản Unity (không tự chọn).

## 1. Tạo project và nối MCP

1. Tạo project (URP + Input System + MCP for Unity). Phiên bản package phải có dạng `tên=phiên_bản`; URP trùng phiên bản Editor (Unity 6000.3 → `17.3.0`, đọc từ `Editor\Data\Resources\PackageManager\BuiltInPackages\com.unity.render-pipelines.universal\package.json`), Input System lấy từ registry (`https://packages.unity.com/com.unity.inputsystem`):

   ```powershell
   & ".agents/skills/unity-gameplay-dev/scripts/create_unity_project.ps1" -UnityVersion "<phiên bản>" -W "<W>" -ProjectName "<GameName>" -Packages "com.unity.render-pipelines.universal=<ver>","com.unity.inputsystem=<ver>"
   ```

   Gọi trong chính phiên PowerShell (không qua `powershell -File`: mảng bị gộp thành một chuỗi).
2. Người dùng mở project, chờ import, bật MCP for Unity (Start, **Stdio**, cổng 6400). Chưa thấy instance thì chờ, không tự bật.
3. Nối: `set_active_instance` (cổng 6400). Project dùng Input Manager cũ: `PointerInput` đã có nhánh `ENABLE_INPUT_SYSTEM`.

## 2. Đưa phần chung vào project

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".agents/skills/unity_port_from_threejs/scripts/init_unity_port.ps1" -UnityProject "<đường dẫn project>" -Namespace "<GameName>" -ThreeJsProject "<W>/06_threejs"
```

Chép Core, Config, Gameplay (skeleton), Input, View (Mats, Painter, TextKit, StageCam, GameAssets), UI (FpsCounter), Editor (ProjectSetup), Shaders, Tests (ParityTest skeleton), Bootstrap, cùng Art, `Data/level.json`, `trace_seed1.txt`. Không ghi đè file đã có.

Sau khi chép: `refresh_unity` (compile), rồi chạy menu `<GameName> > Setup Project` hoặc `<GameName>.EditorTools.ProjectSetup.Setup()` qua `execute_code`. Setup: Color Space = Gamma, portrait, URP asset, shader luôn được đưa vào build, import rule cho Art (Sprite, PPU 100, bilinear, readable, pivot đáy cho `Characters/`), bảng `GameAssets`, scene `M01.unity` có `Bootstrap`.

## 3. Port logic (giữ y nguyên)

Mở song song file JS và file C# tương ứng (xem bảng ở `ARCHITECTURE.md` §2), dịch từng dòng:

- `double` cho mọi giá trị gameplay; `Math.Floor(x + 0.5)` thay `Math.round`.
- Sort ổn định: `OrderBy(...).ThenBy(...)`; JS `sort((a,b)=>b.x-a.x)` → `OrderByDescending(x)`.
- Số ngẫu nhiên: `Rng.Next()` theo đúng thứ tự gọi của JS (kể cả khi điều kiện làm bỏ qua lời gọi).
- Cùng thứ tự `Emit` như `bus.emit`. Cờ như `_sawAcc` giữ qua `Reset()` nếu JS không reset nó.
- Dữ liệu: `MiniJson` (double), không `JsonUtility`.
- Điền `GameEvents`, `AutopilotInput` (đọc state công khai, giống bản JS) và `ParityTest.Replay` (cùng dòng trace).

Chạy `ParityTest.Run()` (qua `execute_code`) cho tới khi `PARITY OK`.

## 4. Port view và UI

- Camera: `StageCam` (FOV 60, follow lag, dolly). Sprite: `SpriteRenderer` + `Billboard`; vật dẹt: `MeshKit.Quad` xoay `MeshKit.Flat`. Vật liệu: `Mats.Make` (shader `UnlitFog`, có sương mù).
- Texture sinh bằng code: `Painter` (polygon, gradient, round-rect, mask) giống các canvas của bản JS.
- Chữ: `BitmapFont`/`Labels` (cùng quy tắc ghép). HUD: Canvas `ScreenSpaceCamera`, `CanvasScaler` 720×1600 match width; vị trí `x%`, `y%`, `w%` như `place()`. Lấy kích thước canvas từ `camera.pixelWidth/Height`, không dùng `Canvas.rect` (cũ khi bước tay).
- Quay: cưa quay ngược chiều kim đồng hồ nhìn từ camera = quay âm quanh trục Y trong Unity. Roll/yaw đổi dấu khi chuyển từ hệ phải (three) sang hệ trái (Unity) với trục Y.
- Mọi thứ cập nhật theo thứ tự của `main.js` trong `Bootstrap.StepFrame`.

## 5. Kiểm trong Editor qua MCP

- Editor giảm tốc khung hình khi cửa sổ không được focus, nên dùng `Bootstrap.DebugFastForwardTo/RunUntil/RunFor/Settle` (bước cố định 60 Hz cho cả mô phỏng và view) rồi mới chụp: `manage_camera screenshot include_image`.
- Chỉnh Game view thành 720×1600 bằng `execute_code` (thêm `GameViewSize` cố định qua reflection) để ảnh chụp dọc.
- Đặt lại `Autoplay=false`, `Seed=-1` và lưu scene trước khi bàn giao; xoá `Assets/Screenshots` do công cụ chụp tạo ra.
- `execute_code` dùng CodeDom (C# 6): tránh `Object` mơ hồ (`UnityEngine.Object.FindObjectOfType`), không dùng `AssetDatabase.DeleteAsset` (bị chặn).

## 6. Bẫy đã gặp (Food Run)

| Vấn đề | Cách xử lý |
|---|---|
| Ảnh chụp thiếu HUD | HUD dùng `ScreenSpaceCamera` (ảnh chụp bằng camera không có Overlay) |
| Bố cục HUD lệch sau khi bước tay | đọc kích thước từ camera, không từ `Canvas.rect` |
| Sprite mờ đã ẩn vẫn hiện | alpha rơi vào số rất nhỏ; ép `enabled=false` khi `fade==0` |
| Màu lệch nhẹ | Gamma color space; `setHSL/setRGB` của three.js là tuyến tính → mã hoá sRGB |
| `JsonUtility` làm lệch parity | `MiniJson` giữ double |
| Trace lệch `-0.00` | định dạng như `toFixed(2)` (giữ dấu âm cho số âm rất nhỏ) |
| Editor chậm khi không focus | `Debug*` bước cố định thay vì chờ khung hình |
| `refresh_unity` chạy trước khi file mới được nhận | gọi lại với `scope: all`, `mode: force` |

Ví dụ hoàn chỉnh: `examples_food_run_unity/` (Scripts, Shaders, Tests, README).

## 7. Xem màn chơi ngay trong Edit Mode (không cần Play)

- `Bootstrap` có `[ExecuteAlways]`: ở Edit Mode nó dựng thế giới + HUD + FPS (đánh dấu `HideFlags.DontSave`, không ghi vào scene), nên Scene/Game view thấy màn chơi. Vào Play thì dựng lại; thoát Play thì `PreviewHook` (Editor) dựng lại bản xem trước. Menu `<Game> > Rebuild Preview` dựng lại bằng tay.
- Quy tắc để chạy được cả Edit Mode: dùng `Dispose.Kill(obj)` thay `Object.Destroy`; `Billboard` có `[ExecuteAlways]`; không chạy mô phỏng trong `Update` khi `!Application.isPlaying`.
- Khi vào Play Mode lần đầu sau khi sửa script, Unity báo vài dòng `Assertion failed on expression: 'go.IsActive()'` lúc nạp lại domain (không ảnh hưởng chơi; chưa tìm ra nguồn).
- Nếu "không thấy gì trong scene M01": scene chỉ chứa Camera + object `FoodRun` (Bootstrap), mọi thứ khác do code dựng. Cần `Assets` (bảng asset) đã gán và đã chạy menu `Setup Project`.
