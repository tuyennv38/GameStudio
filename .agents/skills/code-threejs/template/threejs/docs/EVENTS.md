# Sự kiện gameplay (hợp đồng giữa logic và view/UI)

Tên `<danh từ>:<động từ>`; payload là object phẳng; thứ tự phát là một phần hành vi (trace kiểm). View/UI chỉ nghe, không phát sự kiện gameplay.

| Sự kiện | Payload | Ai phát | Ai nghe | Ghi chú |
|---|---|---|---|---|
| `reset` | `{}` | GameController.reset | mọi view/UI | đưa view về trạng thái đầu |
| `state` | `{state}` | GameController | UI | Idle, Running, ..., Win, Lose |
| `count` | `{count}` | GameController | UI/View | (nếu game có bộ đếm) |
| `result:win` | `{...}` | GameController | UI | |
| `result:lose` | `{}` | GameController | UI | |
| TODO | | | | thêm từng sự kiện của game này |
