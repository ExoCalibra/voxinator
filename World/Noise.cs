using System;

namespace _3D_project.World
{
    public class Noise
    {
        private int _seed;
        private byte[] _permutation;

        public Noise(int seed)
        {
            _seed = seed;
            _permutation = new byte[512];
            var random = new Random(seed);

            // Initialize permutation table
            var p = new byte[256];
            for (int i = 0; i < 256; i++) p[i] = (byte)i;

            // Shuffle
            for (int i = 0; i < 256; i++)
            {
                int j = random.Next(256);
                var temp = p[i];
                p[i] = p[j];
                p[j] = temp;
            }

            // Duplicate for easier indexing
            for (int i = 0; i < 512; i++)
            {
                _permutation[i] = p[i & 255];
            }
        }

        public float GetNoise(float x, float y)
        {
            int X = (int)Math.Floor(x) & 255;
            int Y = (int)Math.Floor(y) & 255;

            x -= (float)Math.Floor(x);
            y -= (float)Math.Floor(y);

            float u = Fade(x);
            float v = Fade(y);

            int A = _permutation[X] + Y;
            int AA = _permutation[A];
            int AB = _permutation[A + 1];
            int B = _permutation[X + 1] + Y;
            int BA = _permutation[B];
            int BB = _permutation[B + 1];

            return Lerp(v, Lerp(u, Grad(_permutation[AA], x, y), Grad(_permutation[BA], x - 1, y)),
                           Lerp(u, Grad(_permutation[AB], x, y - 1), Grad(_permutation[BB], x - 1, y - 1)));
        }

        public float GetNoise(float x, float y, float z)
        {
            int X = (int)Math.Floor(x) & 255;
            int Y = (int)Math.Floor(y) & 255;
            int Z = (int)Math.Floor(z) & 255;

            x -= (float)Math.Floor(x);
            y -= (float)Math.Floor(y);
            z -= (float)Math.Floor(z);

            float u = Fade(x);
            float v = Fade(y);
            float w = Fade(z);

            int A = _permutation[X] + Y;
            int AA = _permutation[A] + Z;
            int AB = _permutation[A + 1] + Z;
            int B = _permutation[X + 1] + Y;
            int BA = _permutation[B] + Z;
            int BB = _permutation[B + 1] + Z;

            return Lerp(w, Lerp(v, Lerp(u, Grad(_permutation[AA], x, y, z), Grad(_permutation[BA], x - 1, y, z)),
                                   Lerp(u, Grad(_permutation[AB], x, y - 1, z), Grad(_permutation[BB], x - 1, y - 1, z))),
                           Lerp(v, Lerp(u, Grad(_permutation[AA + 1], x, y, z - 1), Grad(_permutation[BA + 1], x - 1, y, z - 1)),
                                   Lerp(u, Grad(_permutation[AB + 1], x, y - 1, z - 1), Grad(_permutation[BB + 1], x - 1, y - 1, z - 1))));
        }

        private float Fade(float t)
        {
            return t * t * t * (t * (t * 6 - 15) + 10);
        }

        private float Lerp(float t, float a, float b)
        {
            return a + t * (b - a);
        }

        private float Grad(int hash, float x, float y)
        {
            int h = hash & 15;
            float u = h < 8 ? x : y;
            float v = h < 4 ? y : h == 12 || h == 14 ? x : 0;
            return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
        }

        private float Grad(int hash, float x, float y, float z)
        {
            int h = hash & 15;
            float u = h < 8 ? x : y;
            float v = h < 4 ? y : h == 12 || h == 14 ? x : z;
            return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
        }
    }
}
