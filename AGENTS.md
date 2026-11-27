# GameStudio — XAPK + Video → Unity Prototype Level 1 (mọi thể loại game)

File này là **nguồn quy tắc duy nhất** cho Claude Code và Cursor. Các file khác chỉ mô tả cách làm từng vai, không lặp lại quy tắc ở đây.

## 0. Hai quy trình (chọn đúng theo yêu cầu)

| Quy trình | Khi nào | Lối vào |
|---|---|---|
| **Video → three.js → (nghiệm thu) → Unity** | có video gameplay (XAPK tuỳ chọn); muốn demo three.js để duyệt rồi export Unity giống hệt | `/game_video_to_unity` (điều phối `game-design-video-analysis` → `asset-warehouse`/`carve_png` → `threejs_unity_ready` → người dùng nghiệm thu → `unity_port_from_threejs`). Thư mục chuẩn: `.agents/skills/game_video_to_unity/references/LAYOUT.md` |
| Unity-trước (rip game Unity) | XAPK là game Unity rip được, muốn dựng thẳng trên Unity bằng Binding | `/game_studio_orchestrator` (các mục 1–7 bên dưới) |

Quy trình mới là orchestrator chạy ở phiên chính, giao subagent `game-designer-analyst` (bước 1), `threejs-prototype-developer` (bước 3 và sửa ở bước 4), `unity-port-engineer` (bước 5); chi tiết ở `.agents/skills/game_video_to_unity/references/DELEGATION.md`.

**Vị trí tài nguyên:** mọi skill, subagent và quy tắc nằm trong `.agents/` (đơn vị mang đi, xem `.agents/README.md`); `.claude/skills` và `.claude/agents` là bản sinh ra bởi `.agents/install.ps1` (chạy lại sau khi sửa trong `.agents`; `-Check` để kiểm tra).

Các mục 1–7 bên dưới mô tả quy trình Unity-trước; quy trình mới dùng cùng nguyên tắc (dữ liệu gốc là nguồn sự thật, script thay LLM cho việc xác định được, dừng ở cổng và chờ người dùng, nghiệm thu chỉ do con người).

## 1. Nguyên tắc cốt lõi

1. **Dữ liệu gốc là nguồn sự thật, video dùng để kiểm chứng.** Vị trí, scale, camera, tham số (speed, duration, force...) lấy từ Scene/Prefab/MonoBehaviour trong kho. Video bổ sung phần dữ liệu không thể hiện: thứ tự sự kiện, timing, game feel, Win/Lose.
2. **Không dựng game từ văn mô tả.** Developer làm theo `BUILD_SPEC.md`: mỗi phần tử nhìn thấy được gắn với asset (path/GUID), transform gốc và ảnh bằng chứng có timestamp.
3. **Việc nào xác định được thì giao cho script.** LLM không đọc YAML Scene/Prefab, không đọc cả `ASSET_INDEX.txt`, không quét lại kho, không xem từng frame lẻ.
4. **Chỉ làm Level đầu tiên (`M01_First_Playable_Level`)**, trừ khi người dùng giao thêm.
5. **Xong việc được giao thì dừng, báo cáo và chờ người dùng.** Không tự chuyển sang bước sau.
6. **Asset-first: mọi phần tử nhìn thấy được (UI, nút, font, VFX, nhân vật, hiệu ứng, animation) phải dùng prefab/asset/tham số gốc trong kho.**
   - Không dựng lại bằng code hoặc thay bằng đồ tạm (ô màu phẳng, sprite giả, particle tự chế) khi kho đã có. Muốn thay thì phải có dòng `GAP` trong `BUILD_SPEC.md` nêu lý do.
   - Prefab gắn script: copy cả prefab, viết lại script gốc theo GUID gốc (xem skill developer), không bỏ prefab để dựng lại.
7. **Đã nối dây không có nghĩa là chạy đúng.** Mọi tham chiếu, VFX, animation phải được kiểm bằng script hoặc khung hình thật trước khi bàn giao (mục 6 bên dưới).

## 2. Vai và quy trình

