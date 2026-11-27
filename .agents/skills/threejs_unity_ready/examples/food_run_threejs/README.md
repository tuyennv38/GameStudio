# Food Run – M01 prototype (three.js)

Bản dựng lại gameplay Level 1 của Food Run bằng three.js, dùng các PNG tách từ XAPK
(`../05_gameplay_assets`). Source được tổ chức để sau này chuyển sang Unity (xem `UNITY_PORTING.md`).

> Đây là prototype **lấy cảm hứng từ video**, không phải bản khôi phục. Game gốc là C++ native
> (không phải Unity), nên không có mesh, animation, âm thanh, level data hay tham số gốc.
> Mọi giá trị (tốc độ, vị trí cổng, cưa, boss…) đến từ `gameplay_spec.md` / `BUILD_SPEC.md`
> với nhãn `OBS`/`INF` (xem `public/assets/FoodRun/Data/level_m01.json`).

## Chạy

```powershell
cd workspace_output/food_run/06_threejs
npm install        # đã cài sẵn three + vite
npm run dev        # http://localhost:5173
```

- Kéo ngang một ngón/chuột để điều khiển nhóm. Chạm đầu tiên bắt đầu chạy.
- `?autoplay=1`: autopilot tự chơi (chỉ để kiểm thử). `?aspect=9:16|9:20|9:21|free` hoặc nút ở thanh dưới.
- `npm run test:sim`: mô phỏng gameplay không cần trình duyệt (chứng minh `src/gameplay` không phụ thuộc three.js).
- Console: `window.__game` (trạng thái), `window.__bus` (sự kiện).

## Chỉnh theo video và phản hồi (mới nhất)

### Đợt chỉnh mới nhất (nhảy parabol, bột dẻo, độ khó, ×2.5)

