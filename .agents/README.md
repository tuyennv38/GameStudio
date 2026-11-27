# .agents: bộ công cụ mang đi

Toàn bộ skill, subagent, quy tắc và công cụ của GameStudio nằm ở đây. **Mang đi = chép `.agents/` và `AGENTS.md`** sang repo/máy mới, rồi chạy một lệnh:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .agents/install.ps1
```

Lệnh này sinh phần Claude Code cần (các file đó là bản sinh ra, không sửa tay):

| Sinh ra | Từ đâu | Tác dụng |
|---|---|---|
| `.claude/skills/<tên>/SKILL.md` | skill nào có `argument-hint` trong `.agents/skills/<tên>/SKILL.md` | gõ `/<tên>` gọi được skill |
| `.claude/agents/*.md` | `.agents/agents/*.md` | subagent dùng được qua Agent tool |
| `CLAUDE.md` (nếu chưa có) | — | nội dung `@AGENTS.md` |
| `.cursor/agents/*.md` (thêm `-Cursor`) | `.agents/agents/*.md` | con trỏ cho Cursor |

Tuỳ chọn: `-Check` (chỉ kiểm tra, exit 1 nếu lệch; dùng khi muốn chắc `.claude` khớp `.agents`), `-Prune` (xoá lối vào sinh ra mà skill nguồn không còn), `-Root <thư mục>`. Chạy lại bao nhiêu lần cũng được. Sau khi cài, **khởi động lại phiên Claude Code** để nhận subagent mới.

## Nội dung

| Thư mục | Gồm |
|---|---|
| `skills/game_video_to_unity/` | **orchestrator tổng**: video (+xapk) → three.js → nghiệm thu → Unity (cấu trúc thư mục chuẩn, state, script) |
| `skills/game-design-video-analysis/` | bước 1: phân tích video (Designer) |
| `skills/asset-warehouse/` | bước 2 cho game Unity: giải nén, dịch ngược, rip asset |
| `skills/threejs_unity_ready/` | bước 3: dựng three.js sẵn sàng port (PORTABILITY.md) |
| `skills/unity_port_from_threejs/` | bước 5: export sang Unity (parity offline, mẫu view) |
| `skills/game_studio_orchestrator/`, `level-binding`, `unity-gameplay-dev`, `qa-playtest` | quy trình Unity-trước cũ (rip game Unity) |
| `agents/` | subagent: `game-designer-analyst`, `threejs-prototype-developer`, `unity-port-engineer`, và nhóm Unity-trước (`technical-designer`, `unity-gameplay-developer`, `qa-tester`) |
| `rules/` | quy chuẩn kiến trúc Unity (Cursor/Claude đọc khi viết code) |
| `templates/` | mẫu để `install.ps1` sinh lối vào |
| `install.ps1` | cài đặt (xem trên) |

Thêm một skill mới: tạo `skills/<tên>/SKILL.md`; muốn gõ được `/<tên>` thì thêm `argument-hint:` vào frontmatter rồi chạy lại `install.ps1`. Thêm subagent: tạo `agents/<tên>.md` (frontmatter `name`, `description`, `model`; bỏ `tools` để dùng mọi công cụ), chạy lại `install.ps1`.
Công cụ chạy bằng PowerShell 5.1 và Node.js; riêng bước 5 cần .NET SDK cho `offline_parity.mjs`.
