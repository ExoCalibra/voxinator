using System.Collections.Concurrent;
using System.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;
using OpenTK.Mathematics;
using _3D_project.Graphics;
using System;

namespace _3D_project.World
{
    public class World : System.IDisposable
    {
        private ConcurrentDictionary<Vector2i, Chunk> _chunks = new ConcurrentDictionary<Vector2i, Chunk>();
        public int RenderDistance { get; set; } = 8; // Radius in chunks for rendering
        public int CacheDistance => RenderDistance + 8; // Generation radius
        private Noise _noise;
        private IWorldGenerator _generator;
        private HashSet<Vector2i> _pendingChunks = new HashSet<Vector2i>();

        /// <summary>
        /// When true, Update() does nothing (no load/unload). Use LoadEditorChunks and RenderAllChunks instead.
        /// </summary>
        public bool IsEditorWorld { get; set; }

        public World(int seed, IWorldGenerator generator)
        {
            _noise = new Noise(seed);
            _generator = generator;
        }

        /// <summary>
        /// Loads a fixed grid of chunks for the editor (e.g. 2x2 = 32x32 in XZ).
        /// Call once when entering asset editor. Only used when IsEditorWorld is true.
        /// </summary>
        /// <param name="chunkRadius">Half-extent in chunk coords; chunks from (-r,-r) to (r,r) are loaded.</param>
        public void LoadEditorChunks(int chunkRadius = 1)
        {
            IsEditorWorld = true;
            for (int cx = -chunkRadius; cx <= chunkRadius; cx++)
            {
                for (int cz = -chunkRadius; cz <= chunkRadius; cz++)
                {
                    Vector2i pos = new Vector2i(cx, cz);
                    if (!_chunks.ContainsKey(pos))
                    {
                        lock (_pendingChunks) { _pendingChunks.Add(pos); }
                        GenerateChunk(pos);
                    }
                }
            }
        }

