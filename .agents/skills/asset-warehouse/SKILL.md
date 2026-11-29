---
name: asset-warehouse
description: Nhánh B bằng một lệnh script - giải nén .xapk/.apk, dịch ngược IL2CPP, rip asset bằng AssetRipper, lập ASSET_INDEX.txt, GAME_PROFILE.json, LEVEL_CANDIDATES.txt; kèm summarize_level.ps1 để tóm tắt Scene/Prefab mà không đọc YAML. Orchestrator tự chạy, không cần subagent.
argument-hint: "XAPK=<đường dẫn .xapk/.apk> [W=<thư mục game>] [NAME=<TênGame>]"
---

# Asset Warehouse (Nhánh B)

**Bước 0 (bắt buộc): kiểm tra công cụ.** Chạy `powershell -NoProfile -ExecutionPolicy Bypass -File .agents/skills/clone-game-orchestrator/scripts/check_env.ps1 -Skill assets`. Thiếu thì báo người dùng, hoặc thêm `-Install` để tự cài (winget/tải tool; **không bao giờ tự cài Unity Editor**). Exit 1 = còn thiếu: không chạy tiếp cho tới khi đủ.


```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".agents/skills/asset-warehouse/scripts/build_warehouse.ps1" -XapkPath "<file.xapk|apk>" [-GameSlug <slug>] [-ProjectName <Pascal>] [-SkipEnvCheck] [-Force]
```

## Các bước script chạy

Chạy lại thì bỏ qua stage đã xong. `-Force` làm lại toàn bộ (rip sẽ xóa kho cũ).

1. `check_and_install.ps1`: kiểm tra và cài 7-Zip, FFmpeg, Il2CppDumper, Cpp2IL, AssetRipper, Jadx.
2. `extract_xapk.ps1` → `01_extracted/merged_payload` + `extraction_summary.json`.
3. Chạy song song:
   - `run_il2cpp_decompile.ps1` → `02_decompiled/` (`dump.cs`, `cpp2il_out`, `jadx_out`);
   - `run_asset_ripper.ps1` → `03_unity_project/<ProjectName>/` + `ASSET_INDEX.txt` (định dạng `Loại | GUID | Assets/...`).
4. Ghi các file cho Binding:
   - `GAME_PROFILE.json`: Unity version, gợi ý pipeline, 2D/3D, hướng màn hình, plugin, assembly của game;
   - `LEVEL_CANDIDATES.txt`: scene, cùng prefab/asset có tên giống level, kèm kích thước file.

Log chi tiết nằm trong `<W>/logs/<stage>.log`. Khi lỗi, đọc phần cuối log bằng `Get-Content -Tail 30`.

## Tóm tắt Scene/Prefab

```powershell
summarize_level.ps1 -Path <file> [-Filter <regex tên object>] [-MaxDepth N] [-NoFields] [-NoComponents] [-Deps] [-OutFile <txt>]
```

- **Output:** cây object với `pos/rot/scl` (ẩn giá trị mặc định), `+ Component field=value`, `@asset`, `->object`, `[PrefabInstance @x.prefab]`, `~prefab:` (prefab cùng tên trong kho).
- **File không có GameObject** (`.asset`, `.controller`, `.anim`, `.mat`): liệt kê từng document kèm các field scalar.
