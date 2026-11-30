# Ai làm gì: phiên chính hay subagent

`clone-game-orchestrator` là **orchestrator chạy ở phiên chính**. Nó giữ trạng thái, nói chuyện với người dùng và kiểm kết quả; việc nặng/đọc nhiều ảnh/làm độc lập giao cho subagent (định nghĩa ở `.agents/agents/`, được `.agents/install.ps1` đưa vào `.claude/agents/`, `.cursor/agents/`, `.codex/agents/`). Trên Cursor/Codex, giao việc bằng subagent cùng tên (hoặc agent chung với prompt "Đọc `.agents/agents/<tên>.md` và làm theo").

| Bước | Chạy ở | Subagent (`subagent_type`) | Vì sao |
|---|---|---|---|
| 0 Khởi tạo, ghi state, báo cáo, hỏi người dùng | phiên chính | — | cần hội thoại, chỉ phiên chính ghi `pipeline_state.json` |
| 1 Phân tích video | subagent | `game-designer-analyst` | đọc nhiều ảnh storyboard/burst, giữ ảnh ngoài ngữ cảnh chính |
| 2 Gom asset | phiên chính | — | chạy script ngắn; người dùng duyệt danh sách (có thể xem contact sheet ở phiên chính) |
| 3 Dựng three.js | subagent | `threejs-prototype-developer` | việc dài, nhiều file + trình duyệt |
| 4 Nghiệm thu | phiên chính | — | vòng hội thoại với người dùng; ghi `REVIEW_LOG.md` |
| 4 Sửa theo góp ý | subagent | `threejs-prototype-developer` (SendMessage nếu còn mở, không thì agent mới kèm đường dẫn project + góp ý) | cùng ngữ cảnh code |
| 5 Export Unity | subagent | `unity-port-engineer` | việc dài; **chỉ một agent dùng Unity MCP tại một thời điểm** |
| Cổng cuối | phiên chính | — | tự chạy lệnh kiểm để không tin báo cáo suông |

Quy tắc chung:
1. **Báo cáo của subagent chỉ là báo cáo.** Trước khi chuyển tiếp cho người dùng, phiên chính kiểm lại bằng lệnh/đường dẫn (file tồn tại, `npm run test:sim`, `offline_parity.mjs`, `check_asset_parity.mjs`).
2. Subagent không ghi `pipeline_state.json`, không đặt `HUMAN_ACCEPTED`, không commit.
3. Không chạy hai subagent cùng ghi vào một thư mục. Bước 1 gồm cả **Feel pass** (spawn + va chạm quay chậm ở tốc độ gốc → `feel_spec.md`). Bước 1 và bước 2 độc lập nên có thể chạy song song (bước 2 cần video chỉ để đối chiếu vai asset, không bắt buộc).
4. Subagent mới chỉ biết prompt: luôn đưa **đường dẫn tuyệt đối**, biến đầu vào, nơi ghi đầu ra, điều kiện dừng, giới hạn, và "báo cáo ≤ 15 dòng".
5. Custom agent chỉ xuất hiện sau khi khởi động lại phiên (Claude Code nạp `.claude/agents/` lúc bắt đầu). Nếu `subagent_type` chưa có thì dùng agent chung (`general-purpose`) với prompt "Đọc `.agents/agents/<tên>.md` và làm theo".

## Mẫu prompt giao việc

### Bước 1: `game-designer-analyst`

```text
Nhiệm vụ: BƯỚC 1 (Video → gameplay_spec + checklist M01). Đọc .agents/skills/game-video-analyst/SKILL.md.
GHI ĐÈ đường dẫn: S = <W>/01_design (không dùng <W>/00_game_design_study).
Workspace: <đường dẫn tuyệt đối GameStudio>
W: <đường dẫn tuyệt đối thư mục game>
Video: <đường dẫn video>
Đầu ra: <W>/01_design/
Dừng khi xong Bước 1 và báo cáo ≤15 dòng.
```

### Bước 3: `threejs-prototype-developer` (dựng mới)

```text
Nhiệm vụ: BƯỚC 3 (dựng three.js sẵn sàng port). Đọc .agents/skills/code-threejs/SKILL.md và references/PORTABILITY.md.
SPEC=<W>/01_design/M01_First_Playable_Level/gameplay_spec.md  (kèm acceptance_checklist.md)
ASSETS=<W>/02_assets/gameplay   (MANIFEST.tsv trong đó)
OUT=<W>/03_threejs   NAME=<Name>
Dừng ở: check:layers + test:sim xanh, demo chạy được. Không commit. Báo cáo ≤15 dòng.
```

### Bước 4: `threejs-prototype-developer` (sửa)

```text
Nhiệm vụ: SỬA theo góp ý (vòng <n>). Project: <W>/03_threejs. Đọc skill code-threejs (chế độ sửa bug / bổ sung từ ảnh).
Góp ý của người dùng (nguyên văn): "<...>"   Ảnh tham chiếu: <đường dẫn nếu có>
Sau khi sửa: test:sim mọi level, cập nhật UNITY_PORTING.md (mục G/H). Không commit. Báo cáo ≤15 dòng.
```

### Bước 5: `unity-port-engineer`

```text
Nhiệm vụ: BƯỚC 5 (export Unity), chế độ <port | sync>. Người dùng đã nghiệm thu (HUMAN_ACCEPTED, three.js commit <hash>).
Đọc .agents/skills/threejs-to-unity/SKILL.md.
THREEJS=<W>/03_threejs   UNITY=<W>/05_unity/<Name>   NAME=<Name>   UNITY_VERSION=<do người dùng chỉ định>
Unity instance: <Name@hash hoặc cổng>   (chỉ một agent dùng MCP tại một thời điểm)
Cổng kiểm: offline_parity.mjs mọi level, biên dịch sạch, check_asset_parity.mjs, ảnh mốc, DebugStepTimed. Không commit. Báo cáo ≤15 dòng.
```
