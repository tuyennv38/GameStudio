# unity_port_from_threejs (chuẩn bị, chưa phải skill)

Tài liệu và công cụ để port một prototype đã dựng bằng skill `threejs_unity_ready` sang Unity. **Để dành cho sau**: thư mục này chưa có `SKILL.md` nên chưa hiện trong `/`. Khi cần, thêm `SKILL.md` (và một file lối vào trong `.claude/skills/`) rồi dùng.

- `references/UNITY_PORT.md`: quy trình port, bẫy đã gặp, kiểm bằng MCP.
- `template/`: C# dùng chung (Rng, MiniJson, Mats/shader, Painter, TextKit, StageCam, FPS, Editor setup, ParityTest, Bootstrap).
- `scripts/init_unity_port.ps1`: đưa `template/` vào project Unity (`-UnityProject`, `-Namespace`, `-ThreeJsProject`).
- `examples_food_run_unity/`: bản port Food Run hoàn chỉnh (chỉ mã nguồn).

Điều kiện đầu vào: prototype three.js đã qua `check:layers` và `test:sim` (có `trace_seed1.txt`), project Unity do người dùng tạo/mở và bật MCP.
