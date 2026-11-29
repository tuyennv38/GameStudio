# Sự kiện gameplay (hợp đồng giữa logic và view/UI)

Tên `<danh từ>:<động từ>`; payload là object phẳng; thứ tự phát là một phần hành vi (trace kiểm). View/UI chỉ nghe, không phát sự kiện gameplay.

| Sự kiện | Payload | Ai phát | Ai nghe | Ghi chú |
|---|---|---|---|---|
| `reset` | `{}` | GameController.reset | WorldView (dựng lại cỏ), FxSystem, Hud, main (snap camera) | đưa view về trạng thái đầu |
| `state` | `{state}` | GameController | (trace) | `Idle` / `Mowing` / `Selling`. Không có Win/Lose (spec §4/§5 NOT_OBSERVED) |
| `block:launched` | `{slot}` | GameController._launchBlocks | (trace: chỉ khối đầu) | một khối rời cưa; `slot` = vị trí trong tháp sẽ đáp (FX-02) |
| `gauge:changed` | `{count}` | _landBlocks, _sell | (trace mỗi bội số 60) | gauge +1 khi khối đáp; -n khi bán |
| `gauge:full` | `{count}` | _landBlocks | (trace) | đạt 360 (FEEL-03); View tự đọc `game.full` để nhấp đỏ |
| `sell:start` | `{count}` | _checkSell | (trace) | xe vào ô SELL với gauge > 0 (FEEL-04) |
| `sell:blocks` | `{n, count}` | _sell | WorldView (khối bay vào phễu), FxSystem (hạt xanh) | n khối rời tháp trong tick này |
| `sell:paid` | `{gain, coins}` | _sell | Hud (chữ nổi `+N$`) | đợt trả xu mỗi 0,33 s (OBS feel_05) |
| `sell:done` | `{sold, coins}` | _sell | (trace) | gauge về 0, quay lại Mowing |
| `sell:cancel` | `{}` | _sell | (trace) | xe rời ô SELL giữa chừng |

Không có sự kiện cho cỏ bị cắt: View/Fx đọc `level.field.cutLog[0..cutCount)` (chỉ đọc, giữ chỉ số riêng; xoá khi `reset`).
