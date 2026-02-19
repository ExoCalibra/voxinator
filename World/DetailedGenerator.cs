using OpenTK.Mathematics;
using System;

namespace _3D_project.World
{
    public class DetailedGenerator : IWorldGenerator
    {
        public void Generate(Chunk chunk, Noise noise)
        {
            for (int x = 0; x < Chunk.SizeX; x++)
            {
                for (int z = 0; z < Chunk.SizeZ; z++)
                {
                    float globalX = chunk.Position.X * Chunk.SizeX + x;
                    float globalZ = chunk.Position.Y * Chunk.SizeZ + z;

                    // Multi-octave noise
                    float height = 0;
                    float amplitude = 30f;
                    float frequency = 0.01f;
                    float persistence = 0.5f;
                    float lacunarity = 2.0f;

                    for (int i = 0; i < 4; i++)
                    {
                        height += noise.GetNoise(globalX * frequency, globalZ * frequency) * amplitude;
                        amplitude *= persistence;
                        frequency *= lacunarity;
                    }

                    height += 50; // Base offset

                    int h = (int)height;

                    for (int y = 0; y < Chunk.SizeY; y++)
                    {
                        if (y <= h)
                        {
                            // Layering: Grass on top, then dirt, then stone
                            byte blockId = 3; // Stone
                            if (y == h) blockId = 1; // Grass
                            else if (y > h - 4) blockId = 2; // Dirt

                            chunk.SetBlock(x, y, z, blockId);
                        }
                        else
                        {
                            chunk.SetBlock(x, y, z, 0);
                        }
                    }
                }
            }
        }
    }
}
