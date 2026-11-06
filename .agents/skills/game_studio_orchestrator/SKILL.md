---
name: game_studio_orchestrator
description: (Cursor) Điều phối pipeline XAPK + video → prototype Unity Level 1. Nội dung chuẩn dùng chung với Claude Code. Kích hoạt bằng /game_studio_orchestrator.
disable-model-invocation: true
---

# Game Studio Orchestrator (Cursor)

Đọc và làm theo `.claude/skills/game_studio_orchestrator/SKILL.md`. Đây là nguồn duy nhất, dùng chung với Claude Code. Quy tắc chung nằm trong `AGENTS.md`.

Khác biệt khi chạy trên Cursor:

| Claude Code | Cursor |
|---|---|
| Agent tool, `subagent_type` | Task tool, `subagent_type` (`game-designer-analyst`, `technical-designer`, `unity-gameplay-developer`; định nghĩa trong `.cursor/agents/`) |
| SendMessage tới agent đang mở | Gọi Task mới, prompt kèm đường dẫn đầu ra của lần trước |
| PowerShell tool / `run_in_background` | Shell tool (chạy nền nếu có) |
