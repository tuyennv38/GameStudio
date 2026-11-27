# Dịch phần logic thuần: JS → C# (giữ parity từng dòng)

Mở file JS và C# cạnh nhau. Mỗi hàm một hàm; thứ tự câu lệnh, thứ tự gọi `rng`, thứ tự `emit` giữ nguyên.

## 1. Bảng ý tưởng tương đương

| JS | C# | Ghi chú |
|---|---|---|
| `number` | `double` (đếm: `int`) | mọi công thức gameplay dùng `double`; ép `int` ở đúng chỗ JS làm tròn |
| `Math.round(x)` | `Math.Floor(x + 0.5)` | `Math.Round` của C# làm tròn về số chẵn |
| `Math.hypot(a,b)` | `Math.Sqrt(a*a + b*b)` | chỉ khác ở bit cuối; chấp nhận được nếu không ảnh hưởng quyết định (so sánh, trace) |
| `Math.ceil/floor/min/max/abs/sqrt/exp/sin/cos` | `Math.*` | giống |
| `x ?? y` | `(has) ? x : y` | JSON thiếu trường: kiểm `ContainsKey` |
| `Infinity` | `double.PositiveInfinity` / `int.MaxValue` | `maxCount`, `hold` |
| `arr.sort((a,b)=>f)` ổn định | `List.Sort(Comparison)` + **khoá phụ `Order`** | `List.Sort` không ổn định; dùng khoá `(key, order)` để giống LINQ `OrderBy` |
| `[...u].sort((p,q)=>q.oz-p.oz).slice(0,k)` | danh sách `Pick{Key,Order,Id}` dùng lại → `Sort(ByKeyDesc)` → lấy k đầu | `k ≥ n` thì lấy tất cả theo thứ tự đội hình |
| `arr.filter(...)`, `.map(...)` | vòng `for` + danh sách dùng lại | không LINQ trong đường nóng |
| `new Set(ids)` | `HashSet<int>` dùng lại (`Clear()`) | |
| `Map<id, v>` | `Dictionary<int, v>` | |
| `bus.emit('a:b', {..})` | `Events.EmitAB(args)` | một `event Action<...>` có kiểu cho mỗi tên; cùng thứ tự phát |
| `bus.on(...)` ở view | `ev.AB += handler` | |
| `class Foo {...}` + object literal `{id, tx, tz}` | `sealed class Foo` + `class Unit {fields}` | thêm trường mới vào `Unit` khi JS thêm thuộc tính động |
| `performance.now`, `Date.now` | (không có trong gameplay) | thời gian chỉ từ `dt` |
| `JSON.parse` | `MiniJson.Parse` | **không** `JsonUtility` (mất double) |
| `toFixed(2)` | `ToString("F2", InvariantCulture)` + sửa `-0.00` | số âm rất nhỏ in `-0.00` như JS |
| số ngẫu nhiên | `Rng.Next()` (mulberry32 `uint`) | thứ tự gọi y hệt JS, kể cả nhánh bỏ qua |

## 2. Việc cần làm theo thứ tự

1. `Rng`, `MiniJson`, `GameConfig` (hằng `const double`; nhóm cấu hình theo mục D của `UNITY_PORTING.md`).
2. `LevelModel` (đọc JSON, tạo lại state trong `Reset()`), model nhỏ (`Crowd`...).
3. `GameEvents` (đủ sự kiện của mục B), `IGameInput` + `AutopilotInput` (đọc state công khai, y hệt JS; `Reset/Sync` không làm gì).
4. `GameController`: dịch từng hệ thống (mỗi phương thức một hệ thống), giữ cờ qua `Reset()` giống JS.
5. `ParityTest.Replay(seed, json)`: cùng sự kiện đăng ký, cùng định dạng dòng trace, cùng điều kiện dừng (`60*60` tick hoặc Win/Lose), cùng dòng `end`.
6. Chạy `node scripts/offline_parity.mjs` (xem VERIFY.md) rồi sửa tới khi xanh.

## 3. Bẫy thường gặp (đã gặp ở Food Run)

| Triệu chứng | Nguyên nhân hay gặp |
|---|---|
| Trace lệch ngay ở dòng cổng/đếm | thứ tự gọi `rng` khác (ví dụ khởi tạo đơn vị: `ox, oz, delay` mỗi cái một lần gọi); hoặc cap `maxCount` thiếu |
| Lệch sau khi có cưa/boss | sort không ổn định hoặc thiếu khoá phụ; `hits` chưa khử trùng; `perTick` theo level bị bỏ |
| Lệch ở khe nhảy | trạng thái khe theo nhóm chưa reset (`Gaps` phải tạo mới trong `LevelModel.Reset()`) |
| Số lượng đúng nhưng `z` lệch | cờ tích luỹ (`_sawAcc`, `_fightAcc`) bị reset sai chỗ; `%=` (phép dư double) khác |
| Lệch sau khi đội đông | `Units` bị sửa tại chỗ khi đang `foreach`; hoặc xoá bằng LINQ tạo danh sách mới làm đổi thứ tự |
| `-0.00` | thiếu sửa dấu khi in trace |
| Lỗi biên dịch offline "UnityEngine not found" | file gameplay có `using UnityEngine`; đưa phần Unity ra khỏi logic thuần |

## 4. Quy tắc cho thay đổi gameplay mới

- Thêm tham số → thêm vào `GameConfig.cs` đúng tên/giá trị; thêm trường level → `LevelModel` đọc với giá trị mặc định giống JS.
- Pool/đối tượng tái dùng (`Unit` pool) phải **đặt lại mọi trường** khi lấy ra (`Id, Tx, Tz, Air, PadDone, Ox, Oz, Delay, Age`), nếu không trace lệch ở lần dùng thứ hai.
- Kết quả trả về dùng lại (`Remove` trả danh sách chung) phải được đọc ngay trước lần gọi kế tiếp.
