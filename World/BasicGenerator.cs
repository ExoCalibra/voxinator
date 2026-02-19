using OpenTK.Mathematics;

namespace _3D_project.World
{
    public class BasicGenerator : IWorldGenerator
    {
        public void Generate(Chunk chunk, Noise noise)
        {
            for (int x = 0; x < Chunk.SizeX; x++)
            {
                for (int z = 0; z < Chunk.SizeZ; z++)
                {
                    float globalX = chunk.Position.X * Chunk.SizeX + x;
                    float globalZ = chunk.Position.Y * Chunk.SizeZ + z;

                    float frequency = 0.05f;
                    float noiseValue = noise.GetNoise(globalX * frequency, globalZ * frequency);

                    float height = (noiseValue + 1) * 15f + 30f;

                    float detail = noise.GetNoise(globalX * 0.1f, globalZ * 0.1f) * 5f;
                    height += detail;

                    int h = (int)height;

                    for (int y = 0; y < Chunk.SizeY; y++)
                    {
                        if (y <= h)
                        {
                            byte id = 3; // Stone
                            if (y == h) id = 1; // Grass
                            else if (y > h - 4) id = 2; // Dirt

                            chunk.SetBlock(x, y, z, id);
                        }
                        else
                            chunk.SetBlock(x, y, z, 0);
                    }
                }
            }
        }
    }
}
