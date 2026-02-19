using OpenTK.Mathematics;
using System;

namespace _3D_project.World
{
    public class OverworldGenerator : IWorldGenerator
    {
        public void Generate(Chunk chunk, Noise noise)
        {
            for (int x = 0; x < Chunk.SizeX; x++)
            {
                for (int z = 0; z < Chunk.SizeZ; z++)
                {
                    float globalX = chunk.Position.X * Chunk.SizeX + x;
                    float globalZ = chunk.Position.Y * Chunk.SizeZ + z;

                    // Biome mask: determines where mountains are (1.0) and where plains are (0.0)
                    // Low frequency noise to create large scale biome regions
                    float maskValue = noise.GetNoise(globalX * 0.003f, globalZ * 0.003f);
                    float mask = (maskValue + 1f) / 2f;

                    // Sharpen the mask to create more distinct boundaries between mountains and plains
                    mask = (float)Math.Pow(mask, 3.0);

                    // Mountain noise: High amplitude, high detail (many octaves)
                    float mountainHeight = 0;
                    float mAmplitude = 70f;
                    float mFrequency = 0.007f;
                    for (int i = 0; i < 6; i++)
                    {
                        mountainHeight += noise.GetNoise(globalX * mFrequency, globalZ * mFrequency) * mAmplitude;
                        mAmplitude *= 0.5f;
                        mFrequency *= 2.0f;
                    }

                    // Plains noise: Low amplitude, smooth (fewer octaves)
                    float plainsHeight = 0;
                    float pAmplitude = 4f;
                    float pFrequency = 0.015f;
                    for (int i = 0; i < 2; i++)
                    {
                        plainsHeight += noise.GetNoise(globalX * pFrequency, globalZ * pFrequency) * pAmplitude;
                        pAmplitude *= 0.5f;
                        pFrequency *= 2.0f;
                    }

                    // Interpolate between terrain types based on the biome mask
                    float height = plainsHeight + (mountainHeight * mask);
                    height += 80; // Base terrain offset

                    int h = (int)height;

                    for (int y = 0; y < Chunk.SizeY; y++)
                    {
                        if (y <= h)
                        {
                            // WORMHOLE (NOODLE) CAVES
                            // Absolute value of noise creates thin, continuous winding tunnels
                            float caveNoise = Math.Abs(noise.GetNoise(globalX * 0.04f, y * 0.04f, globalZ * 0.04f));

                            // Base threshold for the "width" of the wormhole
                            float caveThreshold = 0.12f;

                            // Entrance noise Layer (low frequency 2D noise)
                            float entranceNoise = noise.GetNoise(globalX * 0.025f, globalZ * 0.025f);
                            bool canBreakSurface = entranceNoise > 0.35f;

                            if (y > h - 5 && !canBreakSurface)
                            {
                                // No caves near surface in non-entrance areas
                                caveThreshold = -1.0f;
                            }
                            else if (y > h - 2 && canBreakSurface)
                            {
                                // Wider entrances at the very top for easier finding
                                caveThreshold = 0.18f;
                            }
                            else if (y > h - 12)
                            {
                                // Gradually increase tunnel density as we go deeper
                                caveThreshold = canBreakSurface ? 0.12f : 0.05f;
                            }
                            else
                            {
                                // Standard underground wormhole density
                                caveThreshold = 0.12f;
                            }

                            // VERTICAL LIMIT: Failsafe
                            if (y > h) caveThreshold = -1.0f;

                            // In noodle caves, we check if the absolute noise is BELOW the threshold
                            if (caveNoise > caveThreshold)
                            {
                                // SOLID
                                byte blockId = 3; // Stone
                                if (y == h) blockId = 1; // Grass
                                else if (y > h - 4) blockId = 2; // Dirt

                                chunk.SetBlock(x, y, z, blockId);
                            }
                            else
                            {
                                // CAVE (AIR)
                                chunk.SetBlock(x, y, z, 0);
                            }
                        }
                        else
                        {
                            chunk.SetBlock(x, y, z, 0); // Air
                        }
                    }
                }
            }
        }
    }
}