| Vai | Thực thi | Hồ sơ |
|---|---|---|
| Orchestrator | Phiên chính, tự chạy script Nhánh B | `.agents/skills/game_studio_orchestrator/SKILL.md` |
| `game-designer-analyst` | Subagent: Bước 2. Phân tích video, thuần thiết kế, không đụng kho asset | `.agents/skills/game-design-video-analysis/SKILL.md` |
| `technical-designer` | Subagent: Bước 3 Binding. Đối chiếu spec với kho, không code | `.agents/skills/level-binding/SKILL.md` |
| `unity-gameplay-developer` | Subagent: Bước 4. Dựng Level 1 qua Unity MCP | `.agents/skills/unity-gameplay-dev/SKILL.md` |
| `qa-tester` | Subagent: Bước 5 (tự chơi thử qua Unity MCP, đối chiếu theo pha, lập `QA_REPORT.md`). Không đọc code, không sửa gì | `.agents/skills/qa-playtest/SKILL.md` |

```text
Bước 1  Nhánh B (script, chạy nền) ── build_warehouse.ps1 → kho + ASSET_INDEX + GAME_PROFILE + LEVEL_CANDIDATES
Bước 2  Nhánh A (game designer, song song) ── video_tools.ps1 → gameplay_spec.md + acceptance_checklist.md + ảnh grid/burst
Bước 3  Binding (technical designer, khi A và B đã xong) ── summarize_level.ps1 + Grep dump.cs → BUILD_SPEC.md
        + check_binding_coverage.ps1 (không còn asset màn gốc dùng mà thiếu trong danh sách copy)
        ▶ GATE_A: người dùng duyệt gameplay_spec + BUILD_SPEC và **chỉ định phiên bản Unity**
          → orchestrator tạo project mới + cài MCP bằng create_unity_project.ps1
          → người dùng mở project, bật bridge MCP (Stdio, port 6400)
Bước 4  Developer ── copy_with_deps.ps1 + Unity MCP + WiringCheck + compare nhiều aspect
        + ghi hình theo pha (FrameRecorder + make_phase_sheets)
Bước 5  QA tự kiểm (qa-tester, tối đa 3 vòng, mục 6) ── chơi thử qua Unity MCP + đối chiếu theo pha → QA_REPORT.md
        → orchestrator chia bug theo suspect_owner: SPEC → designer, BINDING → technical designer, CODE → developer
        → sửa → QA xác nhận lại → WAITING_HUMAN_REVIEW (vẫn chưa phải nghiệm thu)
        ▶ GATE_C: người dùng chơi thử và nghiệm thu
```

## 3. Cấu trúc đầu ra (`workspace_output/<game_slug>/`)

```text
GAME_PROFILE.json  LEVEL_CANDIDATES.txt  pipeline_state.json  logs/
00_game_design_study/
  video_metadata.json  raw_media/storyboards/  raw_media/scene_cuts.txt
  00_GAME_OVERVIEW.md
  M01_First_Playable_Level/
    gameplay_spec.md  acceptance_checklist.md  screens/  clips/      (Game Designer)
01_extracted/  02_decompiled/  03_unity_project/<ProjectName>/  03_unity_project/ASSET_INDEX.txt   (script)
03_technical_design/
  BUILD_SPEC.md  level_summary/                                       (Technical Designer)
04_development/
  IMPLEMENTATION_NOTES.md  ACTIVE_BUGS.md  copy_logs/  compare/       (Developer)
  record/  (frames, phases, PHASE_MAP.md: Developer; COMPARE_REPORT.md: QA)
  qa/QA_REPORT.md  qa/frames/                                         (QA Tester)
```

## 4. Script (Windows PowerShell 5.1)

