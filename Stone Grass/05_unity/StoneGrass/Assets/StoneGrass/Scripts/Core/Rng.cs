// Seedable PRNG (mulberry32), same algorithm as src/core/Rng.js so gameplay replays bit-for-bit.
namespace StoneGrass
{
    public sealed class Rng
    {
        private uint _a;
        public Rng(int seed) { _a = unchecked((uint)seed); }

        public double Next()
        {
            unchecked
            {
                _a += 0x6D2B79F5u;
                uint t = Imul(_a ^ (_a >> 15), 1u | _a);
                t = (t + Imul(t ^ (t >> 7), 61u | t)) ^ t;
                return ((t ^ (t >> 14))) / 4294967296.0;
            }
        }

        private static uint Imul(uint a, uint b) { unchecked { return a * b; } }
    }
}
