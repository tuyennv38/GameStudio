# Tổ chức code three.js để export sang Unity dễ nhất

Mục tiêu: bản Unity là **bản dịch gần từng dòng** của bản three.js, và kiểm được bằng máy (trace), không bằng mắt.
Đây là bản tổng hợp từ Food Run (3 vòng sửa lớn, 2 level, bản Unity đồng bộ lại 3 lần). Ví dụ đầy đủ: `examples/food_run_threejs/`.

## 1. Năm nguyên tắc

1. **Một file JS ↔ một lớp C#.** Tên và trách nhiệm giữ nguyên (`Crowd.js` → `Crowd.cs`). Người port mở hai file cạnh nhau và dịch.
2. **Logic thuần tách khỏi vẽ.** `gameplay/`, `config/`, `core/{EventBus,Rng,Coords}` không biết three.js, DOM, giờ thật, `Math.random`. Chúng thành C# không `using UnityEngine`, và chạy được ngoài Unity (xem skill `unity_port_from_threejs`: `offline_parity.mjs`).
3. **Dữ liệu ở ngoài code.** Số liệu level ở JSON, hằng số ở `GameConfig.js` (mỗi số có nhãn `OBS|INF|DATA|GAP`). Port chỉ chép số, không đoán.
4. **Xác định tuyệt đối.** Cùng seed + cùng input = cùng trace, từng dòng. Đó là hợp đồng đối chiếu.
5. **View chỉ đọc.** View/UI đọc state và nghe sự kiện; không bao giờ sửa state gameplay.

## 2. Cấu trúc thư mục chuẩn

```text
src/core/      EventBus, Coords, Rng, Input          không biết game
src/config/    GameConfig.js, Levels.js              dữ liệu thuần
src/gameplay/  LevelModel, GameController, models    luật chơi thuần  → C# thuần
src/view/      Assets, BitmapFont, Labels, Stage, *View, FxSystem   three.js, chỉ đọc
src/ui/        Hud                                    DOM, chỉ đọc + gọi API công khai của controller
src/main.js    nối dây, thứ tự cập nhật mỗi khung    → Bootstrap
tools/         simulate.mjs, check_layers.mjs, trace_*.txt
docs/EVENTS.md hợp đồng sự kiện;  UNITY_PORTING.md  hợp đồng bàn giao (mục 8)
```

Phụ thuộc chỉ đi xuống: `view/ui → gameplay → core/config`. `check_layers.mjs` phải xanh.

## 3. Làm / Không làm

| Làm | Không làm | Vì sao (Unity) |
|---|---|---|
| `double`-style số học, công thức viết thẳng | `Math.hypot` thay cho `sqrt(x*x+z*z)` ở chỗ ảnh hưởng trace | kết quả lệch bit cuối giữa JS và C# |
| Sắp xếp có tie-break rõ (`a.key-b.key \|\| a.order-b.order`) | dựa vào `Array.sort` ổn định ngầm | `List.Sort` của C# không ổn định; port dùng khoá phụ để giống |
| Vòng `for` thường trong đường nóng | chuỗi `filter/map/reduce` tạo mảng trong mỗi tick | bản C# dịch thẳng, không LINQ, không rác |
| `Set`/`Map` dùng lại, mảng tạm dùng lại | tạo `{}`/`[]` mới mỗi khung | pool + scratch list trong Unity |
| Gọi `rng()` đúng thứ tự cố định (kể cả khi nhánh bỏ qua) | `Math.random()` ở bất cứ đâu | `Rng` mulberry32 có seed |
| Sửa mảng tại chỗ có kiểm soát, ghi rõ ở comment | vừa duyệt vừa xoá | `InvalidOperationException` ở C# |
| Mọi mốc thời gian là biến trong state, cập nhật từ `tick(dt)` | `setTimeout`, `performance.now` trong gameplay | không có tương đương xác định |
| Định dạng số trace bằng `toFixed(2)` | in số thô | C# phải in cùng chuỗi (kể cả `-0.00`) |
| Sự kiện `<danh từ>:<động từ>` + payload phẳng | truyền object three.js qua sự kiện | `event Action<...>` có kiểu |

## 4. Hợp đồng chi tiết