| Script | Việc |
|---|---|
| `.agents/skills/asset-warehouse/scripts/build_warehouse.ps1` | Toàn bộ Nhánh B trong một lệnh. Chạy lại thì bỏ qua stage đã xong. |
| `.agents/skills/asset-warehouse/scripts/summarize_level.ps1` | Tóm tắt Scene/Prefab/.asset: cây object, transform, component, tham số, tham chiếu |
| `.agents/skills/game-design-video-analysis/scripts/video_tools.ps1` | `overview` / `burst` / `grid` / `clip` / `compare` |
| `.agents/skills/unity-gameplay-dev/scripts/copy_with_deps.ps1` | Copy asset + dependency GUID đệ quy + `.meta`, kiểm tra trùng GUID |
| `.agents/skills/level-binding/scripts/check_binding_coverage.ps1` | Liệt kê asset màn gốc dùng mà `BUILD_SPEC` §4 chưa copy (prefab, VFX, UI, font, audio) |
| `.agents/skills/unity-gameplay-dev/scripts/create_unity_project.ps1` | Tạo project Unity mới (batchmode) đúng phiên bản người dùng chỉ định, thêm gói MCP for Unity và package từ BUILD_SPEC vào `manifest.json`. Có `-DryRun`, `-Open` |
| `.agents/skills/unity-gameplay-dev/scripts/WiringCheck.cs` | Editor script: tham chiếu null, Missing Script, sprite/font thiếu, ParticleSystem không tự phát, skeleton thiếu data |
| `.agents/skills/unity-gameplay-dev/scripts/FrameRecorder.cs` | Ghi từng khung hình 10 fps khi Play, đánh dấu sự kiện vào `rec_log.txt` |
| `.agents/skills/game-design-video-analysis/scripts/make_phase_sheets.ps1` | Ghép burst bản chơi và video cùng pha, cùng nhịp 100 ms, xuất `PHASE_MAP.md` + mp4 |

## 5. Ngân sách token (bắt buộc)

- **Ảnh:** chỉ xem storyboard, burst, grid hoặc compare sheet do script tạo. Không xem frame lẻ.
  - Designer: tối đa 4 storyboard + 8 ảnh M01, cộng **Feel pass (spawn + va chạm quay chậm ở tốc độ gốc) tối đa 12 sheet**.
  - Technical Designer: tối đa 3 ảnh.
  - Developer: tối đa 3 ảnh mỗi vòng sửa.
  - QA Tester: tối đa 15 ảnh tự chụp qua Unity MCP mỗi vòng khi chơi thử.
  - **Ngoại lệ cho đối chiếu theo pha (mục 6):** QA được xem toàn bộ sheet từng cặp bản chơi/video (mỗi pha 2 sheet). Developer tiếp tục tối đa 3 ảnh mỗi vòng sửa. Không bao giờ xem frame lẻ.
- **File lớn:** dùng Grep với `head_limit`, hoặc Read với `offset`/`limit`. Output dài thì ghi ra file (`-OutFile`, `-LogFile`), không in ra console.
- **Code dịch ngược:** chỉ Grep theo tên class/field (ví dụ `class HeroController` với `-A 40`), không đọc cả `dump.cs`.
- **Báo cáo của subagent:** tối đa 15 dòng, gồm trạng thái, đường dẫn đầu ra, bằng chứng, giới hạn và việc còn thiếu. Không dán log.
- **Mỗi subagent chỉ đọc hồ sơ vai của mình** và các file đầu vào được chỉ định.

## 6. Trạng thái và nghiệm thu (do con người quyết định)

- Không dùng QA tự động hay vòng agent ↔ agent **để nghiệm thu**. Việc nghiệm thu chỉ do con người quyết định. QA tự kiểm ở Bước 5 là kiểm tra kỹ thuật trước bàn giao, không thay GATE_C.
- Developer kiểm tra kỹ thuật trước khi bàn giao (không phải nghiệm thu):
  1. compile và console sạch;
  2. `WiringCheck`: không còn tham chiếu null, Missing Script, VFX không phát, skeleton thiếu data (còn lại thì ghi vào báo cáo kèm lý do);
  3. bố cục khớp ở ít nhất 3 aspect cùng hướng màn hình với video: đúng tỉ lệ video, một tỉ lệ dài hơn và một tỉ lệ ngắn hơn (ví dụ dọc 9:16, 9:19.5, 9:21; ngang 16:9, 19.5:9, 4:3). Dùng neo mép trên/giữa/dưới cho HUD và mọi phần tử bám mép, không dùng tọa độ thế giới tuyệt đối;
  4. ghi hình bằng `FrameRecorder` và tạo sheet theo pha bằng `make_phase_sheets.ps1` theo bảng Animation & FX của `gameplay_spec.md`.
