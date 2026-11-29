// Destroy that also works in Edit Mode (the level is previewed in the Scene view without pressing Play).
namespace StoneGrass
{
    public static class Dispose
    {
        public static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (UnityEngine.Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o);
        }
    }
}
