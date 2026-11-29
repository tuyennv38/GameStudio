# `pipeline_state.json`

Một file ở gốc `<W>`; **chỉ phiên điều phối ghi**. Mẫu: `template/pipeline_state.json`. Đường dẫn trong file là tương đối theo `<W>` (game cũ có thể ghi đường dẫn khác; đọc theo file).

## Trạng thái bước (`steps.*.status`)

`PENDING` → `IN_PROGRESS` → `READY` (xong, qua cổng) | `BLOCKED` (kèm `notes` lý do) | `SKIPPED` (bước 2 khi không có xapk) | `WAITING_HUMAN_REVIEW` (đợi người dùng) | `HUMAN_ACCEPTED` (**chỉ người dùng**, bước 4) | `DONE` (bước 5 qua cổng cuối).

`current_step`: `STEP_1_VIDEO_ANALYSIS`, `STEP_2_ASSETS`, `STEP_3_THREEJS`, `STEP_4_REVIEW`, `STEP_5_UNITY`.

## Trường theo bước

| Bước | Trường | Ý nghĩa |
|---|---|---|
| 1 | `outputs.{overview,gameplay_spec,acceptance_checklist}` | đường dẫn file |
| 2 | `mode` = `none` / `unity` / `native`; `gameplay_assets`, `manifest`, `notes` | loại game xapk và nơi chứa asset đã chọn |
| 3 | `project`, `traces[]` (lệnh + file), `last_commit` | commit three.js hiện tại |
| 4 | `gate` (`NOT_STARTED`/`WAITING_HUMAN_REVIEW`/`HUMAN_ACCEPTED`), `rounds`, `open_bugs` | |
| 5 | `unity_version` (người dùng), `last_ported_threejs_commit`, `parity.{logic,assets,effects}` | kết quả cổng cuối (`OK` + lệnh/ngày) |

## Quy tắc

1. Mỗi lần dừng ở cổng: cập nhật `status`, `current_step`, `updated_at` và các đường dẫn đầu ra.
2. **Không bao giờ** tự đặt `HUMAN_ACCEPTED`, và không bắt đầu bước 5 khi `gate != HUMAN_ACCEPTED`.
3. Sửa three.js sau khi đã port: `step_5_unity.status` quay về `WAITING_HUMAN_REVIEW`/`PENDING` cho tới khi `sync` xong và qua cổng cuối; `last_ported_threejs_commit` cho biết cần port phần nào (`git diff <commit>`).
4. Tiếp tục công việc: đọc state, chạy `git status` ở `03_threejs` và `05_unity` để thấy thay đổi chưa commit, rồi làm bước đang dở.
5. State là nguồn duy nhất về "đang ở đâu"; README của game chỉ mô tả cách mở.
