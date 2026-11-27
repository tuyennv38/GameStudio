---
name: game_studio_orchestrator
description: Điều phối pipeline XAPK + video gameplay → prototype Unity Level 1. Chạy Nhánh B bằng script, giao Designer (video → GDD → BUILD_SPEC) và Developer (Unity MCP). Kích hoạt bằng /game_studio_orchestrator.
argument-hint: "<video.mp4 và/hoặc file.xapk, hoặc: lập trình Level 1 / sửa bug>"
disable-model-invocation: true
---

# Game Studio Orchestrator

Quy tắc chung nằm trong `AGENTS.md` (đã nạp sẵn). File này chỉ mô tả việc điều phối.
Các đường dẫn tương đối tính từ thư mục gốc GameStudio. `<W>` = `workspace_output/<game_slug>`.

## Công cụ của Claude Code

- **Gọi subagent:** dùng Agent tool với `subagent_type` là `game-designer-analyst` (Bước 2), `technical-designer` (Bước 3), `unity-gameplay-developer` (Bước 4) hoặc `qa-tester` (Bước 5). Định nghĩa nằm trong `.claude/agents/`.
- **Tiếp tục subagent còn giữ ngữ cảnh:** dùng SendMessage, không tạo agent mới.
- **Chạy script:** dùng PowerShell tool. Script lâu (Nhánh B) thì bật `run_in_background`.
- **Unity MCP:** chỉ dùng ở Bước 4 và 5, trên project Unity mới của người dùng, mỗi lúc một agent.

## 0. Xác định phạm vi (không hỏi nếu đã rõ)

1. Từ yêu cầu, xác định nhiệm vụ:
   - **B:** chỉ XAPK.
   - **A:** chỉ video.
   - **A+B:** cả hai, chạy song song. Khi cả hai xong thì tự chạy Bước 3 Binding.
   - **Binding:** chỉ Bước 3.
   - **Dev:** Bước 4, rồi tự sang Bước 5 (QA) khi developer xong.
   - **QA:** chỉ Bước 5 trên bản dựng sẵn có (kèm số vòng).
   - **Bug:** sửa lỗi người dùng báo.
2. Tìm file đầu vào bằng Glob, tìm trong thư mục GameStudio (`**/*.xapk`, `**/*.apk`, `**/*.mp4`). Chỉ hỏi khi không tìm thấy hoặc có nhiều ứng viên.
   - `game_slug` = tên file viết thường, thay ký tự đặc biệt bằng `_`.
3. Đọc `<W>/pipeline_state.json` nếu đã có, để tiếp tục đúng chỗ. Không làm lại stage đã xong.
4. Tạo hoặc cập nhật `pipeline_state.json` theo mẫu `.agents/skills/game_studio_orchestrator/pipeline_state_template.json`.

## 1. Nhánh B: tự chạy, không dùng subagent

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".agents/skills/asset-warehouse/scripts/build_warehouse.ps1" -XapkPath "<xapk>" -GameSlug "<game_slug>"
```

- Chạy bằng `run_in_background`. Console chỉ in tóm tắt; log chi tiết nằm trong `<W>/logs/`.
- Khi lỗi, chỉ đọc 30 dòng cuối của log liên quan.
- Xác minh 3 file tồn tại và không rỗng: `ASSET_INDEX.txt`, `GAME_PROFILE.json`, `LEVEL_CANDIDATES.txt`.
  - Thiếu file nào thì đặt `BLOCKED` kèm lý do. Không báo thành công.

## 2. Nhánh A: subagent `game-designer-analyst`

Prompt giao việc (điền đủ, không thêm ngữ cảnh khác):

```text
Nhiệm vụ: BƯỚC 2 (Video → gameplay_spec + checklist M01). Đọc .agents/skills/game-design-video-analysis/SKILL.md.
Workspace: <đường dẫn tuyệt đối GameStudio>
Video: <đường dẫn video>
Đầu ra: <W>/00_game_design_study/
Dừng khi xong Bước 2 và báo cáo ≤15 dòng.
```

Nếu A+B: gọi subagent này trong cùng lượt với lệnh chạy nền của Nhánh B.
Sau khi xong, kiểm tra có `gameplay_spec.md` và `acceptance_checklist.md`.

## 3. Bước 3 Binding: subagent `technical-designer`, khi A đã xong và B đã READY

```text
Nhiệm vụ: BƯỚC 3 (Binding). Đọc .agents/skills/level-binding/SKILL.md.
Workspace: <abs>
W: <W>
ProjectName: <ProjectName>
Đầu ra: <W>/03_technical_design/
Dừng khi xong và báo cáo ≤15 dòng.
```

Sau khi agent báo xong, orchestrator kiểm tra có `<W>/03_technical_design/BUILD_SPEC.md`, rồi dừng tại **GATE_A** và báo người dùng:
- đường dẫn `gameplay_spec.md`, `BUILD_SPEC.md`;
- các điểm còn `GAP` hoặc `CONFLICT`;
- gợi ý cấu hình từ `GAME_PROFILE.json`: major Unity của game gốc, render pipeline, 2D/3D, hướng màn hình/độ phân giải từ `video_metadata.json`;
- package cần cài, theo `BUILD_SPEC.md`;
- câu hỏi: **phiên bản Unity bạn muốn dùng** (liệt kê các bản đang cài trong `C:\Program Files\Unity\Hub\Editor`). Không tự chọn.

## 3b. Tạo project Unity (sau GATE_A, khi người dùng đã duyệt và nêu phiên bản)

Chạy bằng `run_in_background` (mất vài phút), thử `-DryRun` trước:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".agents/skills/unity-gameplay-dev/scripts/create_unity_project.ps1" -UnityVersion "<phiên bản người dùng chỉ định>" -W "<W>" -ProjectName "<ProjectName>" -Packages "<tên=phiên_bản>", ...
```

