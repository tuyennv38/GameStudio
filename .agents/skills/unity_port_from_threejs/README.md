# unity_port_from_threejs

Skill: port (hoặc đồng bộ lại) một prototype three.js đã dựng bằng `threejs_unity_ready` sang Unity. Gọi bằng `/unity_port_from_threejs`; quy trình đầy đủ ở `SKILL.md`.

- `SKILL.md`: đầu vào, quy trình (`sync` / `port` lần đầu), cổng kiểm, báo cáo.
- `references/JS_TO_CSHARP.md`: dịch logic thuần từng dòng (bảng tương đương, bẫy parity).
- `references/VIEW_PATTERNS.md`: view/HUD/input mẫu đã tối ưu (mesh gộp, LiveBadge, pool, hit-test nút, kéo thả tương đối).
- `references/VERIFY.md`: parity offline bằng .NET, kiểm qua Unity MCP, đo hiệu năng.
- `references/UNITY_PORT.md`: chi tiết tạo project, chép template, kiểm Editor, bẫy Food Run (tham khảo).
- `references/MAPPING.md`: **ánh xạ chuẩn** three.js ↔ Unity (thư mục, tên lớp/phương thức/sự kiện/hằng số, dữ liệu) và cách khai ngoại lệ.
- `scripts/check_mapping.mjs`: kiểm Unity có theo ánh xạ chuẩn không (lệch = việc phải port).
- `scripts/offline_parity.mjs`: so bản C# với trace three.js **không cần mở Unity** (cần .NET SDK).
- `scripts/init_unity_port.ps1`: đưa `template/` vào project Unity (`-UnityProject`, `-Namespace`, `-ThreeJsProject`).
- `template/`: C# dùng chung (Rng, MiniJson, Mats/shader, Painter, TextKit + LiveBadge, StageCam, PointerInput kéo thả tương đối, FPS, Editor setup, ParityTest, Bootstrap).
- `examples_food_run_unity/`: bản port Food Run hoàn chỉnh, đã đồng bộ (2 level, đội lấp làn, nút độ nhạy, tối ưu).

Điều kiện vào: prototype three.js đã qua `check:layers` + `test:sim` (có trace) và `UNITY_PORTING.md` đủ mục A–I (xem `threejs_unity_ready/references/PORTABILITY.md`). Project Unity do người dùng chỉ định phiên bản/tạo/mở và bật MCP.