### Controller
`constructor({config, level, levels, bus, input, rng})`, `tick(dt)` (dt kẹp 0.05), `reset()/restart()`, `loadLevel(i)/nextLevel()`, `state`. Mỗi hệ thống gameplay là một phương thức (`_checkGates`, `_checkGaps`, `_checkSaws`...). Thứ tự phát sự kiện là một phần hành vi.

### Input (đã chốt sau lỗi "nhấn giữa là đội nhảy tới")
`{ update(dt), normX ∈ [0,1], consumeTouchStart(), reset(), sync(n) }`.
- **Kéo thả tương đối**: nơi chạm xuống không quan trọng, chỉ độ dịch đổi `normX` (`normX += Δx × độ_nhạy`). Nhấn giữ không kéo thì nhóm đứng yên.
- `sync(n)`: controller ghi ngược vị trí đạt được (đã kẹp) để không có vùng chết ở mép đường.
- `reset()`: gọi khi chạy lại/đổi level (ngón tay "ở giữa").
- Độ nhạy là hệ số nhân, các mức nằm trong config; HUD có hai nút góc trên chỉnh mức. Lưu lựa chọn (localStorage ↔ PlayerPrefs).
- Tách logic kéo khỏi thiết bị: ở Unity là `Feed(pressed, justPressed, pos, screenWidth)` để kiểm bằng cách đưa vị trí vào.

### Dữ liệu level
JSON có `_comment` nhãn nguồn; trường theo level (`maxCount`, `unitSize{floor,hold}`, `boss.perTick`) nằm trong JSON, không nằm trong code. `LevelModel` giữ state chạy (cờ `done`, `state` của khe/bệ) và tạo lại trong `reset()`; **không sửa JSON gốc**.

### Thứ tự cập nhật mỗi khung (`main.js` ↔ `Bootstrap.StepFrame`)
`game.tick` → camera → world → crowd → boss → fx → hud. Ghi vào `UNITY_PORTING.md`.

## 5. Gameplay hay chỉ là view? (quyết định ảnh hưởng parity)

- **Vào gameplay (và vào trace)** nếu hiệu ứng làm đổi: số lượng, vị trí dùng cho va chạm (`ox/oz`), thắng/thua, thời điểm sự kiện. Ví dụ: ép sát tường dạt đội hình (`Crowd.update(dt, groupX)`), nhảy cả nhóm, giới hạn bề rộng làn.
- **Chỉ view (không vào trace)** nếu thuần thẩm mỹ: vệt sáng, nảy khi sinh, rung nhãn số, bóng, alpha. Đặt hằng số trong `GameConfig.juice` (có thể tắt về 0).
- Khi hai phía lẫn lộn, bản Unity sẽ lệch trace mà không rõ nguyên nhân. Hỏi: "nếu tắt hiệu ứng này, số liệu trace có đổi không?" Có → gameplay.

## 6. Sẵn sàng hiệu năng (để Unity không giật khi sinh/xoá hàng nghìn đơn vị)

Viết bản three.js theo cách mà bản C# tương ứng không cần "tối ưu lại":
- Số lượng lớn → vẽ gộp một lần (InstancedMesh ↔ một mesh động), sắp xếp xa→gần mỗi khung, alpha theo từng đơn vị. Không tạo object cho từng đơn vị.
- Nhãn số thay đổi liên tục (đội, máu boss) → **không** dựng texture mới cho mỗi số. Dựng sẵn vòng tròn + các chữ số một lần, vẽ lại số vào một texture dùng lại.
- Hiệu ứng tức thời (vệt sáng, mảnh vỡ) → pool, tạo sẵn lúc vào màn.
- Đường nóng của gameplay: danh sách tạm dùng lại, chọn "k đơn vị đầu" bằng sắp xếp có tie-break, không `filter().sort().map()`.
- Chữ/texture sinh bằng code (tiêu đề thắng, số xu) → dựng trước khi cần (cache), không dựng đúng lúc hiện.
- Bảng đo mẫu (Food Run, 2000 đơn vị): khung đổi số 13–17 ms → 1–2 ms sau khi áp dụng các quy tắc này.

## 7. Cạm bẫy đã gặp (đừng lặp lại)

