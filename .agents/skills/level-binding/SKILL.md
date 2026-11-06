---
name: level-binding
description: Hồ sơ vai Technical Designer - Bước 3 Binding. Đọc gameplay_spec.md của Game Designer, đối chiếu với kho asset (summarize_level.ps1, ASSET_INDEX, dump.cs) để gắn mỗi phần tử nhìn thấy trên video với asset/transform/tham số gốc, ghi GAP/CONFLICT, xuất BUILD_SPEC.md cho Developer. Không code, không dùng Unity MCP.
---

# Technical Designer: `gameplay_spec` + kho → `BUILD_SPEC`

Đường dẫn trong file này:
- `SL` = `.agents/skills/asset-warehouse/scripts/summarize_level.ps1`
- `M` = `<W>/00_game_design_study/M01_First_Playable_Level` (của Game Designer, chỉ đọc)
- `T` = `<W>/03_technical_design` (thư mục của vai này)

Chạy script bằng lệnh `powershell -NoProfile -ExecutionPolicy Bypass -File <script> ...`.

## Quy tắc

- **Không sửa file trong `M`.** Spec của Designer sai hoặc thiếu thì ghi vào `GAP`/`CONFLICT` của `BUILD_SPEC`, không tự sửa spec.
- **Ảnh:** tối đa 3 ảnh trong `M/screens`, thường là `01_layout_grid.jpg` và 1–2 burst sheet. Chỉ xem khi cần đối chiếu.
- **Kho chỉ đọc qua script và Grep.** Không đọc YAML gốc, không đọc cả `ASSET_INDEX.txt` hay `dump.cs`.
- **Mọi giá trị đều có nguồn:**
  - `DATA <file>/<object>.<field>`: lấy từ kho;
  - `OBS` kèm ảnh: lấy từ spec hoặc ảnh;
  - `INF`: suy luận.
- **Không code, không dùng Unity MCP.**

## Đầu vào

- `M/gameplay_spec.md` và ảnh trong `M/screens`;
- `<W>/00_game_design_study/video_metadata.json` (độ phân giải, hướng màn hình);
- `<W>/GAME_PROFILE.json` và `<W>/LEVEL_CANDIDATES.txt`;
- `<W>/03_unity_project/ASSET_INDEX.txt` (chỉ Grep);
- `<W>/03_unity_project/<ProjectName>/` (kho, đọc qua `SL`) và `ProjectSettings/`;
- `<W>/02_decompiled/il2cpp_dumper/dump.cs` (chỉ Grep).

## Các bước

1. **Tìm nguồn Level 1.**
   - Từ `LEVEL_CANDIDATES.txt`, tóm tắt nhanh 1–3 ứng viên:

     ```text
     SL -Path <file> -NoFields -MaxDepth 3
     ```

   - Nếu level được tạo lúc runtime (json/ScriptableObject trong Resources, prefab level), Grep index theo `Level|Stage|lv_` và từ khóa trong spec.
2. **Tóm tắt đầy đủ** scene/prefab/asset đã chọn:

   ```text
   SL -Path <file> -Deps -OutFile T/level_summary/<name>.txt
   ```

   Đọc bằng Read với `offset`/`limit`, hoặc Grep theo tên object. Prefab con hoặc ScriptableObject quan trọng thì tóm tắt riêng (`-Filter "<regex>"`).
3. **Phần tử:** với mỗi dòng ở mục 1 của spec, ghép:
   - phần tử ↔ GameObject/prefab ↔ sprite/mesh (`@tên`) ↔ transform gốc;
   - camera: ortho size/FOV, vị trí, màu nền;
   - UI: Canvas, anchor (anchor min/max, pivot, offset; chép đúng từ prefab, không đoán).
   - Phần tử bám mép trong spec phải gắn với anchor tương ứng ở prefab gốc. Không có anchor thì ghi `GAP`.
3b. **Bảng gán FX/Animation (BUILD_SPEC §1b):** với mỗi dòng `FX-xx` ở §3b của spec, tìm đúng prefab/clip/particle/Spine/tween gốc:
   - prefab VFX (ParticleSystem), animation clip, Spine skeleton + animation name, text/sprite hiệu ứng, material;
   - `SL -Path <prefab> -Filter "ParticleSystem|Animator|Skeleton"` để lấy `playOnAwake`, duration, loop, start size/lifetime, delay;
   - ghi **ai phát nó** (script gốc nào gọi Play/SetTrigger/SetAnimation, Grep `dump.cs`), để developer biết phải nối ở đâu.
   - Dòng FX không tìm được nguồn gốc thì ghi `GAP`, không để trống.
4. **Tham số:** lấy giá trị serialized (speed, duration, delay...) từ summary và các file setting, đặt cạnh số đo trong spec.
   - Lệch hơn khoảng 10% thì ghi `CONFLICT`, chọn một bên và nêu lý do.