- **QA tự kiểm (Bước 5, kiểm tra kỹ thuật, không phải nghiệm thu):** `qa-tester` (chưa đọc code) làm hai việc: (A) so sheet bản chơi với video theo pha, viết `04_development/record/COMPARE_REPORT.md`; (B) tự chơi thử qua Unity MCP bằng input giả lập mức chạm/chuột (không gọi hàm gameplay, không ép state), so hành vi với `gameplay_spec.md` + checklist + video, viết `04_development/qa/QA_REPORT.md`.
  - Mỗi bug gắn `suspect_owner` theo quan sát: `SPEC` (spec sai/thiếu so với video) → designer sửa spec; `BINDING` (sai asset/tham số) → technical designer sửa `BUILD_SPEC`; `CODE` → developer sửa. Orchestrator ghi bug vào `ACTIVE_BUGS.md` rồi giao; việc SPEC/BINDING làm trước, developer sau.
  - Developer không được sửa spec hay checklist để bug biến mất; chỉ designer sửa spec, và chỉ khi có bằng chứng từ video.
  - **Tối đa 3 vòng QA** (vòng ≥2 chỉ xác nhận bug đã sửa + chạy lại đường thắng/thua để bắt lỗi mới). Dừng sớm khi không còn `BLOCKER`/`MAJOR`, hoặc khi một bug lặp lại sau 2 lần sửa, hoặc khi sửa gây `REGRESSION` chưa xử lý được. Sau đó bàn giao cho người dùng, kèm danh sách còn lệch.
  - QA không đóng bug, không tick checklist, không sửa gì trong project. Chỉ một agent dùng Unity MCP tại một thời điểm (developer và QA chạy nối tiếp).
- **Báo cáo bàn giao** tách hai mục: *Đã đối chiếu bằng khung hình/script* và *Chưa xác minh* (âm thanh, hit-stop dưới 100 ms, cảm giác chơi). Không viết "khớp" cho phần chưa đối chiếu theo pha.
- Bàn giao bằng `WAITING_HUMAN_REVIEW`. Chưa compile hoặc còn blocker thì dùng `PARTIAL` hoặc `BLOCKED`, không gọi bản build là sẵn sàng chơi.
- Bug do người dùng báo ghi vào `04_development/ACTIVE_BUGS.md`. Sửa xong đặt `FIXED_PENDING_HUMAN_REVIEW`. Chỉ đóng bug khi người dùng xác nhận.
- `HUMAN_ACCEPTED` / `GATE_C` chỉ được đặt khi người dùng xác nhận rõ ràng. Không bao giờ tự đặt `QA_PASSED`.
- Chỉ orchestrator ghi `pipeline_state.json`.

## 7. Giới hạn an toàn

- Không mở project export của AssetRipper làm project đích, và không cài MCP vào đó.
- Không move hoặc xóa dữ liệu trong kho. Không xóa đầu ra đã có nếu người dùng chưa yêu cầu (`-Force`).
- Không tự commit/push. Không thêm package ngoài những gì `BUILD_SPEC.md` cần, ngoại lệ duy nhất là gói MCP for Unity (`com.coplaydev.unity-mcp`).
- **Phiên bản Unity do người dùng chỉ định mỗi lần.** `GAME_PROFILE.json` chỉ là gợi ý. Không tự chọn, không tự đổi phiên bản của project có sẵn, không tự cài Editor mới.
- Project Unity đích chỉ được tạo ngoài kho rip (mặc định `<W>/05_unity_playable/<ProjectName>`). Orchestrator không tự bật bridge MCP: bước đó do người dùng làm trong Editor.
