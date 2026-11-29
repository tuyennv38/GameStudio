# Từ kịch bản Game Designer sang code

Đầu vào chính: `gameplay_spec.md` (và `acceptance_checklist.md`). Mỗi phần của spec có chỗ đặt cố định trong code.

## 1. Bảng chuyển đổi

| Phần trong gameplay_spec | Đặt ở | Cách làm |
|---|---|---|
| §1 Phần tử nhìn thấy (vị trí %, kích thước) | `ui/Hud.js` (`place`), `view/*` (vị trí thế giới) | % màn hình → `place({x,y,w})`; vật thế giới → toạ độ gameplay |
| §2 Tham số (tốc độ, input, công thức) | `config/GameConfig.js` | mỗi hằng số một dòng + nhãn nguồn |
| §3 Timeline / pha (Idle, Run, Impact, Win/Lose) | `GameController` (state machine) | mỗi pha một state hoặc một cờ; chuyển pha phát `state` |
| `feel_spec.md` (FEEL-xx: spawn + va chạm) | `GameConfig.juice` + `view/*`; phần đổi số lượng/vị trí → gameplay | mỗi FEEL: "công thức cảm giác" (từng bước kèm ms) thành code đúng thứ tự và thời gian; thông số OBS/INF vào `GameConfig` có nhãn nguồn; mục "KHÔNG xảy ra" thì không thêm hiệu ứng thừa; hiệu ứng làm đổi số liệu → gameplay, thuần thẩm mỹ → `juice` (PORTABILITY §5) |
| §3b Bảng Animation & FX (FX-xx) | `view/*` + sự kiện | mỗi FX-xx: sự kiện kích hoạt, thời lượng, easing từ số đo; ghi mã FX-xx trong comment |
| Bố cục level (thứ tự vật cản, cổng, boss) | `Data/level.json` | từ timeline: `z = tốc độ × (t − t0)`; ghi bảng quy đổi vào README |
| Điều kiện thắng/thua, delay UI | `GameController` + `config` | số từ spec (ví dụ 0.4 s) |
| `NOT_OBSERVED`, `GAP`, `INF` | README mục "Chưa có dữ liệu" | giữ nguyên nhãn; chỉ lấp bằng giá trị `INF` có ghi rõ và có thể đổi |
| Danh sách asset (`ASSETS/MANIFEST.tsv`, hoặc bảng binding) | `GameConfig.sprites` | cột `dest` = khoá/đường dẫn PNG; cột `element` (mã `E##` của spec §1) nối sprite với phần tử; dòng `dest = (code)` = phần tử dựng bằng code có chủ đích; phần tử spec không có trong MANIFEST = `GAP`; đổi asset không sửa code |

## 2. Nhãn nguồn cho từng con số

Ghi ngay cạnh giá trị (comment hoặc `_comment` trong JSON):

- `OBS`: thấy trong video/spec (kèm mốc thời gian hoặc ảnh).
- `INF`: suy luận (nêu cách suy).
- `DATA`: lấy từ dữ liệu gốc (Scene/Prefab/JSON gốc), kèm đường dẫn.
- `GAP`: giá trị tạm vì thiếu dữ liệu.

Không có nhãn thì không thêm số.

## 3. Lấp chỗ trống an toàn

- Spec nói "không quan sát được" → không dựng cơ chế đó, hoặc dựng ở dạng tối thiểu nhưng ghi `INF` và liệt kê trong báo cáo cho người dùng duyệt.
- Giá trị ngẫu nhiên giữa các lượt trong video → chọn một bộ cố định (ghi rõ lượt nào) để kết quả tái hiện được.
- Chưa có asset khớp → dựng bằng code (quad, gradient, hạt), ghi `GAP`. Không dùng asset sai vai trò mà không báo.
- Khi người dùng gửi ảnh tham chiếu mới (như bệ nhảy, cưa nằm dẹt): ưu tiên ảnh hơn spec cũ, cập nhật `level.json`/view, và ghi vào README mục "Bổ sung từ ảnh tham chiếu".

## 4. Danh sách quyết định cần hỏi người dùng (hỏi một lần, đưa lựa chọn mặc định)

1. Sprite nào cho từng vai khi có nhiều phương án (nhân vật, boss, xu).
2. Font: ghép glyph hay font hệ thống.
3. Giá trị `INF` quan trọng (tốc độ, kích thước vật cản, chi phí tấm chắn…).
4. Có phần tử nào ngoài Level 1 cần dựng không (mặc định: không).

## 5. Đối chiếu checklist

`acceptance_checklist.md` do người dùng nghiệm thu. Chỉ ghi vào báo cáo mục nào đã có bằng chứng (script/ảnh) và mục nào chưa; không tick.