5. **Logic:**
   - Với mỗi MonoBehaviour chính (input, gameplay, win/lose), Grep `class <Name>` trong `dump.cs` (`-A 40`) để lấy field và method.
   - Không có thân hàm thì hành vi suy từ tên method cộng spec, đánh dấu `INF`.
6. **Cấu hình project:**
   - render pipeline lấy từ `ProjectSettings/GraphicsSettings.asset` (`m_CustomRenderPipeline`), nếu khác `GAME_PROFILE` thì ghi `CONFLICT`;
   - input handling;
   - package thực sự cần;
   - Unity version.
7. **Kiểm tra độ phủ trước khi viết xong:** sau khi có danh sách copy (§4), chạy

   ```text
   .agents/skills/level-binding/scripts/check_binding_coverage.ps1 -Warehouse WH -BuildSpec T/BUILD_SPEC.md -Sources <scene/prefab gốc của level> -OutFile T/binding_coverage.txt
   ```

   - `-Sources` phải gồm cả prefab game nạp bằng `Resources.Load` (tutorial, popup...) vì chúng không đi theo tham chiếu GUID từ scene. Tìm bằng Grep `Resources.Load` trong `dump.cs`.
   - Báo cáo có `MISSING` (thiếu hẳn) và `AT RISK` (chỉ được phủ gián tiếp qua prefab gắn script, nhóm theo prefab). Mục AT RISK phải được thêm làm Target tường minh hoặc ghi `GAP`. Có nhiễu từ ads/booster/popup phụ: đọc dòng đánh dấu Dir=D trước, hoặc lọc bằng `-ExcludeRegex`.

   Mọi asset nhìn thấy được mà màn gốc dùng nhưng chưa nằm trong danh sách copy thì phải: (a) thêm vào §4, hoặc (b) ghi `GAP` với lý do loại. Không được để lọt (prefab UI, nút, font, VFX, hạt, art chữ/sprite hiệu ứng, nhân vật phụ, hướng dẫn/tutorial, skeleton/animation...). Chỉ báo cáo "xong" khi báo cáo độ phủ không còn mục chưa giải thích.
8. **Viết `T/BUILD_SPEC.md`** theo mẫu bên dưới. Dừng và báo cáo.

## Mẫu `BUILD_SPEC.md`

```markdown
# M01 BUILD_SPEC
Spec thiết kế: ../00_game_design_study/M01_First_Playable_Level/gameplay_spec.md
Nguồn level: <Assets/...unity|prefab|json> (GUID) | Unity <ver> | <URP/Built-in> | <2D/3D>
Màn hình: <w>x<h> <orientation> (Game view dùng đúng tỉ lệ này) | Camera: <ortho size/FOV, pos, rot, nền>
Package cần cài: <TextMeshPro/DOTween/...> (chỉ cái thực sự cần)
Summary: level_summary/*.txt

## 1. Phần tử
| # | Phần tử (theo spec) | Asset (path / GUID) | Transform gốc (pos/rot/scl) | Component & tham số gốc | Khớp video? (vị trí % ở ảnh grid) | Ghi chú |
## 1b. Bảng gán Animation & FX (mỗi FX-xx của spec §3b một dòng)
| FX | Prefab/clip/Spine/particle gốc (path / GUID) | Tham số gốc (playOnAwake, duration, loop, delay, start size) | Ai phát (Class.method / Animator trigger / Spine anim) | Đo từ video (ms) | Lệch >10%? | Dùng |
## 1c. Layout theo neo (HUD, hàng bám mép)
| Phần tử | Canvas/Anchor min-max, pivot, offset gốc | Neo theo spec (mép + %) | Ghi chú theo 3 aspect (đúng tỉ lệ video, dài hơn, ngắn hơn) |
## 2. Tham số gameplay
| Tham số | Giá trị DATA | Đo từ video | Dùng giá trị | Nguồn |
## 3. Logic & trạng thái
Idle → Input → Action → Impact → Settling → Win / Lose: với mỗi bước, ghi script gốc (Class.method), điều kiện, sự kiện và hiệu ứng.
## 4. Danh sách copy (input cho copy_with_deps.ps1)
- Targets: <path hoặc GUID của prefab, scene, sprite, UI, font, VFX, art hiệu ứng, skeleton/animation...>. Ưu tiên prefab gốc đầy đủ (không chỉ sprite lẻ) để giữ nguyên nối dây.
- Báo cáo độ phủ: `binding_coverage.txt` (không còn mục chưa giải thích).
- Script gốc cần viết lại (GUID | Class | field chính): ... Prefab nào gắn script gốc thì ghi rõ để developer copy cả prefab và gắn lại bằng GUID gốc, không dựng lại.
- Material cần đổi shader: ...
## 5. GAP / CONFLICT
- GAP-1: <thiếu dữ liệu, cách xử lý đề xuất>
- CONFLICT-1: <video khác dữ liệu, chọn bên nào và lý do>
```
