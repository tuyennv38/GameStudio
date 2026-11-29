# Kiểm chứng bản Unity

Ba tầng, từ rẻ đến đắt. Ghi kết quả vào báo cáo; không viết "khớp" cho phần chưa so.

## 1. Offline (không cần mở Unity): parity bằng .NET

```powershell
node <skill>/scripts/offline_parity.mjs `
  --scripts "<Unity>/Assets/<NAME>/Scripts" --data "<Unity>/Assets/<NAME>/Data" --tests "<Unity>/Assets/<NAME>/Tests" `
  --levels level_m01.json:trace_seed1.txt,level_m02.json:trace_m02_seed1.txt
```

- Cần .NET SDK (`dotnet`). Biên dịch riêng các file thuần (Core/Config/Gameplay không dùng Unity) + `AutopilotInput` + chính `ParityTest.Replay` và `StubInput`, nên kết quả giống bài test trong Editor.
- Đầu ra mỗi level: `L<n> PARITY OK js=<dòng> cs=<dòng> diffs=0`, hoặc `MISMATCH` kèm 5 dòng đầu lệch (`js:` vs `cs:`). Exit 0 chỉ khi mọi level khớp.
- Dùng khi: Unity đang biên dịch/reload, cầu MCP mất, hoặc muốn kiểm nhanh sau mỗi sửa logic.
- Lỗi "UnityEngine not found" nghĩa là file thuần đang dùng kiểu Unity: tách ra.

## 2. Trong Editor qua MCP

Luôn `unity_instance` rõ ràng; kiểm `Application.dataPath` chứa đúng project trước khi làm gì khác.

- Biên dịch: `refresh_unity (mode=force, scope=all, compile=request, wait_for_ready=true)`, rồi `read_console types=[error]`. Lỗi biên dịch hiện ở đây, không phải ở `execute_code`.
- Parity: `execute_code` → `<NAME>.ParityTest.Run(1)` / `Run(2)`.
- `execute_code` dùng CodeDom (C# 6): không `dynamic`, tránh `Object` mơ hồ; phản chiếu (`GetField("_hud", NonPublic|Instance)`) để chạm private khi cần kiểm.
- Vào/thoát Play làm nạp lại domain: cầu MCP có thể rớt vài giây, tên instance đổi (`Name@hash` → `unity@hash`). Gọi lại sau một nhịp; xác nhận bằng `Application.dataPath`.
- Editor giảm tốc khi mất focus: dùng `Bootstrap.Debug*` (bước cố định 60 Hz) thay vì chờ khung hình thật.
- Đo hiệu năng: `Bootstrap.DebugStepTimed(dt, double[10])` → ms theo hệ (gameplay / world / crowd / boss+fx / hud) và byte quản lý (`GetMonoUsedSizeLong`). Tách khung "đứng yên" và "đổi số"; mục tiêu: khung đứng yên ≈ 0 KB, khung đổi số ≈ 1–2 ms, không khung nào > 8 ms trong lượt chơi.
- Ảnh chụp: `manage_camera screenshot capture_source=game_view` rồi Read file ảnh. Kích thước Game view của Editor có thể lệch tỉ lệ (HUD co ở giữa, tỉ lệ méo): đó là cửa sổ Editor, trên khung dọc/thiết bị không bị.
- Kiểm input không giả lập được: dùng `PointerInput.Feed` + `GameController.Tick` trong một bài test nhỏ (`Enabled=false`), so với số đo của bản three.js.

## 3. Khi cầu MCP mất

1. Thử lại lệnh nhẹ (`execute_code` trả `dataPath`). 2. Chạy tầng 1 (offline). 3. Nếu cần hình ảnh/biên dịch, nhờ người dùng bật lại MCP for Unity (Stdio, 6400) rồi tiếp tục. Không tự sang project Unity khác.

## 4. Kiểm asset giống three.js

`node .agents/skills/clone-game-orchestrator/scripts/check_asset_parity.mjs --threejs-art <three.js>/public/assets/<Name>/Art --unity-art <Unity>/Assets/<Name>/Art --config <three.js>/src/config/GameConfig.js` → `ASSET PARITY OK` (cùng PNG từng byte). Đây là một phần của Cổng cuối trong quy trình `clone-game-orchestrator`.

## 5. Kiểm sau cùng

- `git status`: không có `Assets/Screenshots`, không có file test-runner sinh tự động (`PerformanceTestRun*`) — đã ignore.
- Đặt lại `Autoplay=false`, `Seed=-1`, lưu scene.
- Báo cáo ghi rõ: parity (tầng 1 + 2), ảnh đã xem, số đo hiệu năng, phần chưa kiểm (chạm thật, Android, âm thanh).
