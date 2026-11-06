# Quy Chuẩn Kiến Trúc Unity (Core Guardrails)

Khi viết hoặc sửa code trong dự án, AI Agent tuân thủ các nguyên tắc sau:

## 1. Ràng Buộc Sống Còn (Hard Constraints)
- **Model & Presenter là Pure C#:** Tuyệt đối cấm `using UnityEngine;` và API của Unity (`Mathf`, `GameObject`, `Transform`, `Time`, `Debug.Log`, `Instantiate`, `Coroutine`). Mọi hành vi engine phải ủy quyền qua `IView`.
- **Chống Rò Rỉ Bộ Nhớ (Memory Leak):**
  - Event C# đăng ký ở `OnEnable()` **bắt buộc hủy (`-=`) ở `OnDisable()`**.
  - UI Listeners trong View đăng ký ở `Awake()` **bắt buộc hủy ở `OnDestroy()`**.
- **Tối Ưu Hiệu Năng & Chống Crash:**
  - Hot path (`Update`/`FixedUpdate`/`LateUpdate`/vòng lặp mỗi frame) **0 GC Alloc**: cấm `new` class/array/List, lambda/closure, boxing, LINQ, cộng chuỗi/`$""`, `GetComponent`/`Find*`/`GetComponentsInChildren`, `Instantiate`/`Destroy` (dùng Object Pool), `Physics.Raycast*All` (dùng `NonAlloc`).
  - Cấm `Update()` rỗng hoặc mỗi object một `Update()` khi số lượng lớn (>50) → gom về 1 Manager tick. Ưu tiên event-driven thay vì polling.
  - `Debug.Log` ngoài Editor phải qua wrapper `[Conditional]`; cấm log trong hot path.
  - Chống treo/crash: cấm `while(true)`/vòng lặp không có điều kiện thoát chắc chắn, cấm đệ quy không giới hạn, mọi List/Cache/Pool phải có giới hạn kích thước, `async` phải có try/catch.
  - Cấm `PlayerPrefs.Save()`/ghi file mỗi thao tác (gom lại lưu khi đóng popup hoặc `OnApplicationPause`). Cấm `SceneManager.LoadScene` đồng bộ cho Scene nặng (dùng Async).
- **Đa Nền Tảng & WebGL:**
  - **WebGL đơn luồng:** Cấm `Task.Run`, `Thread`, `Parallel`, `ThreadPool`, `System.Threading.Timer`, `Task.Delay`, `.Wait()`/`.Result`. Bất đồng bộ mặc định dùng Coroutine. Chỉ dùng UniTask khi `Packages/manifest.json` của project đích đã có `com.cysharp.unitask` (kiểm tra trước, không tự cài nếu BUILD_SPEC không yêu cầu); khi đó add reference `UniTask` vào asmdef, truyền `this.GetCancellationTokenOnDestroy()`, dùng `async UniTaskVoid` + `.Forget()` có try/catch. Không dùng `RunOnThreadPool`/`SwitchToThreadPool`, cấm `async void`.
  - Cấm `System.Net`/`HttpClient`/Socket → dùng `UnityWebRequest`. Cấm `System.IO.File` trực tiếp ở Module/Coordinator → đi qua `IStorageService`. Đường dẫn chỉ dùng `Path.Combine` + `Application.persistentDataPath`; `streamingAssetsPath` phải đọc bằng `UnityWebRequest`.
  - **IL2CPP (iOS/WebGL bắt buộc):** Cấm `System.Reflection.Emit`, `dynamic`; type dùng qua reflection/JSON phải có `[Preserve]` hoặc `link.xml`.
  - Code riêng nền tảng (`#if UNITY_ANDROID/IOS/WEBGL`) **chỉ đặt trong Service implementation** (Adapter), luôn có nhánh `#else` để mọi platform đều compile. Native `DllImport("__Internal")` phải bọc `#if (UNITY_IOS || UNITY_WEBGL) && !UNITY_EDITOR`.
  - `using UnityEditor` chỉ ở thư mục `Editor/` hoặc bọc `#if UNITY_EDITOR`. `float.Parse`/`ToString` số phải dùng `CultureInfo.InvariantCulture`. Tên file/asset phân biệt hoa-thường đúng tuyệt đối (iOS/Android/WebGL case-sensitive).
- **Nguyên Tắc Tạo .asmdef (Script-First):** Cấm tạo `.asmdef` trong folder rỗng trước khi có file script `.cs` (tránh Unity đánh dấu "no scripts" và bỏ qua compile). Standalone Editor tools ưu tiên đặt tại `Assets/Editor/` (tự nạp `Assembly-CSharp-Editor`).

## 2. Ranh Giới 5 Tầng Kiến Trúc
- `Assets/Editor/` & `Assets/_Shared/`: Công cụ Editor chung cấp dự án (`Assembly-CSharp-Editor`) và kho dùng chung `_Shared` độc lập 100% (`Shared.Runtime.asmdef`), cấm gọi Services hay Modules.
- `Assets/_Modules/`:
  - `Assets/_Modules/Core/`: Base MVP Framework chứa core abstractions (`IView.cs`, `IPresenter.cs`, `BaseView.cs`, `Modules.Core.asmdef` ref `Shared.Runtime`).
  - `Assets/_Modules/<Feature>/`: Vertical slice tự trị. Model/Presenter Pure C# 100% (cấm `UnityEngine`), View kế thừa `BaseView`. Cấm gọi Services hay Module khác (chỉ phát event qua `IPresenter`).
- `Assets/_Services/`: Hạ tầng dùng chung. Chỉ expose Interface qua `Services.Core.asmdef`, không phụ thuộc Modules hay Coordinators.
- `Assets/_Coordinators/`: Nhạc trưởng điều phối Scene (`Coordinators.Runtime.asmdef` ref `Modules.Core`, `Shared.Runtime`, `Services.Runtime`, Feature runtimes). Đăng ký event ở `OnEnable()`, hủy ở `OnDisable()`.
- `Assets/_ThirdParty/`: Thư viện ngoài (DOTween, Odin...). Bắt buộc có `ThirdParty.asmdef` để cách ly compile-time.
- `Assets/_Game/`: Chứa toàn bộ Art, Scenes, Prefabs, Configs và Gameplay logic riêng của game (trong quy trình khôi phục XAPK, `_Game` chỉ chứa `Scenes/`).

## 3. Quy Trình Làm Tính Năng Mới (Gọn nhẹ & Linh hoạt)
- **Tập trung code & logic:** Ưu tiên hoàn thành tính năng theo kiến trúc MVP/Coordinator mà không bắt buộc phải đọc quá nhiều tài liệu rườm rà.
- **Tài liệu & Test Cases:** **Không bắt buộc** tự động sinh `MODULE.md` hay `TEST_CASES.md` / Unit Test khi làm MVP. Chỉ viết test hoặc tài liệu khi user yêu cầu cụ thể.