        public void Update(Vector3 playerPosition, bool enableCaching, bool useMultithreading)
        {
            if (IsEditorWorld) return;

            int playerChunkX = (int)Math.Floor(playerPosition.X / Chunk.SizeX);
            int playerChunkZ = (int)Math.Floor(playerPosition.Z / Chunk.SizeZ);

            int currentCacheDist = enableCaching ? CacheDistance : RenderDistance;

            // 1. Clean up far away chunks (Cache Cleanup) - Stricter enforcement
            float disposeDistSq = (currentCacheDist + 1) * (currentCacheDist + 1);
            var chunksToRemove = _chunks.Keys
                .Where(pos =>
                {
                    float dx = pos.X - playerChunkX;
                    float dz = pos.Y - playerChunkZ;
                    return (dx * dx + dz * dz) > disposeDistSq;
                }).ToList();

            foreach (var pos in chunksToRemove)
            {
                if (_chunks.TryRemove(pos, out var chunk))
                {
                    chunk.Dispose();
                }
            }

            // 2. Queue new chunks for generation (Concentric Ring Pattern)
            for (int radius = 0; radius <= currentCacheDist; radius++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    for (int z = -radius; z <= radius; z++)
                    {
                        // Process only the perimeter of the current square "radius"
                        if (Math.Abs(x) != radius && Math.Abs(z) != radius) continue;

                        Vector2i chunkPos = new Vector2i(playerChunkX + x, playerChunkZ + z);

                        if (!_chunks.ContainsKey(chunkPos))
                        {
                            lock (_pendingChunks)
                            {
                                if (!_pendingChunks.Contains(chunkPos))
                                {
                                    _pendingChunks.Add(chunkPos);

                                    if (useMultithreading)
                                    {
                                        Task.Run(() => GenerateChunk(chunkPos));
                                    }
                                    else
                                    {
                                        GenerateChunk(chunkPos);
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        private void GenerateChunk(Vector2i pos)
        {
            var chunk = new Chunk(pos, _noise, _generator);
            chunk.GenerateTerrain();
            _chunks.TryAdd(pos, chunk);

            lock (_pendingChunks)
            {
                _pendingChunks.Remove(pos);
            }
        }

        public bool IsChunkReady(Vector2i chunkPos)
        {
            if (_chunks.TryGetValue(chunkPos, out var chunk))
            {
                return !chunk.IsGenerating;
            }
            return false;
        }

        public int GetSurfaceHeight(int startX, int startZ)
        {
            int maxHeight = 0;
            // Check a 2x2 area around the point to find the highest block
            for (int x = startX; x < startX + 2; x++)
            {
                for (int z = startZ; z < startZ + 2; z++)
                {
                    for (int y = Chunk.SizeY - 1; y >= 0; y--)
                    {
                        if (GetBlock(x, y, z).IsActive)
                        {
                            if (y > maxHeight) maxHeight = y;
                            break;
                        }
                    }
                }
            }
            return maxHeight > 0 ? maxHeight : 80; // Failsafe default height
        }

        public Block GetBlock(int x, int y, int z)
        {
            Vector2i chunkPos = new Vector2i(
                (int)Math.Floor((float)x / Chunk.SizeX),
                (int)Math.Floor((float)z / Chunk.SizeZ)
            );

            if (_chunks.TryGetValue(chunkPos, out var chunk))
            {
                int lx = x - chunkPos.X * Chunk.SizeX;
                int lz = z - chunkPos.Y * Chunk.SizeZ;
                return chunk.GetBlock(lx, y, lz);
            }

            return new Block(0);
        }

        public void SetBlock(int x, int y, int z, byte id)
        {
            Vector2i chunkPos = new Vector2i(
                (int)Math.Floor((float)x / Chunk.SizeX),
                (int)Math.Floor((float)z / Chunk.SizeZ)
            );

            if (_chunks.TryGetValue(chunkPos, out var chunk))
            {
                int lx = x - chunkPos.X * Chunk.SizeX;
                int lz = z - chunkPos.Y * Chunk.SizeZ;
                chunk.SetBlock(lx, y, lz, id);

                // Rebuild neighbors if on edge
                if (lx == 0) RebuildChunk(chunkPos + new Vector2i(-1, 0));
                if (lx == Chunk.SizeX - 1) RebuildChunk(chunkPos + new Vector2i(1, 0));
                if (lz == 0) RebuildChunk(chunkPos + new Vector2i(0, -1));
                if (lz == Chunk.SizeZ - 1) RebuildChunk(chunkPos + new Vector2i(0, 1));
            }
        }

        private void RebuildChunk(Vector2i pos)
        {
            if (_chunks.TryGetValue(pos, out var chunk))
            {
                chunk.BuildMesh(); // Immediate rebuild or set flag
            }
        }

        public bool IsCollision(Vector3 pos, Vector3 size)
        {
            // Calculate min/max block coordinates
            int minX = (int)Math.Floor(pos.X - size.X / 2);
            int maxX = (int)Math.Floor(pos.X + size.X / 2);
            int minY = (int)Math.Floor(pos.Y - size.Y / 2);
            int maxY = (int)Math.Floor(pos.Y + size.Y / 2);
            int minZ = (int)Math.Floor(pos.Z - size.X / 2); // Using X size for Z as player is usually a square footprint
            int maxZ = (int)Math.Floor(pos.Z + size.X / 2);

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        if (GetBlock(x, y, z).IsActive)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        public struct RaycastResult
        {
            public bool Hit;
            public Vector3i BlockPos;
            public Vector3i FaceNormal;
        }

        public RaycastResult Raycast(Vector3 origin, Vector3 direction, float maxDistance)
        {
            Vector3i currentPos = new Vector3i((int)Math.Floor(origin.X), (int)Math.Floor(origin.Y), (int)Math.Floor(origin.Z));
            Vector3i step = new Vector3i(direction.X > 0 ? 1 : -1, direction.Y > 0 ? 1 : -1, direction.Z > 0 ? 1 : -1);

            Vector3 tDelta = new Vector3(Math.Abs(1.0f / direction.X), Math.Abs(1.0f / direction.Y), Math.Abs(1.0f / direction.Z));
            Vector3 tMax = new Vector3(
                (step.X > 0 ? (currentPos.X + 1 - origin.X) : (origin.X - currentPos.X)) * tDelta.X,
                (step.Y > 0 ? (currentPos.Y + 1 - origin.Y) : (origin.Y - currentPos.Y)) * tDelta.Y,
                (step.Z > 0 ? (currentPos.Z + 1 - origin.Z) : (origin.Z - currentPos.Z)) * tDelta.Z
            );

            Vector3i normal = Vector3i.Zero;

            float dist = 0;
            while (dist < maxDistance)
            {
                if (GetBlock(currentPos.X, currentPos.Y, currentPos.Z).IsActive)
                {
                    return new RaycastResult { Hit = true, BlockPos = currentPos, FaceNormal = -normal };
                }

                if (tMax.X < tMax.Y)
                {
                    if (tMax.X < tMax.Z)
                    {
                        currentPos.X += step.X;
                        dist = tMax.X;
                        tMax.X += tDelta.X;
                        normal = new Vector3i(step.X, 0, 0);
                    }
                    else
                    {
                        currentPos.Z += step.Z;
                        dist = tMax.Z;
                        tMax.Z += tDelta.Z;
                        normal = new Vector3i(0, 0, step.Z);
                    }
                }
                else
                {
                    if (tMax.Y < tMax.Z)
                    {
                        currentPos.Y += step.Y;
                        dist = tMax.Y;
                        tMax.Y += tDelta.Y;
                        normal = new Vector3i(0, step.Y, 0);
                    }
                    else
                    {
                        currentPos.Z += step.Z;
                        dist = tMax.Z;
                        tMax.Z += tDelta.Z;
                        normal = new Vector3i(0, 0, step.Z);
                    }
                }
            }

            return new RaycastResult { Hit = false };
        }

        public void Render(Shader shader, Vector3 playerPosition)
        {
            int playerChunkX = (int)Math.Floor(playerPosition.X / Chunk.SizeX);
            int playerChunkZ = (int)Math.Floor(playerPosition.Z / Chunk.SizeZ);

            int meshBuildCount = 0;
            const int maxMeshBuildPerFrame = 2;

            // Concentric Ring Pattern for Rendering and Mesh Building
            for (int radius = 0; radius <= RenderDistance; radius++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    for (int z = -radius; z <= radius; z++)
                    {
                        if (Math.Abs(x) != radius && Math.Abs(z) != radius) continue;

                        Vector2i pos = new Vector2i(playerChunkX + x, playerChunkZ + z);

                        if (_chunks.TryGetValue(pos, out var chunk))
                        {
                            if (chunk.IsGenerating) continue;

                            if (!chunk.IsMeshGenerated && meshBuildCount < maxMeshBuildPerFrame)
                            {
                                chunk.BuildMesh();
                                meshBuildCount++;
                            }

                            if (chunk.IsMeshGenerated)
                            {
                                chunk.Render(shader);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Renders all loaded chunks (for editor). Builds meshes as needed. Does not use player position.
        /// </summary>
        public void RenderAllChunks(Shader shader)
        {
            int meshBuildCount = 0;
            const int maxMeshBuildPerFrame = 4;

            foreach (var kv in _chunks)
            {
                var chunk = kv.Value;
                if (chunk.IsGenerating) continue;

                if (!chunk.IsMeshGenerated && meshBuildCount < maxMeshBuildPerFrame)
                {
                    chunk.BuildMesh();
                    meshBuildCount++;
                }

                if (chunk.IsMeshGenerated)
                {
                    chunk.Render(shader);
                }
            }
        }

        public void Dispose()
        {
            foreach (var chunk in _chunks.Values)
            {
                chunk.Dispose();
            }
            _chunks.Clear();
        }
    }
}
