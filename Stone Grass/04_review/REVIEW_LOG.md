# Nhật ký nghiệm thu bản three.js: StoneGrass

Mỗi vòng người dùng xem demo và góp ý ghi **đúng lời** (kèm ảnh nếu có). Agent ghi hành động và kết quả. Chỉ người dùng đổi cổng sang `HUMAN_ACCEPTED`.

| Vòng | Ngày | Góp ý của người dùng (nguyên văn) | Loại | Hành động | Kết quả | Trạng thái |
|---|---|---|---|---|---|---|
| 1 | 2026-11-29 | (điền) | BUG / TWEAK / THIẾU-SPEC / ĐỔI-Ý | (điền) | (điền; kèm lệnh/ảnh đã kiểm) | OPEN / FIXED_PENDING_HUMAN_REVIEW / CLOSED |

Loại:
- `BUG`: code sai so với spec. `TWEAK`: chỉnh cảm giác/thông số. `THIẾU-SPEC`: video không cho đủ dữ liệu, cần người dùng quyết. `ĐỔI-Ý`: thay đổi yêu cầu so với spec.
- Sau mỗi vòng sửa: chạy lại `npm run test:sim` (mọi level), cập nhật `UNITY_PORTING.md` (mục H), commit sạch.
