---
name: threejs-to-unity
description: Port (hoặc đồng bộ lại) một prototype three.js đã dựng bằng skill code-threejs sang project Unity: dịch logic thuần từng dòng, kiểm parity bằng trace (cả khi Unity đang tắt), dựng view/HUD/input theo mẫu đã tối ưu, kiểm qua Unity MCP. Gọi bằng /threejs-to-unity.
argument-hint: "THREEJS=<project three.js> UNITY=<project Unity> NAME=<Namespace C#> [UNITY_VERSION=<do người dùng chỉ định>] [sync (port phần chênh lệch) | port <tính năng>]"
---

# threejs-to-unity: bản three.js → bản Unity (parity có kiểm chứng)

**Bước 0 (bắt buộc): kiểm tra công cụ.** Chạy `powershell -NoProfile -ExecutionPolicy Bypass -File .agents/skills/clone-game-orchestrator/scripts/check_env.ps1 -Skill unity -UnityVersion <phiên bản người dùng chỉ định>`. Thiếu thì báo người dùng, hoặc thêm `-Install` để tự cài (winget/tải tool; **không bao giờ tự cài Unity Editor**). Exit 1 = còn thiếu: không chạy tiếp cho tới khi đủ.


`<skill>` = thư mục chứa file này; `references/`, `template/`, `scripts/`, `examples_food_run_unity/` tính từ đó. Quy tắc chung: `AGENTS.md`.
Điều kiện vào: prototype three.js đã qua `check:layers` + `test:sim` và có `UNITY_PORTING.md` (hợp đồng bàn giao A–I, xem `code-threejs/references/PORTABILITY.md` §8). Thiếu thì dừng và báo: không đoán hợp đồng.

## Đầu vào: lấy từ prompt

| Biến | Là gì |
|---|---|
| `THREEJS` | thư mục project three.js (có `src/`, `tools/trace_*.txt`, `UNITY_PORTING.md`) |
| `UNITY` | thư mục project Unity (có `Assets/`); chưa có thì cần người dùng tạo (xem §Tạo project) |
| `NAME` | namespace C# + tên thư mục `Assets/<NAME>` |
| `UNITY_VERSION` | do **người dùng** chỉ định. Không tự chọn, không tự đổi phiên bản project có sẵn, không tự cài Editor |
| chế độ | `port` lần đầu, hoặc `sync` (mặc định khi `Assets/<NAME>` đã có) |

Thiếu biến nào thì hỏi một lần (kèm gợi ý).

## Nguyên tắc

