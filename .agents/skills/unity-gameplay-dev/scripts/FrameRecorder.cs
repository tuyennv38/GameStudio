// FrameRecorder.cs - generic fixed-step frame recorder for Play mode (no dependency on game code).
// Purpose: record the playable at an exact 10 fps game-time grid (1 frame = 100 ms) so each phase can be compared 1:1 with a video burst
//          (see .agents/skills/game-design-video-analysis/scripts/make_phase_sheets.ps1).
//
// Install : copy to <UnityProject>/Assets/Scripts/FrameRecorder.cs (runtime folder, NOT Editor) - delete it again after the session if unwanted.
// Use (game code, test driver or Unity MCP execute_code while in Play mode):
//     GameStudio.FrameRecorder.Begin();                          // default dir <ProjectRoot>/Captures/rec_yyyyMMdd_HHmmss, 10 fps, jpg q85
//     GameStudio.FrameRecorder.Begin("Captures/rec_run2", 10);   // relative paths are resolved against the project root (outside Assets)
//     GameStudio.FrameRecorder.Mark("DRAG_PRESS swap1");         // appends "f=<frame> t=<s> game_t=<s> <text>" to <dir>/rec_log.txt
//     GameStudio.FrameRecorder.Stop();                           // Time.captureFramerate = 0, writes FINISH line, removes the helper object
// Output : <dir>/f_00000.jpg, f_00001.jpg, ...  and <dir>/rec_log.txt (same line format as the previous FloatyCats recording).
//          t = frame * 0.1 s (rec time); game_t = Time.timeSinceLevelLoad at the Mark call.
// Notes  : Time.captureFramerate makes game time advance exactly 1/fps per rendered frame (the editor runs slower than real time while recording).
//          Frames have the Game view resolution: set the Game view to the target aspect (e.g. 720x1600) BEFORE Begin.
//          Mark() before the first captured frame logs f=0. Calling Begin twice without Stop restarts into a new directory.
//          Combine the frames with: ffmpeg -framerate 10 -i f_%05d.jpg -c:v libx264 -pix_fmt yuv420p playthrough.mp4 (make_phase_sheets.ps1 does it).
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace GameStudio
{
    public class FrameRecorder : MonoBehaviour
    {
        static FrameRecorder instance;
        string dir; int fps; int quality; int maxFrames; int frame; float startGameTime; StreamWriter log; bool stopping;

        public static bool IsRecording { get { return instance != null && !instance.stopping; } }
        public static int FrameIndex { get { return instance != null ? instance.frame : 0; } }
        public static string OutputDir { get { return instance != null ? instance.dir : null; } }

        /// <summary>Start recording. outDir null = Captures/rec_&lt;timestamp&gt; under the project root. maxFrames 0 = unlimited (call Stop()).</summary>
        public static FrameRecorder Begin(string outDir = null, int fps = 10, int jpgQuality = 85, int maxFrames = 0)
        {
            if (!Application.isPlaying) { Debug.LogError("[FrameRecorder] Play mode only."); return null; }
            if (instance != null) Stop();
            string root = Directory.GetParent(Application.dataPath).FullName;
            if (string.IsNullOrEmpty(outDir)) outDir = Path.Combine("Captures", "rec_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            if (!Path.IsPathRooted(outDir)) outDir = Path.Combine(root, outDir);
            outDir = Path.GetFullPath(outDir);
            // never overwrite an earlier recording
            string d = outDir; int k = 2;
            while (Directory.Exists(d) && Directory.GetFiles(d, "f_*.jpg").Length > 0) d = outDir + "_" + (k++);
            Directory.CreateDirectory(d);

            var go = new GameObject("[FrameRecorder]");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            var r = go.AddComponent<FrameRecorder>();
            r.dir = d; r.fps = Mathf.Max(1, fps); r.quality = Mathf.Clamp(jpgQuality, 1, 100); r.maxFrames = maxFrames;
            r.startGameTime = Time.timeSinceLevelLoad;
            r.log = new StreamWriter(Path.Combine(d, "rec_log.txt"), false, new UTF8Encoding(false)) { AutoFlush = true };
            instance = r;
            Time.captureFramerate = r.fps;
            r.WriteLine("SCREEN " + Screen.width + "x" + Screen.height + " fps=" + r.fps);
            r.StartCoroutine(r.Loop());
            Debug.Log("[FrameRecorder] recording -> " + d + " @ " + r.fps + " fps");
            return r;
        }

        /// <summary>Append an event with the current frame number to rec_log.txt (no-op when not recording).</summary>
        public static void Mark(string text)
        {
            if (instance != null && instance.log != null) instance.WriteLine(text);
        }

        /// <summary>Stop recording and restore Time.captureFramerate = 0. Returns the number of frames written.</summary>
        public static int Stop()
        {
            if (instance == null) { Time.captureFramerate = 0; return 0; }
            var r = instance; r.stopping = true; instance = null;
            int n = r.frame;
            Time.captureFramerate = 0;
            r.WriteLine("FINISH frames=" + n);
            if (r.log != null) { r.log.Dispose(); r.log = null; }
            Debug.Log("[FrameRecorder] stopped, " + n + " frames in " + r.dir);
            Destroy(r.gameObject);
            return n;
        }

        void WriteLine(string text)
        {
            float t = frame / (float)fps;
            log.WriteLine("f=" + frame + " t=" + t.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) +
                          " game_t=" + (Time.timeSinceLevelLoad).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " " + text);
        }

        IEnumerator Loop()
        {
            var end = new WaitForEndOfFrame();
            while (!stopping)
            {
                yield return end;
                if (stopping) break;
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex != null)
                {
                    File.WriteAllBytes(Path.Combine(dir, "f_" + frame.ToString("00000") + ".jpg"), tex.EncodeToJPG(quality));
                    Destroy(tex);
                    frame++;
                }
                if (maxFrames > 0 && frame >= maxFrames) { Stop(); yield break; }
            }
        }

        void OnDestroy()
        {
            // leaving Play mode without Stop(): do not leave captureFramerate set, close the log
            if (instance == this) { instance = null; Time.captureFramerate = 0; }
            if (log != null) { log.Dispose(); log = null; }
        }
    }
}
