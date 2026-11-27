# Ghi chú port sang Unity (điền cho game này)

Phạm vi: chỉ tài liệu. Việc port làm sau; kiến trúc dưới đây giữ cho port gần như dịch từng dòng.

## Quy ước
- Hệ trục gameplay như Unity: x phải, y lên, z tiến (`core/Coords.js` lật z chỉ khi vẽ bằng three.js).
- `gameplay/`, `config/`, `core/{EventBus,Rng,Coords}` là logic thuần → C# thuần (double, sort ổn định, `Rng` mulberry32, cùng thứ tự phát sự kiện).
- Chuẩn đối chiếu: `tools/trace_seed1.txt` (`npm run test:sim`). Bản Unity phải tái hiện từng dòng.

## Bảng ánh xạ file → Unity
| three.js | Unity |
|---|---|
| `config/GameConfig.js` | static class `GameConfig` (double) hoặc ScriptableObject |
| `public/assets/<Game>/Data/level.json` | TextAsset + parser JSON giữ double (không dùng JsonUtility) |
| `core/EventBus.js` | `GameEvents` (C# events) |
| `core/Rng.js` | `Rng` (uint) |
| `core/Input.js` | `IGameInput`: PointerInput, AutopilotInput |
| `gameplay/*` | C# thuần (không `using UnityEngine`) |
| `view/Stage.js` | camera follow/dolly |
| `view/*View.js`, `WorldView.js` | view class do Bootstrap gọi `Tick(dt)` |
| `view/BitmapFont.js`, `Labels.js` | bộ ghép chữ từ glyph PNG |
| `ui/Hud.js` | Canvas + CanvasScaler (match width) với cùng `place({x,y,w})` |
| `main.js` | Bootstrap (cùng thứ tự khởi tạo/cập nhật) |

## Việc riêng của game này
- (điền) sự kiện, hệ thống gameplay, GAP cần chú ý khi port.

## Hợp đồng bàn giao (điền đủ; skill `unity_port_from_threejs` đọc đúng các tiêu đề này)
Xem `references/PORTABILITY.md` §8 của skill `threejs_unity_ready`.

### A. Bảng file → thành phần Unity
(đã có ở bảng trên; thêm tên lớp C# đích)

### B. Hợp đồng sự kiện
(bảng: tên, payload, ai phát, ai nghe; trùng `docs/EVENTS.md`)

### C. Thứ tự cập nhật mỗi khung
`game.tick` → camera → world → crowd → boss → fx → hud (sửa cho đúng game)

### D. Cấu hình và dữ liệu
(khoá `GameConfig` ảnh hưởng gameplay; trường `level.json` theo level)

### E. Input
`{ update, normX, consumeTouchStart, reset, sync }`, kéo thả tương đối, mức độ nhạy, nút UI nào chặn chạm.

### F. Trace chuẩn
(lệnh tạo từng trace, định dạng dòng, seed)

### G. Phần chỉ-view cần dựng riêng ở Unity
(hiệu ứng/đối tượng + gợi ý: mesh gộp, pool, shader)

### H. Đã port / chưa port
Commit three.js đã port gần nhất: (điền)

### I. GAP và chưa xác minh
(điền)
