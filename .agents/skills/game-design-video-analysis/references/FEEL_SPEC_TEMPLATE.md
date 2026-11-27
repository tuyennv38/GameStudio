# Mẫu `M/feel_spec.md` (Feel pass: spawn + va chạm)

Mục đích: ghi **cảm giác** của từng sự kiện spawn và va chạm bằng số đo từ video quay chậm ở tốc độ gốc, để Developer dựng đúng nhịp và QA đo được. Thuần game design (không tên class/code). Mỗi khẳng định có nguồn `OBS <sheet> f<n>` hoặc `INF`/`NOT_OBSERVED`/`NOT_MEASURABLE`.

```markdown
# M01 Feel spec (spawn + va chạm)
Video: <file> | fps gốc: <fps> → 1 khung = <ms> ms (sai số đo ±1 khung) | sheet: screens/feel/*.jpg | clip quay chậm: clips/feel_*.mp4

## 0. Bảng sự kiện
| ID | Loại (SPAWN/VA CHẠM) | Sự kiện | Phần tử (mã E##) | Lần quan sát (t, sheet) | Ghi chú |
|---|---|---|---|---|---|
| FEEL-01 | SPAWN | đội hình tăng khi ăn cổng | E02, E06 | t=8.0 (feel_01_gate), t=13.2 | lần nhỏ và lần lớn |
| FEEL-02 | VA CHẠM | đội hình đụng bầy địch | E02, E12 | ... | |

## 1. SPAWN: FEEL-xx <tên>
- Trigger: <điều kiện, khung kích hoạt>; số lượng sinh ra: <n hoặc phụ thuộc gì>.
- Điểm xuất phát → đích: <tâm đội hình / cổng / trên cao...> → <ô đích>.
- Thứ tự và độ lệch: <cùng lúc / lần lượt từ tâm ra ngoài; lệch tối đa <ms>>.
- Đường đi & easing: <thẳng/cong; nhanh rồi chậm / nảy quá đích <x>% rồi về>.
- Scale: <đầu %> → <đỉnh %> (khung <n>) → <cuối %>; Alpha: <đầu> → <cuối> trong <ms>; màu/tint khi mới sinh: <...>.
- Hiệu ứng đi kèm (khung bắt đầu → kết thúc, lớp trên/dưới): <flash trắng / vòng sóng / hạt (số lượng, màu, hướng) / vệt / số bật to>.
- Thời gian tới trạng thái cuối: <ms>. Phần tử có sẵn có bị đẩy/dạt/phản ứng không: <...>.
- Số liệu UI đi kèm (nhãn đếm đổi ngay hay đếm cuốn; bước <ms>): <...>.

## 2. VA CHẠM: FEEL-xx <tên>
- Khung chạm đầu tiên: <t, f<n>>; hai bên: <A> vs <B>.
- Kết quả: ai/cái gì mất hoặc đổi, bao nhiêu, cùng lúc hay lần lượt (thứ tự, khoảng cách <ms> giữa các lần).
- Phản ứng hình ảnh: squash/stretch <x%/y%>, đẩy lùi <% màn hình>, nháy trắng/đỏ <khung>, rung màn hình <px, ms hoặc "không có">, hạt/mảnh (số lượng, màu, hướng, thời gian sống).
- Nhịp đổi số: <từng bước mỗi <ms> / một lần>; nhãn có "đấm" không.
- Hit-stop: <số khung đứng hình hoặc "không có (đã kiểm ở tốc độ gốc)">.
- Trạng thái sau: <thời gian ổn định, hậu quả tiếp theo (ví dụ boss đổi mặt)>.

## 3. Công thức cảm giác (cho Developer dựng, QA đo)
FEEL-01: 1) t=0: <...>  2) t=+<ms>: <...> ...   (mỗi bước một dòng, có ms và tên hiệu ứng)

## 4. Thông số
| Tham số | Giá trị | Nguồn |
|---|---|---|
| Thời gian spawn tới đủ | <ms> | OBS |
| Nảy quá đích | <%> | OBS/INF |

## 5. KHÔNG xảy ra (đã kiểm ở tốc độ gốc)
- Không có hit-stop / rung màn hình / hạt / số bay ... (ghi rõ từng thứ đã kiểm).

## 6. NOT_OBSERVED / NOT_MEASURABLE
- <thứ bị che bởi UI, quá ngắn dưới 1 khung gốc, âm thanh (không nghe được)>.
```

Quy tắc đo: ms = số khung × (1000/fps gốc); ghi sai số ±1 khung. Giá trị suy luận phải ghi `INF` và nêu cách suy. Mô tả cảm giác bằng từ ("nhanh gọn", "đàn hồi") **chỉ kèm số đo**. Không bịa số cho phần bị che.