- **Nhảy qua khe theo từng đơn vị (parabol):** quay lại kiểu demo đầu. Quyết định cất cánh vẫn chung cả nhóm (không đơn vị nào tự rơi), nhưng **mỗi đơn vị bay đúng cung parabol theo z của chính nó**: đơn vị đầu lên dốc, bay và chạm nền trước, các đơn vị phía sau nối tiếp thành dòng. Điểm quyết định là lúc **đầu đàn** chạm bệ (`GameController._checkGaps`); nhóm tiếp đất xong khi đơn vị cuối chạm (`_rearOz`). View lấy `level.jumpState(gap, wz)` theo z từng đơn vị (`CrowdView.update`).
- **Dạt ra thành = bột dẻo (`GameConfig.crowd.dough`, `Crowd._knead`):** nhóm bị đẩy sát thành thì phần thừa không cuộn vào nhau nữa; khối **hẹp lại và dài ra** (đơn vị xô lên hai đầu theo z, vẫn giữ khoảng cách lưới nên không chồng lên nhau) và **giữ nguyên hình đó** khi kéo ra giữa (chỉ hẹp thêm, không tự phồng lại, tối thiểu `minWidth` 50% bề rộng gốc). Qua cổng thì nhào lại thành khối tròn. Cách làm: thu hẹp dải lưới lục giác (`rho`) rồi gán lại ô cho đơn vị, nên số lượng và khoảng cách giữ nguyên. `wallSpread` cũ đã bỏ.
- **Kéo ngang ×2.5 mặc định:** `input.defaultIndex 20` (bậc 0,5 → 3,0 vẫn chỉnh được bằng nút ± ở hai góc). Đổi `storageKey` sang `v3` để giá trị cũ ×1 đã lưu không ghi đè mặc định mới.
- **Số ngẫu nhiên mỗi lần chơi, độ khó tương đương (`GameConfig.difficulty`, `LevelModel.vary`):** mỗi lần reset: một hệ số chung f ∈ [0,85; 1,15] nhân cho số của boss, hp các tấm chắn và các cổng `+N` (cổng `×N` giữ nguyên), cộng thêm ±6% riêng cho boss/từng tấm chắn. Vì crowd và boss co giãn cùng nhau nên độ khó trung bình không đổi. View dựng lại số trên cổng/chắn qua sự kiện `level:varied`.
- **Thua quá 3 lần thì dễ hơn:** `GameController.losses` đếm số lần thua liên tiếp ở level hiện tại (về 0 khi thắng hoặc đổi level). Từ lần chơi thứ 4 (`easyAfterLosses 3`) số boss, hp chắn và mức cưa cắt nhân 0,7 (−30%) cho tới khi thắng.
- **3000 đơn vị:** mở `?stress=3000` (level 2). **Kích thước đơn vị giữ nguyên 0,5 từ ~40 con trở lên ở mọi level, không nhỏ thêm** (Level 2: sàn 0,2 → 0,5 trong `level_m02.json`, đã bỏ `hold`): khối chỉ dài ra theo z (~85 m ở 3000 con), lưới lục giác mở rộng tới ±320 hàng. `CrowdView` nâng `CAPACITY` lên 4600. Đo trên Intel UHD 730, canvas 412×915, 3000 con cỡ 0,5: GPU ≈1,9 ms (đơn vị chiếm ≈1,4 ms, đo bằng timer query), CPU `__step` ≈1,4 ms, tổng ≈3,5 ms/khung. Đo bằng readPixels đồng bộ hoặc rAF trong panel preview của app bị kẹt ở 16,7 ms / 15 Hz nên không dùng được. Thanh dev hiện fps/số đơn vị; `window.__perf`.
- **Camera bám đầu đàn (`crowd.headMax 2.5`, `Crowd._relayout`):** vị trí nhóm (thứ camera bám, và cũng là điểm chạm cổng/cưa/boss/đích) là **đầu** của khối, không còn là tâm. Khối nào có đầu vượt `headMax` phía trước thì trượt lùi ra sau, nên 3000 con kéo dài ra đằng sau như đoàn tàu, đầu luôn ở trong khung hình. Khối nhỏ (dưới ~100 con) không đổi. Gán ô theo **thứ hạng vị trí** (con đứng trước nhận ô trước nhất) chứ không theo thứ tự mảng, nên khi có con chết các con khác chỉ nhích nhẹ, không chạy từ đuôi lên đầu (lỗi cũ làm đầu đàn tụt tới 21 m so với camera; giờ tối đa ~1,8 m, chỉ lúc boss ăn thẳng vào đầu đàn). Nhãn số đặt sát đầu; vùng nhảy lấy bề rộng ngang đường thay vì bán kính cả khối.
- **Bị chém thì để lại lỗ, gom lại sau (`crowd.gatherDelay/gatherMax/gatherRate/gatherTime`, `Crowd.remove/update`):** các con bị cưa/boss/chắn chém biến mất ngay tại chỗ chạm (hiệu ứng tan 0,22 s mượt, không bật lại), các con còn lại **đứng yên**, không lao vào lỗ nữa (trước đó đàn chạy vào lưỡi cưa rồi bị chém tiếp nên nháy vào ra). Sau `gatherDelay` 0,7 s kể từ nhát chém cuối (tối đa `gatherMax` 2,5 s) khối mới gom lại **từ từ** (`gatherRate` 2,5/s, ~2 s). Cổng (thêm con) vẫn dựng lại ngay. Hệ quả: đàn ở lại trong vùng cưa lâu hơn nên autopilot thắng với ít con hơn (~35%); chỉnh độ khó bằng `gatherDelay`.
- **Va chạm và biến mất có cảm giác (táo, cưa, chắn):** (1) lỗi gốc: sprite quả táo vẽ đè lên các con sát nó (sắp xếp trong suốt theo tâm object) nên con chạm táo biến mất không thấy; nay `CrowdView.mesh.renderOrder = 3` luôn vẽ đàn trên táo, và **đầu đàn** (không phải tâm) dừng cách táo `fight.stopGap` (`GameController._checkBoss`). (2) Mỗi con chết có kiểu biến mất theo nguyên nhân (`CrowdView._kill`, sự kiện `unit:killed` có thêm `src`): **boss** → nhảy chồm vào táo (so le ≤0,1 s, tăng tốc), dẹt lại trên táo rồi nổ vài hạt (`FxSystem.pop`); **cưa** → bị cắt tại chỗ (nhỏ lại và mờ trong ~0,16 s), các con bên cạnh đứng yên nên lưỡi cưa để lại **một vết khuyết đúng hình lưỡi** như video, vùng cắt khớp với lưỡi vẽ (`saw.killScale 1.15`, 1.3 làm autopilot thua ~20%); **chắn** → bị hất lên/tới trước; **rơi** như cũ. (3) Táo phản ứng mỗi đợt chạm (`boss:hit`: bóp ngang/dẹt xuống + rung nhẹ, `BossView`). Số hạt giới hạn mỗi khung và tổng (200) để đàn lớn không làm tràn.
- **Spawn nở bọt (`juice.foam`, `FxSystem.foam`, `crowd.bloom*/push*/spawnFade`):** theo 3 khung tham chiếu của bạn (đàn 36 lúc chớm sinh, đàn 36 đã ổn định, đàn 72 lúc đang nở). Phân tích: (1) lúc qua cổng có một **đám mây trắng hạt (sương/bọt)** phủ khoảng 60% phần giữa đàn, các con mới ở rìa **nhạt màu và hơi trong**, các con đã ổn định thì cam đặc; (2) sau đó mây mỏng dần trong ~0,5 s, đội hình nở từ tâm ra rìa; (3) cuối cùng chỉ còn đàn cam đặc, không còn mây. Cách làm: 3 lớp mây (texture canvas sinh bằng code, nhiễu hạt, xoay chậm, nở nhanh rồi mỏng dần) + ~36 bọt nhỏ nảy lên (easeOutBack) rồi trôi ra; đơn vị mới sinh nở **chậm hơn bản cũ** (`spawnFade` 0,125 → 0,32 s, `ripple` 0,05 → 0,14 s, `bloomRate` 22 → 11, `pushRate` 20 → 10), bắt đầu trong 35% và nhạt dần về cam. Tắt bằng `juice.foam.on = false` (về dust cũ). Đàn quá dài thì mây đặt ở phần đang nhìn thấy.
- **Cỡ đơn vị theo tiến độ chạy, không theo số lượng (`crowd.fixedSize`, `Crowd.sizeT`, `GameController._updateSize`):** đứng chờ ở cỡ 1,5; sau lần drag đầu tiên đàn **nhỏ dần mượt (smoothstep) trên quãng chạy tới cổng đầu tiên** (z 0 → z cổng 1) xuống `unitSize.floor` (0,5), và từ cổng đầu tiên trở đi **mọi con cùng một cỡ 0,5 suốt màn**, qua cổng hay chết bớt cũng không đổi. `?stress=N` dùng thẳng cỡ cuối (`fixedSizeT`). Tắt bằng `fixedSize: false` (về kiểu nhỏ dần theo số lượng cũ).
- **Đánh táo: số, food và camera đồng bộ (`Crowd.remove({close})`, `crowd.closeRate`):** lỗi cũ là chém để lại lỗ (gom chậm) cũng áp dụng cho boss, nên mỗi nhịp 40 con đầu đàn chết thì đầu đàn tụt dần ra sau camera (đàn dài), số vẫn chạy mà không thấy con nào lao vào. Nay khi boss/chắn chém, **đàn khép lại ngay** (con phía sau bước lên, `closeRate` 16/s) nên **kẻ tấn công luôn là hàng đầu, cách táo ~1–3 m, ngay trong khung hình** (đo L2: đầu đàn tụt tối đa 0,15 m; nạn nhân cách đầu ≤1,3 m). Số trên đầu đàn và số của táo **chạy theo các con thực sự chạm táo** (làm mượt ~0,1–0,2 s, `CrowdView.shownCnt`, `BossView.shownHp`) thay vì tụt ngay lúc tính. Cưa vẫn để lại lỗ như video.
- **Nhảy theo khung tham chiếu (bánh quế nhảy qua hàng cưa):** quan sát: cả **khối** lên cùng lúc, giữ nguyên hình (các hàng chỉ lệch nhau chút ít, hàng đầu lên trước), cao ≈1–2 cỡ đơn vị, **mỗi con trên không có bóng riêng dưới đất**, và khối **không bị bóp** khi bay trên hàng cưa. Đã làm: (1) pha nhảy của mỗi con = z nhóm + `oz × jump.lag` (0,35) nên khối cùng bay, hàng đầu lên/hạ trước nhưng không bị kéo dãn dọc (`GameConfig.jump.lag`; cất cánh khi đầu đàn chạm bệ, hạ cánh khi hàng cuối chạm); (2) bóng riêng từng con (InstancedMesh phẳng, nhỏ lại khi con bay cao, không vẽ trên khe) – `CrowdView.unitShadows`; (3) hiệu ứng bóp ngang của hàng cưa (`crowd:squash`) chỉ còn khi nhóm chạy xuyên qua cưa, không bóp khi đang nhảy qua (trước đó khối bị bóp thành cột hẹp đúng lúc ở trên hàng cưa).
- **Gom lại cục bộ, không xáo trộn (`Crowd._compactStep`, `crowd.gatherStep/gatherRate`):** lỗi cũ: sau lỗ do cưa/rơi khe, bước gom gán lại ô cho **cả đàn** theo thứ hạng vị trí nên mọi con đều trôi lệch (trung vị dịch ~1,5–2 m) – nhìn như xáo trộn, hay gặp ngay sau khi nhảy qua hàng cưa. Nay mỗi con giữ một ô lưới (`unit.slot`); chờ `gatherDelay` rồi cứ `gatherStep` 0,07 s **mỗi lỗ kéo con hàng xóm phía ngoài vào đúng 1 ô**, lỗ chạy dần ra rìa rồi biến mất; con ở xa lỗ **đứng yên hoàn toàn**. Khi không còn lỗ nào nhích được thì dừng, không kéo con từ đầu kia qua để làm tròn lại đội hình. Đo: lỗ 14–17 con → chỉ 8–28 con nhích >0,3 m, không con nào >2 m (cũ: 100% con nhích, trung vị ~1,5–2 m). Cổng/độ ép tường/đổi cỡ vẫn dựng lại ô cả đàn như trước.
- **Hết xáo trộn khi kéo qua lại và ép vào thành (`Crowd._knead/_assign`, `dough.squeezeRate`):** đo bằng kịch bản kéo sin giữa hai thành: cũ ~17–26 lần dựng lại ô mỗi lượt, các con hàng xóm **đổi chỗ trái/phải** (tới ~1 lần/khung) và có con **bị ném ngang qua cả đàn trong 1 khung (0,8–1,6 m)**. Ba nguyên nhân: (1) mỗi khung ép là một lần dựng lại; (2) gán ô theo thứ tự hàng làm con đầu hàng bị chuyển sang cuối hàng trước; (3) lệch thành làm các con dồn sát nhau rồi bung ra. Nay: dựng lại chỉ khi **số cột lưới đổi** thật; độ ép giảm dần `squeezeRate` 0,9/s; gán ô theo **hàng z rồi theo x trong hàng** (`_assign`); đàn trượt khỏi thành như **một khối cứng** (mọi con dịch cùng `cx`), `pressRate` 14. Kết quả: 3–5 lần dựng lại, **0 lần đổi chỗ**, dịch tương đối tối đa 0,18–0,32 m/khung (có test #8).
- **Khối bị ép có viền tròn, không vuông thành sắc cạnh (`Crowd._relayout`):** trước đây ép = giới hạn **dải cột** của lưới nên khối thành hình chữ nhật, góc nhọn. Nay các ô của khối bị ép là những điểm lưới nằm trong **một hình elip cùng diện tích** (bán trục x × `rho`, bán trục z ÷ `rho`) nên cả khối **tròn mượt, hai đầu bo tròn** và vẫn hẹp-dài hơn khi ép; thành đường vẫn cắt khối ở mép đường. Dựng lại ô theo bước `rho` ~0,04 để các con chảy dần.
- **Level 3 (M03, tối đa 5000 đơn vị):** `public/assets/FoodRun/Data/level_m03.json` (INF, tự thiết kế): chuỗi cổng (`×3`, `×4`, `×5`, `+1000`...) đưa nhóm chạm trần **5000** ở hai đoạn (z≈64 và z≈178); boss 2000 (đánh 100/nhịp); tấm chắn 300/1000/2500; cỡ đơn vị cố định 0,5. Chơi xong Level 2 bấm **NEXT LEVEL** sang Level 3; sau Level 3 quay về Level 1. Để chứa 5000 con (khối dài ~140 m, kể cả khi bị ép thành elip hẹp) lưới lục giác mở rộng tới ±600 hàng, `CrowdView.CAPACITY` 6800. Đo (Intel UHD 730, canvas 412×915, 5000 con): GPU ≈0,9 ms (đơn vị ≈0,35 ms), `CrowdView.update` ≈1,3 ms, `render` (CPU) ≈1,5 ms, game tick ≈0,1 ms, dựng lại ô khi ép thành ≈1 ms; tổng ≈3–4 ms/khung trên máy này (điện thoại chậm hơn vài lần, cần thử máy thật). `?stress=5000&level=3` để thử nhanh; `npm run test:sim3` sinh `tools/trace_m03_seed1.txt`. Autopilot thắng Level 3 và chạm trần 5000.
- **Level 3 đường rộng gấp đôi (`roadHalfWidth` 6,4, `cameraScale` 1,9):** giữ nguyên cỡ item 0,5 nhưng vùng trái/phải rộng hơn nên 5000 con **trải ngang** thay vì xếp thành một cột dài: khối **~11,9 m ngang × ~67 m dài** (trước: 5,5 × 140 m). Camera lùi/nâng theo `level.cameraScale` (dữ liệu level, mặc định 1; `Stage.camScale`, chuyển mượt khi đổi level) để thấy trọn bề ngang; item trên màn hình nhỏ đi theo tỉ lệ nhưng cỡ thế giới không đổi. Dữ liệu level 3 đã co giãn theo bề ngang: cổng, tấm chắn và đường chạy theo `roadHalfWidth`; cưa tuần tra biên độ ×2, hàng cưa 12 lưỡi, bệ nhảy ×2. **Level 2 cũng rộng hơn** (`roadHalfWidth` 4,8 = ×1,5, `cameraScale` 1,45; 2000 con trải ~8,5 m ngang × ~37 m dài, cưa ×1,5 biên độ, hàng cưa 9 lưỡi, bệ nhảy ×1,5). Muốn level khác rộng hơn: đặt `roadHalfWidth` + `cameraScale` trong file level.
- Kiểm thử: `npm run test:features` (dough, độ khó, 3000 đơn vị). `test:sim`/`test:sim2` dùng `--fixed` (số gốc của file level) để trace đối chiếu Unity ổn định; bỏ `--fixed` để mô phỏng với số ngẫu nhiên.
- **Unity chưa đồng bộ** các thay đổi này (xem `unity_port_from_threejs`): nhảy theo z từng đơn vị, `_knead`/lattice strip, `vary`, `losses`. Trace `--fixed` đã sinh lại.

- **Sinh đơn vị qua cổng:** đối chiếu video (burst 20 fps): một vệt sáng trắng phủ cả nhóm trong ~100 ms và đội hình mới đầy đủ sau ~150 ms. Bản dựng: đơn vị mới sinh ở tâm, trễ ngẫu nhiên ≤ 30 ms, trào ra với `bloomRate 22`; đơn vị cũ bị đẩy ra cùng nhịp (`pushRate 20` trong 0,3 s); hiệu ứng mờ/nở `spawnFade 0,1 s`; vệt sáng phủ cả đội hình (`FxSystem.dust` theo `formationRadius`).
- **Cảm giác sinh (game feel):** mô tả đầy đủ + công thức ở `../00_game_design_study/M01_First_Playable_Level/spawn_spec.md`. Phần OBS lấy từ video quay chậm; phần INF (gợn sóng ≤ 50 ms, nảy 13%, nhãn số phóng ×1,4, sáng cộng mềm) chỉnh ở `GameConfig.juice` (đặt 0 để có bản giống video thuần).
- **Kéo ngang:** nhóm bám theo ngón nhanh hơn ~15% (`run.followSmooth` 0,10 → 0,087 s).
- **Nhảy qua khe/bệ dốc (đã thay bằng cung parabol theo từng đơn vị, xem đợt chỉnh mới nhất):** **cả nhóm** lên bệ cùng lúc: khi tâm nhóm tới bệ và nằm trên bệ (lề nửa bán kính nhóm), mọi đơn vị cùng cất cánh, bay chung một cung cầu vồng theo z của nhóm (không có đơn vị nào tự rơi/lộn) và cùng chạm đất một lúc. Tâm nhóm trượt bệ thì không ai nhảy, đơn vị nào vào khe sẽ rơi. Không làm mượt riêng từng đơn vị.
- **Cỡ đơn vị:** thu nhỏ theo số lượng đến sàn `unitSize.floor` của level (Level 1: 0,5, đúng cỡ lúc 39 con trong video) rồi giữ nguyên, không nhỏ dần nữa. Level 2 sàn 0,2 và chỉ nhỏ thêm khi quá `hold` 900 con để khối không tràn đường (`Crowd.unitSize`, dữ liệu trong `level_m0N.json`).
- **Khối lớn lấp kín làn:** khối nở ngang tới sát hai mép đường (chừa `crowd.minSteer` 0,4 m để vẫn lái trái/phải chọn cổng được), đơn vị thừa mới dàn dài ra theo chiều sâu (z). Tâm nhóm bị kẹp theo bề rộng thật của khối (`Crowd.packHalfWidth`, `GameController.clampX`) nên không đơn vị nào lan ra ngoài mép đường.
- **Dạt sát tường (đã thay bằng bột dẻo, xem đợt chỉnh mới nhất):** khi tâm nhóm bị đẩy sát mép đường, đơn vị lẽ ra ra ngoài mép được ép vào tường và trượt về phía trước (`wallSpread`), đội hình dàn thành hình nêm lên trên thay vì giữ hình tròn (`Crowd.update(dt, groupX)`).
- **Độ nhạy kéo:** hai nút tròn ở hai góc trên màn hình: "−" (trái) giảm, "+" (phải) tăng độ nhạy của tay/chuột (hệ số 0,5 → 3, mỗi lần bấm đổi 0,1, các bước trong `GameConfig.input.sensitivityLevels`, mặc định ×1). Nhãn ở giữa hiện hệ số hiện tại; lựa chọn được nhớ (localStorage). Hệ số 1 = kéo hết bề ngang màn hình đi hết bề rộng đường. Nút không làm game bắt đầu chạy và không điều khiển đội (`Hud.buildSensitivity`, `PointerInput.stepSensitivity`). Biểu tượng bánh răng dời xuống dưới nút "−".
- **Điều khiển kéo thả tương đối:** nhấn giữ ở đâu mà không kéo thì nhóm đứng yên; chỉ khi kéo nhóm mới di chuyển theo độ dịch (`PointerInput`, `sync`, `reset`).
- **Màu đường:** sáng lóa (`roadStripe #f2f9ff`, `fog #f4faff`, `pillar #a8cdff`).
- **Hình dạng khối khi spawn:** lưới lục giác (`crowd.rowDz 0.9`, `depthStretch 1.0`, `packing 0.85`) đo theo video: 39 đơn vị ≈ 6 x 4.4 bề ngang đơn vị, các hàng chồng ~30% theo chiều sâu.
- Các trace (`trace_seed1.txt`, `trace_m02_seed1.txt`) đã sinh lại vì những thay đổi này ảnh hưởng vị trí đơn vị.

## Level 2 (M02, tối đa 2000 đơn vị; Level 3 xem mục "Level 3" phía trên)

- Dữ liệu `public/assets/FoodRun/Data/level_m02.json` (INF, tự thiết kế vì không có dữ liệu gốc): chuỗi cổng nhân (`×3`, `×4`, `×5`, `×2`) đưa nhóm chạm trần **2000** ở hai đoạn (z≈112 và z≈178); boss 800 (đánh 40/nhịp); tấm chắn 100/350/900.
- Chơi xong Level 1 (màn Win) bấm **NEXT LEVEL** để sang Level 2; sau Level 2 bấm lại thì quay về Level 1. Thua thì TRY AGAIN chơi lại đúng level đang chơi.
- 2000 đơn vị vẽ bằng một `InstancedMesh` (sắp xếp từ xa đến gần mỗi khung hình), mô phỏng mất ~0,1 ms mỗi bước. Trần số lượng là `maxCount` trong file level; kích thước đơn vị thu nhỏ tới `unitSizeMin` để vừa bề ngang đường.
- `npm run test:sim2` tạo `tools/trace_m02_seed1.txt` (tự động chơi thắng, đạt 2000).

## Luồng chơi đã dựng (M01)

Idle (gợi ý "DRAG TO MOVE", bánh răng) → chạy tự động, kéo ngang → 5 hàng cổng `+N`/`×N` (mỗi hàng ăn một làn)
→ **bệ nhảy cam (jump pad) + đoạn đường đứt**: đơn vị nào đứng lên bệ thì bật qua khoảng đứt sang cầu kế tiếp, đơn vị đứng ngoài bệ rơi xuống và mất
→ cưa tuần tra nằm dẹt trên đường (cắt theo nhịp 125 ms) → boss táo (phóng to, cười → giận → hoảng, trừ 1–1 mỗi 125 ms, vỡ 40 mảnh)
→ bệ dốc thứ hai bên trái + hàng cưa chắn → vạch đích → **đường cầu vồng phẳng với 3 tấm chắn hạng #20/#19/#18**: nhóm húc vào, tấm chắn vỡ đôi bay ra hai bên (mỗi tấm tốn 5/10/15 đơn vị; không đủ thì nhóm bị dùng hết ở tấm đó) → khoai tây chiên + "+300", nhóm thành xu
→ thẻ **Level 1 COMPLETED!** (gauge 30%, bộ đếm xu, NEXT LEVEL chỉ hiển thị).
Thua khi nhóm về 0 → 0,4 s → "EVERYONE DIED." + TRY AGAIN (restart).

## Cấu trúc

```text
public/assets/FoodRun/
  Art/{Characters,Obstacles,UI,Fx,Util,Font}/*.png   copy từ ../05_gameplay_assets (MANIFEST.tsv: id gốc, nguồn)
  Data/level_m01.json                                 dữ liệu level (cổng, cưa, boss, đích, cầu thang)
src/
  config/GameConfig.js     hằng số chỉnh được + đường dẫn sprite       ↔ ScriptableObject GameConfig
  core/                    EventBus, Coords, Input (Pointer/Autopilot) ↔ C# events, IGameInput
  gameplay/                LUẬT CHƠI THUẦN, không import three.js      ↔ C# thuần (model) + GameController
    Crowd.js  LevelModel.js  GameController.js
  view/                    render three.js (sprite, mesh, camera)       ↔ MonoBehaviour/Prefab
  ui/Hud.js                HUD DOM anchor theo %                        ↔ Canvas + RectTransform anchors
  dev/DevBar.js            tiện ích dev
tools/simulate.mjs         mô phỏng headless
```

## Bổ sung từ ảnh tham chiếu của bạn

- Lưỡi cưa nằm dẹt trên mặt đường và **tự xoay ngược chiều kim đồng hồ** (`GameConfig.saw.spin`, rad/s).
- Bệ nhảy là **dốc thấp nghiêng ~30°** (`jump.rampAngleDeg`): đơn vị trượt lên dốc rồi bay ra theo đúng góc dốc (cung parabol tiếp tuyến), co lại khi lên dốc, giãn khi rời bệ, co khi hạ cánh.
- Cuối màn là đường cầu vồng + tấm chắn vỡ đôi, thay cho cầu thang (`runway` trong `level_m01.json`; số tiền hạng và hp tấm chắn là INF).
- Qua cổng `+N`/`×N`: đơn vị mới sinh ra **từ giữa nhóm rồi tràn ra** vị trí của chúng (`GameConfig.crowd.bloom*`), kèm hiệu ứng nở to dần.
- Đơn vị đang bay qua đoạn đứt **miễn nhiễm với lưỡi cưa** đặt trong đoạn đó (`gap_saw` trong `level_m01.json`).
- Đoạn đường đứt (nền xanh) + bệ nhảy cam/hồng có 3 mũi tên trắng; vị trí, kích thước, độ cao nhảy là INF (`level_m01.json` → `gaps`). Spec/BUILD_SPEC cũ chưa có phần tử này.

## Những gì KHÔNG có / cần bạn quyết định

- Burger mặc định dùng `burger_unit_c` (tròn, vẻ mặt hoảng) vì chưa có PNG "cười má hồng" như video; đổi ở `GameConfig.sprites.burger`.
- Boss: `apple_boss_a` = giận, `apple_boss_b` = hoảng (chưa phân biệt chắc, GAP-10).
- Xu: dựng bằng vòng tròn trắng tô đỏ + số "1" (xu PNG gốc là vàng chữ "$").
- Không có: âm thanh, mô hình 3D, animation gốc, đường/cổng/cầu thang gốc (dựng bằng code), quy tắc ra % gauge, level 2+.
- Chưa đối chiếu theo khung hình với video (chưa chạy qa/phase sheet). Chưa kiểm hit-stop/cảm giác chơi.