- Mã thoát khác 0 (chưa cài phiên bản đó, chưa kích hoạt licence, thiếu git, project cũ khác phiên bản...): báo đúng lời script, không tự đổi phiên bản, không tự cài Editor.
- Thêm `-Open` nếu người dùng muốn tự động mở Editor.
- Xong thì báo người dùng đúng một việc: mở project (nếu chưa), chờ import xong, mở cửa sổ MCP for Unity → Start, Transport = **Stdio**, port 6400. Chưa thấy instance ở `mcpforunity://instances` thì chờ người dùng báo, không thử bật thay.
- Lưu đường dẫn project vào `pipeline_state.json` (`inputs.unity_project`) và phiên bản đã chọn.
- Render pipeline, hướng màn hình, độ phân giải: developer đặt qua MCP sau khi kết nối (theo `BUILD_SPEC.md`).

## 4. Bước 4 Dev: chỉ khi người dùng ra lệnh

1. **Kiểm tra trước khi giao:**
   - `BUILD_SPEC.md` đã được duyệt.
   - Unity MCP đã kết nối: đọc resource `mcpforunity://instances`. Có nhiều instance thì chọn đúng project mới.
   - Project đích **không** nằm trong `<W>/03_unity_project`.
   - Chưa kết nối hoặc sai project thì dừng và báo người dùng.
2. **Gọi `unity-gameplay-developer`:**

   ```text
   Nhiệm vụ: BƯỚC 4. Đọc .agents/skills/unity-gameplay-dev/SKILL.md.
   Workspace: <abs>
   W: <W>
   Unity project đích: <abs path>
   Unity instance: <Name@hash>
   ProjectName: <ProjectName>
   BUILD_SPEC: <W>/03_technical_design/BUILD_SPEC.md
   Dừng ở WAITING_HUMAN_REVIEW, báo cáo ≤15 dòng.
   ```

3. Nhận báo cáo developer, cập nhật `pipeline_state.json` (`stage_4_dev`). **Không dừng ở đây:** developer đã ghi hình (`<W>/04_development/record/PHASE_MAP.md` + `record/phases/`) thì sang Bước 5 (QA tự kiểm). Chỉ dừng nếu developer báo `BLOCKED`.

## 4b. Bước 5 QA tự kiểm: tối đa 3 vòng (kiểm tra kỹ thuật, không phải nghiệm thu)

Điều kiện vào: Bước 4 `WAITING_HUMAN_REVIEW`/`PARTIAL` (compile được), Unity MCP đang kết nối đúng instance, developer đã thoát Play Mode (chỉ một agent dùng Unity tại một thời điểm).

**Vòng k (k = 1, 2, 3):**

1. Giao `qa-tester` (agent mới ở vòng 1; vòng ≥2 dùng agent mới hoặc SendMessage nếu còn mở):

   ```text
   Nhiệm vụ: QA TỰ KIỂM vòng <k>. Đọc .agents/skills/qa-playtest/SKILL.md.
   Workspace: <abs>
   W: <W>
   Unity project đích: <abs path>
   Unity instance: <Name@hash>
   Scene: <đường dẫn scene>
   Đầu ra: <W>/04_development/qa/QA_REPORT.md (+ record/COMPARE_REPORT.md ở vòng 1 hoặc khi developer ghi hình lại)
   Báo cáo ≤15 dòng.
   ```

   Thiếu đầu vào bắt buộc (mục 1 của SKILL QA) thì QA báo `BLOCKED`: bổ sung rồi giao lại, không bắt QA tự bịa.

