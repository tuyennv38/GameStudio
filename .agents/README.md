# .agents: bộ công cụ mang đi

Toàn bộ skill, subagent, quy tắc và công cụ của GameStudio nằm ở đây. **Mang đi = chép `.agents/` và `AGENTS.md`** sang repo/máy mới, rồi chạy một lệnh:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .agents/install.ps1
```

Lệnh này sinh phần Claude Code, Cursor và Codex cần (các file đó là bản sinh ra, không sửa tay):

| Sinh ra | Từ đâu | Tác dụng |
|---|---|---|
| `.claude/skills/<tên>/SKILL.md` | skill nào có `argument-hint` trong `.agents/skills/<tên>/SKILL.md` | Claude Code: gõ `/<tên>` gọi được skill |
| `.claude/agents/*.md` | `.agents/agents/*.md` | Claude Code: subagent dùng được qua Agent tool |
| `CLAUDE.md` (nếu chưa có) | — | nội dung `@AGENTS.md` |
| `.cursor/agents/*.md` | `.agents/agents/*.md` | Cursor: subagent (con trỏ về `.agents`) |
| `.cursor/rules/*.mdc` | `.agents/rules/*.md` | Cursor: rule tự áp dụng khi sửa `**/*.cs` |
| `.codex/agents/*.toml` | `.agents/agents/*.md` | Codex: subagent (con trỏ về `.agents`) |

**Skill không cần sinh thêm cho Cursor/Codex**: cả hai đọc thẳng `.agents/skills/`. Cursor gọi bằng `/<tên>`, Codex gọi bằng `$<tên>` (hoặc `/skills`). Cả hai cũng tự đọc `AGENTS.md`.

Tuỳ chọn: `-Check` (chỉ kiểm tra, exit 1 nếu lệch; dùng khi muốn chắc `.claude`, `.cursor`, `.codex` khớp `.agents`), `-Prune` (xoá lối vào `.claude/skills` sinh ra mà skill nguồn không còn), `-Root <thư mục>`. `-Cursor` giữ để tương thích, không còn tác dụng. Chạy lại bao nhiêu lần cũng được. Sau khi cài, **khởi động lại phiên** Claude Code/Cursor/Codex để nhận subagent mới.

## Nội dung

| Thư mục | Gồm |
|---|---|
| `skills/clone-game-orchestrator/` | **orchestrator tổng**: video (+xapk) → three.js → nghiệm thu → Unity (cấu trúc thư mục chuẩn, state, script) |
| `skills/game-video-analyst/` | bước 1: phân tích video (Designer) |
| `skills/asset-warehouse/` | bước 2 cho game Unity: giải nén, dịch ngược, rip asset |
| `skills/code-threejs/` | bước 3: dựng three.js sẵn sàng port (PORTABILITY.md) |
| `skills/threejs-to-unity/` | bước 5: export sang Unity (parity offline, mẫu view) |
| `agents/` | subagent: `game-designer-analyst`, `threejs-prototype-developer`, `unity-port-engineer` |
| `rules/` | quy chuẩn kiến trúc Unity (Cursor/Claude đọc khi viết code) |
| `templates/` | mẫu để `install.ps1` sinh lối vào |
| `install.ps1` | cài đặt (xem trên) |

Thêm một skill mới: tạo `skills/<tên>/SKILL.md`; muốn gõ được `/<tên>` thì thêm `argument-hint:` vào frontmatter rồi chạy lại `install.ps1`. Thêm subagent: tạo `agents/<tên>.md` (frontmatter `name`, `description`, `model`; bỏ `tools` để dùng mọi công cụ), chạy lại `install.ps1`.
Công cụ chạy bằng PowerShell 5.1 và Node.js; riêng bước 5 cần .NET SDK cho `offline_parity.mjs`.
