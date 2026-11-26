---
name: threejs_unity_ready
description: Dựng prototype three.js chạy được từ kịch bản Game Designer (gameplay_spec) và asset đã gom, theo kiến trúc logic-thuần-tách-render để sau này port sang Unity dễ (có trace xác định làm chuẩn đối chiếu). Chỉ dựng bản three.js, không bao gồm bước port. Gọi bằng /threejs_unity_ready.
argument-hint: "SPEC=<kịch bản> ASSETS=<thư mục asset> OUT=<thư mục đầu ra> NAME=<TênGame> [sửa bug | bổ sung từ ảnh tham chiếu]"
---

# threejs_unity_ready (lối vào cho `/`)

Nội dung và công cụ nằm duy nhất ở `.agents/skills/threejs_unity_ready/`. Đọc `.agents/skills/threejs_unity_ready/SKILL.md` rồi làm theo (đường dẫn `references/`, `template/`, `examples/`, `scripts/` tính từ thư mục đó). Đầu vào lấy từ prompt: `$ARGUMENTS`.
