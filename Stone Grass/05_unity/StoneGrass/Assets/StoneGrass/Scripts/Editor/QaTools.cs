// Headless QA driver (Editor only): runs the Play-mode checks without a human or the MCP bridge.
//   Unity.exe -batchmode -projectPath <P> -executeMethod StoneGrass.EditorTools.QaTools.Start -logFile <log>   (no -quit: it exits itself)
// What it does (all output goes to the log, lines start with "QA:"):
//   1. ParityTest.Run()                      -> "PARITY OK ..." against Tests/trace_seed1.txt
//   2. screenshots of the milestones (RenderTexture 720 x 1600) into <P>/../../logs/unity_shots
//   3. autopilot run to the first sale with Bootstrap.DebugStepTimed: ms per system, frames > 8 ms, managed bytes per frame
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StoneGrass.EditorTools
{
    [InitializeOnLoad]
    public static class QaTools
    {
        private const string Flag = "StoneGrass.QA";

        static QaTools()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode || SessionState.GetInt(Flag, 0) != 1) return;
                SessionState.SetInt(Flag, 0);
                new GameObject("QaRunner").AddComponent<QaRunner>();
            };
        }

        public static void Start()
        {
            Debug.Log("QA: parity " + ParityTest.Run());
            EditorSceneManager.OpenScene("Assets/StoneGrass/Scenes/M01.unity");
            SessionState.SetInt(Flag, 1);
            EditorApplication.isPlaying = true;
        }
    }

    public sealed class QaRunner : MonoBehaviour
    {
        private string _dir;

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../logs/unity_shots")); Directory.CreateDirectory(_dir);
            yield return null; yield return null;
            var b = Object.FindFirstObjectByType<Bootstrap>();
            if (b == null || b.Game == null) { Debug.Log("QA: FAIL no Bootstrap/Game"); EditorApplication.Exit(2); yield break; }
            b.ShowFps = false; b.Frozen = true;
            Debug.Log("QA: dataPath " + Application.dataPath + " playing=" + Application.isPlaying);

            // 1. first state: tutorial hand + joystick ring/knob drawn from a simulated press
            b.DebugSettle(0.2f); yield return Shot("01_idle");
            b.Pointer.Feed(true, true, new Vector2(360, 700), 720, 1600); b.Pointer.Feed(true, false, new Vector2(400, 780), 720, 1600);
            b.Pointer.Enabled = false; b.DebugSettle(0.1f); yield return Shot("02_joystick");
            b.Pointer.Feed(false, false, new Vector2(400, 780), 720, 1600); b.Pointer.Enabled = true;

            // 2. autopilot: crowd of blocks in flight and cut grass
            var g = b.Game; g.Input = new AutopilotInput(g);
            b.DebugRunFor(14f); yield return Shot("03_mowing_14s");
            b.DebugRunUntilGauge(GameConfig.GaugeMax); b.DebugRunFor(0.55f); yield return Shot("04_full_tower"); b.DebugRunFor(0.5f); yield return Shot("04b_full_tower_phase2");
            b.DebugRunUntil("Selling"); b.DebugRunFor(0.45f); yield return Shot("05_selling");
            b.DebugRunFor(1.2f); yield return Shot("06_after_sale");

            g.X = -4.5; g.Z = -11; g.Heading = 0; b.DebugSettle(1.0f); yield return Shot("06b_pad_view");

            // 3. timing: replay from a fresh reset with the autopilot, DebugStepTimed on every fixed step up to the first sale
            g.Restart(); g.Input = new AutopilotInput(g); b.DebugSettle(0.05f);
            var o = new double[6]; int frames = 0, over8 = 0; double max = 0, sum = 0, maxAt = 0; long bytes = 0; int allocFrames = 0; double[] maxSys = new double[4];
            for (int i = 0; i < 60 * 240 && g.Sales < 1; i++)
            {
                b.DebugStepTimed(1f / 60f, o); frames++; sum += o[4]; bytes += (long)o[5]; if (o[5] > 0) allocFrames++;
                if (o[4] > max) { max = o[4]; maxAt = i; }
                if (o[4] > 8.0) over8++;
                for (int k = 0; k < 4; k++) if (o[k] > maxSys[k]) maxSys[k] = o[k];
                if (i % 600 == 599) yield return null; // let the editor breathe
            }
            Debug.Log("QA: timing frames=" + frames + " mean=" + (sum / frames).ToString("F3") + "ms max=" + max.ToString("F3") + "ms at#" + maxAt + " over8ms=" + over8
                + " maxSystems(game/world/fx/hud)=" + maxSys[0].ToString("F3") + "/" + maxSys[1].ToString("F3") + "/" + maxSys[2].ToString("F3") + "/" + maxSys[3].ToString("F3")
                + " allocFrames=" + allocFrames + "/" + frames + " managedBytes=" + bytes + " sales=" + g.Sales + " coins=" + g.Coins);

            // 4. three saws screenshot (upgrade preview, not in the main loop)
            g.Restart(); g.SetSawCount(3); g.Input = new AutopilotInput(g); b.DebugRunFor(6f); yield return Shot("07_three_saws");
            Debug.Log("QA: done");
            EditorApplication.Exit(0);
        }

        private IEnumerator Shot(string name)
        {
            yield return null;
            var cam = Camera.main; var rt = new RenderTexture(720, 1600, 24, RenderTextureFormat.ARGB32); var prev = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
            RenderTexture.active = rt; var tex = new Texture2D(720, 1600, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 720, 1600), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG()); Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            var g = FindAnyObjectByType<Bootstrap>().Game;
            Debug.Log("QA: shot " + name + " state=" + g.State + " x=" + g.X.ToString("F2") + " z=" + g.Z.ToString("F2") + " gauge=" + g.Gauge + " coins=" + g.Coins + " cut=" + g.Level.Field.CutCount);
        }
    }
}