1. **Dịch, không sáng tác, theo ánh xạ chuẩn** (`references/MAPPING.md`): mỗi file JS ↔ một lớp C# cùng tên, phương thức/sự kiện/hằng số cùng tên theo quy tắc, JSON giống từng byte; ngoại lệ chỉ khai trong `UNITY_PORT_MAP.json`. Số liệu chép từ `GameConfig.js`/JSON, không đoán.
2. **Parity là cổng kiểm.** Không báo "xong" khi `L<n> PARITY OK` chưa chạy cho **mọi** level/trace.
3. **Logic thuần không `using UnityEngine`** (để chạy được offline bằng `scripts/offline_parity.mjs`).
4. **Chỉ một agent dùng Unity MCP tại một thời điểm**, và luôn truyền `unity_instance` rõ ràng (máy có thể mở nhiều project Unity; không chạm project khác).
5. Code Unity tuân thủ `.agents/rules/unity-architecture.md` (Model/Presenter thuần C#, 0 GC trong đường nóng, hủy đăng ký sự kiện); chỗ bản port cố ý khác thì ghi lý do vào README của project Unity.
6. Không tự commit/push. Không thêm package ngoài những gì cần (URP, Input System nếu dùng, MCP for Unity).

## Quy trình

### Chế độ `sync` (port phần chênh lệch), thường dùng nhất
1. Đọc `UNITY_PORTING.md` mục **H**: commit three.js đã port gần nhất `<C>`. `git -C <THREEJS> diff <C> --stat -- src tools public` rồi diff từng nhóm: `config gameplay core` trước, `view ui main.js` sau.
2. Chạy `node scripts/check_mapping.mjs --threejs <THREEJS> --unity-scripts <UNITY>/Assets/<NAME>/Scripts --unity-data <UNITY>/Assets/<NAME>/Data`: **danh sách lệch là việc phải port** (thành viên, sự kiện, hằng số, dữ liệu mới của three.js). Chép dữ liệu đổi: `public/assets/*/Data/*.json` → `Assets/<NAME>/Data/`, `tools/trace_*.txt` → `Assets/<NAME>/Tests/`. Level mới → thêm vào bảng asset (`MoreLevels`) và `ParityTest.Run(n)`.
3. Dịch phần logic đổi (`references/JS_TO_CSHARP.md`), chạy `node scripts/offline_parity.mjs ...` tới khi xanh.
4. Dịch phần view/HUD đổi (`references/VIEW_PATTERNS.md`), biên dịch trong Editor, kiểm theo `references/VERIFY.md`.
5. Cập nhật mục **H** của `UNITY_PORTING.md` (ở project three.js) và `README` của project Unity; báo cáo.

### Chế độ `port` lần đầu
1. **Tạo project** (người dùng chỉ phiên bản): `AGENTS.md` mục orchestrator có `create_unity_project.ps1`; cần URP (trùng phiên bản Editor), Input System tuỳ chọn, MCP for Unity. Người dùng mở project, chờ import, bật MCP (Stdio, cổng 6400).
2. **Đưa phần chung vào:** `scripts/init_unity_port.ps1 -UnityProject <UNITY> -Namespace <NAME> -ThreeJsProject <THREEJS>` (không ghi đè file đã có). Sau đó `refresh_unity` rồi menu `<NAME> > Setup Project`.
3. **Port logic thuần** theo bảng A của `UNITY_PORTING.md`: `Rng`, `MiniJson`, `GameConfig`, `LevelModel`, `Crowd`..., `GameController`, `GameEvents`, `AutopilotInput`, `ParityTest.Replay`. Chạy `offline_parity.mjs` đến khi `PARITY OK` mọi level.
4. **Port view + HUD + input** theo `references/VIEW_PATTERNS.md` (mesh gộp, `LiveBadge`, pool, HUD neo %, kéo thả tương đối, nút độ nhạy).
5. **Kiểm trong Editor qua MCP** (`references/VERIFY.md`): `ParityTest`, ảnh chụp các mốc, đo thời gian/rác bằng `Bootstrap.DebugStepTimed`.
6. Điền `README` của project Unity; báo cáo.

## Cổng kiểm bắt buộc trước khi báo cáo

- [ ] `node scripts/check_mapping.mjs ...` → `MAPPING OK` (lớp, phương thức, sự kiện, hằng số cấu hình cùng giá trị, JSON giống byte).
- [ ] `node scripts/offline_parity.mjs ...` → mọi level `PARITY OK`, exit 0 (chạy cả khi Unity không mở).
- [ ] Trong Editor: biên dịch sạch (`read_console` không có lỗi), `ParityTest.Run(n)` OK.
- [ ] Mốc nhìn thấy đã chụp và xem (ngân sách ≤ 8 ảnh/vòng): trạng thái đầu, đội đông, ép sát tường, nhảy, boss/thắng.
- [ ] Hiệu năng: không có khung > 8 ms trong một lượt chơi autopilot ở level lớn nhất (Editor, `DebugStepTimed`); khung "bình thường" không sinh rác.
- [ ] Không còn `Assets/Screenshots` trong git, file test-runner sinh tự động đã bị ignore.

## Báo cáo (≤ 15 dòng)

- **Đã đối chiếu:** lệnh/ảnh đã dùng, số trace khớp.
- **Chưa xác minh:** chạm/cảm ứng thật, Android, âm thanh, cảm giác chơi. Không viết "khớp" cho phần chưa so.
- Kèm: phần còn lệch, quyết định cần người dùng, commit three.js đã port (mục H).

## Giới hạn

Không tự đổi phiên bản Unity; không mở project Unity khác; không dùng `AssetDatabase.DeleteAsset` (bị chặn) và không `dynamic` trong `execute_code` (CodeDom C# 6). Không đọc cả `examples_food_run_unity/`, chỉ mở đúng file cần.