2. Đọc `QA_REPORT.md`, ghi từng bug vào `ACTIVE_BUGS.md` (nguồn = QA, giữ nguyên bằng chứng) và **tự kiểm lại nhãn `suspect_owner`**:
   - `SPEC`: giao `game-designer-analyst` xem lại đoạn video liên quan bằng burst sheet, sửa `gameplay_spec`/checklist **chỉ khi video xác nhận**. Spec đúng thì đổi nhãn sang `CODE` hoặc `BINDING`.
   - `BINDING`: giao `technical-designer` sửa `BUILD_SPEC` (asset/tham số), báo developer danh sách copy bổ sung.
   - `CODE` (và `UNKNOWN` sau khi đã chọn): giao `unity-gameplay-developer`.
   - Làm SPEC/BINDING trước, developer sau. Developer sửa xong ghi lại hình khi bug liên quan FX/animation; đặt bug `FIXED_PENDING_HUMAN_REVIEW`.
3. Cập nhật `stage_5_qa` (`round`, `bugs_open`, `last_verdict`).
4. **Dừng vòng và chuyển cho người dùng** khi một trong các điều kiện:
   - không còn `BLOCKER`/`MAJOR` (kể cả `STILL_OPEN`/`REGRESSION`);
   - đã hết 3 vòng;
   - cùng một bug `STILL_OPEN` sau 2 lần sửa;
   - sửa gây `REGRESSION` mà vòng này không xử lý hết.
   Chưa dừng thì sang vòng k+1: QA chỉ xác nhận bug đã sửa và chạy lại đường thắng/thua (mục 6 của SKILL QA).

**Chuyển cho người dùng sau Bước 5:** đặt `stage_4_dev`/`stage_5_qa` ở `WAITING_HUMAN_REVIEW` (hoặc `PARTIAL` nếu còn `BLOCKER`). Báo:
- scene cần mở, kết quả compile;
- đường dẫn `QA_REPORT.md`, `COMPARE_REPORT.md`, compare sheet;
- bug đã sửa (đang `FIXED_PENDING_HUMAN_REVIEW`) và bug còn lại theo mức độ;
- mục `NOT_REPRODUCIBLE` và phần QA không đánh giá được (âm thanh, hit-stop, cảm giác chơi);
- những gì người dùng cần chơi thử theo `acceptance_checklist.md`.

Không bao giờ đặt `QA_PASSED` hay `HUMAN_ACCEPTED` ở bước này.

## 5. Vòng sửa bug (người dùng báo lỗi)

1. Ghi bug vào `<W>/04_development/ACTIVE_BUGS.md` theo mẫu `.agents/skills/unity-gameplay-dev/references/ACTIVE_BUGS_TEMPLATE.md`, ghi đúng lời người dùng mô tả.
2. Giao developer:
   - Developer còn mở: SendMessage.
   - Không còn: tạo agent mới với `Nhiệm vụ: SỬA BUG <ID>`, kèm đường dẫn `ACTIVE_BUGS.md` và `IMPLEMENTATION_NOTES.md`.
   - Sau khi sửa bug người dùng báo có thể giao `qa-tester` chạy lại đúng chuỗi tái hiện (vòng xác nhận); QA không đóng bug.
3. Lỗi không phải do code:
   - **Spec sai hoặc thiếu so với video:** giao `game-designer-analyst` xem lại đoạn video liên quan bằng burst sheet và sửa `gameplay_spec`.
   - **Chọn sai asset hoặc tham số:** giao `technical-designer` sửa `BUILD_SPEC`.
   - Sau đó mới giao developer.
4. Người dùng xác nhận đạt thì đóng bug và đặt `HUMAN_ACCEPTED` / `GATE_C`.

## 6. Báo cáo cho người dùng

Mỗi lần dừng, báo cáo ngắn gồm:
- trạng thái từng nhánh;
- đường dẫn đầu ra chính;
- giới hạn hoặc phần chưa xác minh;
- việc người dùng cần làm tiếp.

Không dán log hay nội dung spec vào báo cáo.

## Khi chạy trên Cursor

| Claude Code | Cursor |
|---|---|
| Agent tool, `subagent_type` | Task tool, `subagent_type` (`game-designer-analyst`, `technical-designer`, `unity-gameplay-developer`; định nghĩa trong `.cursor/agents/`, trỏ về `.agents/agents/`) |
| SendMessage tới agent đang mở | Gọi Task mới, prompt kèm đường dẫn đầu ra của lần trước |
| PowerShell tool / `run_in_background` | Shell tool (chạy nền nếu có) |
