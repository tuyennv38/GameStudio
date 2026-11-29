---
name: code-threejs
description: Dựng prototype three.js chạy được từ kịch bản Game Designer (gameplay_spec) và asset đã gom, theo kiến trúc logic-thuần-tách-render để sau này port sang Unity dễ (có trace xác định làm chuẩn đối chiếu). Chỉ dựng bản three.js, không bao gồm bước port. Gọi bằng /code-threejs.
argument-hint: "SPEC=<kịch bản> ASSETS=<thư mục asset> OUT=<thư mục đầu ra> NAME=<TênGame> [sửa bug | bổ sung từ ảnh tham chiếu]"
---

# code-threejs: kịch bản + asset → prototype three.js (sẵn sàng port Unity)

**Bước 0 (bắt buộc): kiểm tra công cụ.** Chạy `powershell -NoProfile -ExecutionPolicy Bypass -File .agents/skills/clone-game-orchestrator/scripts/check_env.ps1 -Skill threejs`. Thiếu thì báo người dùng, hoặc thêm `-Install` để tự cài (winget/tải tool; **không bao giờ tự cài Unity Editor**). Exit 1 = còn thiếu: không chạy tiếp cho tới khi đủ.


`<skill>` = thư mục chứa file này; `references/`, `template/`, `examples/`, `scripts/` tính từ đó. Quy tắc chung: `AGENTS.md`.
Phạm vi: chỉ dựng và kiểm bản three.js. Port sang Unity là skill riêng `threejs-to-unity` (đọc `UNITY_PORTING.md` + trace do skill này để lại); skill này chỉ bảo đảm kiến trúc để việc đó dễ.
**Đọc `references/PORTABILITY.md` trước khi viết code**: nó gom đủ quy tắc tổ chức code để export Unity dễ nhất và hợp đồng bàn giao.

## Đầu vào: lấy từ prompt, không giả định cấu trúc thư mục

| Biến | Là gì |
|---|---|
| `SPEC` | kịch bản của Game Designer (`gameplay_spec`; tuỳ chọn checklist, ảnh tham chiếu, thông số video, bảng binding) |
| `ASSETS` | thư mục asset đã gom (PNG + `MANIFEST.tsv`: cột `dest`, `element` = mã `E##` của spec; xem `references/SPEC_TO_CODE.md`) |
| `OUT` | thư mục đặt project three.js sẽ tạo |
| `NAME` | tên game PascalCase (tên thư mục asset) |

Thiếu biến nào thì hỏi một lần (kèm gợi ý), không đoán từ tên thư mục. Thiếu `SPEC` thì dừng: không tự bịa luật chơi từ video.

## Quy tắc kiến trúc (chi tiết: `references/ARCHITECTURE.md`)

1. Logic thuần (`gameplay/`, `config/`, `core/{EventBus,Rng,Coords}`): cấm `three`, DOM, `Math.random()`, đồng hồ/timer thật. `tools/check_layers.mjs` phải xanh.
2. View/UI chỉ đọc state và nghe sự kiện `<noun>:<verb>`; không sửa state gameplay. Ghi sự kiện vào `docs/EVENTS.md`.
3. Số liệu ở `level.json` + `GameConfig.js`, mỗi số gắn nhãn nguồn `OBS | INF | DATA | GAP`.
4. Xác định: ngẫu nhiên chỉ qua `rng` có seed, sort ổn định, thời gian chỉ từ `tick(dt)`.
5. Hệ trục như Unity (x phải, y lên, z tiến); chỉ `Coords.js` lật z khi vẽ.
6. Vẽ unlit, nhân vật là sprite billboard, HUD neo theo % (`place({x,y,w})`).
7. Asset-first: chỉ dùng PNG trong `ASSETS` (khai báo ở `GameConfig.sprites`); thiếu thì dựng bằng code và ghi `GAP`.
8. Input kéo thả **tương đối** (nhấn giữ không kéo thì nhóm đứng yên) + `reset()/sync()` + độ nhạy chỉnh được; không ánh xạ vị trí chạm tuyệt đối.
9. Phân loại hiệu ứng: đổi số lượng/vị trí va chạm/thắng-thua → gameplay (vào trace); thuần thẩm mỹ → view-only trong `GameConfig.juice`.
10. Sẵn sàng hiệu năng: không tạo object/texture theo từng phần tử hay từng số; mảng tạm dùng lại; mọi sort có tie-break.

## Quy trình

1. **Khởi tạo:** `scripts/init_threejs.ps1 -OutDir <OUT> -GameName <NAME> [-AssetsDir <ASSETS>]` (chép template, thay token, chép asset, `npm install`, `check_layers`; không ghi đè file đã có).
2. **Kịch bản → dữ liệu** (`references/SPEC_TO_CODE.md`): điền `GameConfig.js` + `level.json`; chỗ spec ghi `NOT_OBSERVED`/`GAP` thì ghi vào README, không tự lấp.
3. **Gameplay thuần:** `LevelModel` + `GameController` (+ model nhỏ), mỗi hệ thống một phương thức, phát sự kiện; viết `AutopilotInput`.
4. **Mô phỏng:** `npm run test:sim` (tạo `tools/trace_seed1.txt`; chạy 2 lần phải giống hệt), `npm run check:layers`; đối chiếu các mốc số liệu của spec.
5. **View + HUD** theo bảng Animation & FX của spec; **kiểm bằng trình duyệt** (`references/VERIFY.md`).
6. **Tài liệu:** điền `README.md` (luồng chơi, GAP, chưa xác minh), `docs/EVENTS.md` và `UNITY_PORTING.md` đủ các mục A–I (`references/PORTABILITY.md` §8; mục H ghi commit hiện tại để lần port sau chỉ cần `git diff`); chạy checklist §9; rồi dừng và báo cáo.
7. **Sửa/bổ sung về sau:** mỗi thay đổi gameplay → chạy lại `test:sim` (mọi level), cập nhật `UNITY_PORTING.md` mục H/G, commit sạch. Muốn đưa sang Unity thì gọi skill `threejs-to-unity` (không tự port trong skill này).

## Báo cáo (≤ 15 dòng)

- **Đã đối chiếu:** lệnh đã chạy (check_layers, test:sim), ảnh mốc đã xem.
- **Chưa xác minh:** âm thanh, hit-stop < 100 ms, cảm giác chơi, so khung hình với video, cảm ứng thật.
- Kèm: đường dẫn project, danh sách GAP, quyết định cần người dùng. Không viết "khớp" cho phần chưa so.

## Giới hạn

Không tự commit/push; không cài package ngoài `three` và `vite`. Ảnh: chỉ sheet/ảnh chụp mốc, ≤ 8 ảnh mỗi vòng. Không đọc cả `examples/`, chỉ mở đúng file cần.
