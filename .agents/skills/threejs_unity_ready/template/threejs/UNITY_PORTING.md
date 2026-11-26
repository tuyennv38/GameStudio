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