| Bẫy | Cách tránh |
|---|---|
| Mỗi đơn vị tự quyết cất cánh/rơi theo z riêng → đội "lộn tùng phèo" | trạng thái theo **nhóm** cho từng khe (`null→air→done` hoặc `missed`) |
| Giới hạn bề rộng làm đội dẹp nép | cho khối lấp kín làn rồi dàn dọc; ép sát tường thì trượt về phía trước |
| Kéo thả tuyệt đối làm đội nhảy theo ngón tay | kéo thả tương đối (mục 4) |
| Cỡ đơn vị nhỏ dần mãi theo số lượng | sàn cỡ theo level (`unitSize.floor`), chỉ co thêm khi quá `hold` |
| Màu "sáng lóa" do shader thêm kênh phụ cho mọi mesh | hiệu ứng riêng của một loại vật phải bật theo vật liệu, không toàn cục |
| Khối tạm (primitive) tạo rồi huỷ trong cùng khung | dùng mesh có sẵn; huỷ trễ một khung vẫn hiện ra một khung |
| Đường dẫn có dấu cách, heredoc nuốt `\b`, `\n` | dùng `fileURLToPath`; ghi file bằng công cụ Write, không bằng chuỗi trong heredoc |
| Server dev tắt khi sang ngày mới | khởi động lại bằng cấu hình `launch.json` |

## 8. Bàn giao: `UNITY_PORTING.md` phải có các mục này (skill Unity đọc đúng các tiêu đề)

Dùng đúng tiêu đề để máy/agent tìm được:

- `## A. Bảng file → thành phần Unity`: mỗi file JS một dòng, kèm tên lớp C# đích.
- `## B. Hợp đồng sự kiện`: bảng sự kiện (tên, payload, ai phát, ai nghe); trùng `docs/EVENTS.md`.
- `## C. Thứ tự cập nhật mỗi khung`
- `## D. Cấu hình và dữ liệu`: khoá `GameConfig` có ảnh hưởng gameplay, trường `level.json` theo level.
- `## E. Input`: hợp đồng (mục 4), mức độ nhạy, nút UI nào chặn chạm.
- `## F. Trace chuẩn`: lệnh tạo từng trace (`npm run test:sim`, `test:sim2`), định dạng dòng, seed.
- `## G. Phần chỉ-view cần dựng riêng ở Unity`: danh sách hiệu ứng/đối tượng và gợi ý (mesh gộp, pool, shader).
- `## H. Đã port / chưa port`: commit three.js đã port gần nhất (để port phần chênh lệch bằng `git diff <commit> -- src`).
- `## I. GAP và chưa xác minh`

Kèm `UNITY_PORT_MAP.json` ở gốc project (template có sẵn, mặc định rỗng): chỉ ghi các tên **khác** quy tắc ánh xạ chuẩn (`unity_port_from_threejs/references/MAPPING.md`), ví dụ `EventBus` → `GameEvents`, `camera.fov` → `CamFov`. Tên theo quy tắc thì không cần khai: script `check_mapping.mjs` tự suy ra và kiểm.

## 9. Checklist "sẵn sàng port"

- [ ] `npm run check:layers` xanh; `npm run test:sim` chạy 2 lần giống hệt; mọi level có trace.
- [ ] Không còn `Math.random`/giờ thật trong phần thuần; mọi sort có tie-break.
- [ ] Trace in đủ: mọi sự kiện gameplay + trạng thái mỗi 30 tick + dòng `end`.
- [ ] Input theo hợp đồng mục 4; `reset/sync` có mặt.
- [ ] Hiệu ứng đã phân loại gameplay/view (mục 5); view-only nằm trong `juice`.
- [ ] Sinh/xoá hàng loạt không tạo object/texture theo từng phần tử (mục 6).
- [ ] Tên lớp/phương thức/sự kiện/khoá cấu hình theo quy tắc ánh xạ (PascalCase từ camelCase, `_private` bỏ `_`); ngoại lệ có trong `UNITY_PORT_MAP.json`.
- [ ] `UNITY_PORTING.md` đủ các mục A–I; mục H ghi commit hiện tại.
- [ ] Commit sạch (không lẫn `node_modules`, `dist`, file tạm) để `git diff` dùng được cho lần port sau.
