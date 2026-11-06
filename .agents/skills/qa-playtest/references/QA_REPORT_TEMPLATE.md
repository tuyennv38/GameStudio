# QA REPORT — M01 — Vòng <N>

<!-- Do QA ghi. Không tick checklist, không đóng bug. Không phải nghiệm thu. -->

- Ngày: YYYY-MM-DD
- Scene: ...
- Game view: <rộng>x<cao> (tỉ lệ video: ...)
- Unity instance: ...

## 1. Kịch bản

| ID | Kịch bản | Nguồn (spec §/checklist) | Số lần chạy | Kết quả | Ghi chú |
|---|---|---|---|---|---|
| S1 | Đường thắng | spec §2-§4 | 2 | chạy được / lỗi (QA-xxx) | |
| S2 | Đường thua / hụt | spec §5 | | NOT_OBSERVED nếu spec không có | |
| S3 | Input sai | spec §2 | | | |
| S4 | Chơi lại | spec §4, §5 | | | |
| S5 | Dòng checklist còn lại | checklist | | | |

## 2. Danh sách bug

| ID | Mức độ | Loại | Tái hiện (chuỗi input) | n/N | Kỳ vọng (nguồn) | Thực tế | Bằng chứng | suspect_owner |
|---|---|---|---|---|---|---|---|---|
| QA-001 | MAJOR | FX | S1: kéo A→B, thả | 2/2 | spec §3b FX-03, video 00:12.4 | | `Captures/...png`, `rec_log` f=87 | CODE |

## 3. Xác nhận (chỉ từ vòng 2)

| Bug | Kết quả | Bằng chứng mới |
|---|---|---|
| QA-001 | VERIFIED / STILL_OPEN / REGRESSION | |

## 4. Không tái lập được (NOT_REPRODUCIBLE)

- ...

## 5. Không đánh giá được

- Âm thanh, hit-stop dưới 100 ms, cảm giác chơi.
- ...
