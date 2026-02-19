using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using _3D_project.Graphics;
using System.Collections.Generic;

namespace _3D_project.World
{
    public class Chunk : System.IDisposable
    {
        public const int SizeX = 16;
        public const int SizeY = 256;
        public const int SizeZ = 16;

        public Vector2i Position { get; private set; } // Chunk coordinates (X, Z)

        private Block[,,] _blocks;
        private int _vao, _vbo;
        private int _vertexCount;
        private bool _isMeshGenerated = false;
        public bool IsMeshGenerated => _isMeshGenerated;
        private List<float>? _pendingVertices;
        public bool IsGenerating { get; private set; } = true;

        private Noise _noise;
        private IWorldGenerator _generator;

        public Chunk(Vector2i position, Noise noise, IWorldGenerator generator)
        {
            Position = position;
            _noise = noise;
            _generator = generator;
            _blocks = new Block[SizeX, SizeY, SizeZ];
        }

        public void GenerateTerrain()
        {
            _generator.Generate(this, _noise);
            CalculateMesh();
            IsGenerating = false;
        }

        public void CalculateMesh()
        {
            List<float> vertices = new List<float>();

            for (int x = 0; x < SizeX; x++)
            {
                for (int y = 0; y < SizeY; y++)
                {
                    for (int z = 0; z < SizeZ; z++)
                    {
                        byte id = _blocks[x, y, z].ID;
                        if (id == 0) continue;

                        Vector3 pos = new Vector3(Position.X * SizeX + x, y, Position.Y * SizeZ + z);

                        // Check faces within chunk
                        if (IsTransparent(x - 1, y, z)) AddFace(vertices, pos, Vector3.UnitX * -1, id); // Left
                        if (IsTransparent(x + 1, y, z)) AddFace(vertices, pos, Vector3.UnitX, id);      // Right
                        if (IsTransparent(x, y - 1, z)) AddFace(vertices, pos, Vector3.UnitY * -1, id); // Bottom
                        if (IsTransparent(x, y + 1, z)) AddFace(vertices, pos, Vector3.UnitY, id);      // Top
                        if (IsTransparent(x, y, z - 1)) AddFace(vertices, pos, Vector3.UnitZ * -1, id); // Back
                        if (IsTransparent(x, y, z + 1)) AddFace(vertices, pos, Vector3.UnitZ, id);      // Front
                    }
                }
            }

            _pendingVertices = vertices;
        }

        public void BuildMesh()
        {
            if (_pendingVertices == null) CalculateMesh();
            if (_pendingVertices == null) return;

            _vertexCount = _pendingVertices.Count / 8;

            if (_vao == 0)
            {
                _vao = GL.GenVertexArray();
                _vbo = GL.GenBuffer();
            }

            GL.BindVertexArray(_vao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, _pendingVertices.Count * sizeof(float), _pendingVertices.ToArray(), BufferUsageHint.StaticDraw);

            // Position
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 8 * sizeof(float), 0);

            // TexCoord
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 8 * sizeof(float), 3 * sizeof(float));

            // Normal
            GL.EnableVertexAttribArray(2);
            GL.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, 8 * sizeof(float), 5 * sizeof(float));

            _isMeshGenerated = true;
            _pendingVertices = null; // Clear to save memory
        }

        public Block GetBlock(int x, int y, int z)
        {
            if (x < 0 || x >= SizeX || y < 0 || y >= SizeY || z < 0 || z >= SizeZ)
                return new Block(0);
            return _blocks[x, y, z];
        }

        public void SetBlock(int x, int y, int z, byte id)
        {
            if (x < 0 || x >= SizeX || y < 0 || y >= SizeY || z < 0 || z >= SizeZ)
                return;

            _blocks[x, y, z] = new Block(id);
            _isMeshGenerated = false; // Trigger rebuild on next render
        }

        private bool IsTransparent(int x, int y, int z)
        {
            if (x < 0 || x >= SizeX || y < 0 || y >= SizeY || z < 0 || z >= SizeZ) return true; // Draw boundary faces
            return !_blocks[x, y, z].IsActive;
        }

        private void AddFace(List<float> vertices, Vector3 pos, Vector3 normal, byte blockId)
        {
            // Atlas offsets
            // Assuming 16x16 grid. IDs start at 1.
            // ID 1 (Grass) -> col 0, row 0
            // ID 2 (Dirt) -> col 1, row 0
            // ID 3 (Stone) -> col 2, row 0
            float uSize = 1.0f / 16.0f;
            float vSize = 1.0f / 16.0f;
            float uOffset = (blockId - 1) * uSize;
            float vOffset = 0; // Row 0 for basic IDs

            // Helper to add vertex
            void V(float dx, float dy, float dz, float u, float v)
            {
                vertices.Add(pos.X + dx);
                vertices.Add(pos.Y + dy);
                vertices.Add(pos.Z + dz);
                vertices.Add(uOffset + u * uSize);
                vertices.Add(vOffset + v * vSize);
                vertices.Add(normal.X);
                vertices.Add(normal.Y);
                vertices.Add(normal.Z);
            }

            if (normal == Vector3.UnitZ) // Front (Z+)
            {
                // CCW: Bottom-Left -> Bottom-Right -> Top-Right
                V(0, 0, 1, 0, 0); V(1, 0, 1, 1, 0); V(1, 1, 1, 1, 1);
                // CCW: Bottom-Left -> Top-Right -> Top-Left
                V(0, 0, 1, 0, 0); V(1, 1, 1, 1, 1); V(0, 1, 1, 0, 1);
            }
            else if (normal == -Vector3.UnitZ) // Back (Z-)
            {
                // CCW looking from back: Bottom-Right (of front) -> Bottom-Left -> Top-Left
                // X coordinates are reversed looking from back (1,0 is left, 0,0 is right)
                // Let's visualize looking at Z- face: 
                // Bottom-Right(0,0,0) -> Top-Right(0,1,0) -> Top-Left(1,1,0) -> Bottom-Left(1,0,0) ??

                // Correct logic:
                // Face at Z=0.
                // Verts: (0,0,0), (1,0,0), (1,1,0), (0,1,0)
                // Looking from Z- towards Z+: Right is X-, Up is Y+.
                // CCW: (1,0,0) -> (0,0,0) -> (0,1,0)
                //      (1,0,0) -> (0,1,0) -> (1,1,0)

                V(1, 0, 0, 0, 0); V(0, 0, 0, 1, 0); V(0, 1, 0, 1, 1);
                V(1, 0, 0, 0, 0); V(0, 1, 0, 1, 1); V(1, 1, 0, 0, 1);
            }
            else if (normal == Vector3.UnitX) // Right (X+)
            {
                // Face at X=1.
                // Verts: (1,0,1), (1,0,0), (1,1,0), (1,1,1)
                // Looking from X+ towards X-. Right is Z+, Up is Y+? No. Right is Z-.
                // CCW: (1,0,1) -> (1,0,0) -> (1,1,0)
                //      (1,0,1) -> (1,1,0) -> (1,1,1)

                V(1, 0, 1, 0, 0); V(1, 0, 0, 1, 0); V(1, 1, 0, 1, 1);
                V(1, 0, 1, 0, 0); V(1, 1, 0, 1, 1); V(1, 1, 1, 0, 1);
            }
            else if (normal == -Vector3.UnitX) // Left (X-)
            {
                // Face at X=0.
                // CCW: (0,0,0) -> (0,0,1) -> (0,1,1)
                //      (0,0,0) -> (0,1,1) -> (0,1,0)

                V(0, 0, 0, 0, 0); V(0, 0, 1, 1, 0); V(0, 1, 1, 1, 1);
                V(0, 0, 0, 0, 0); V(0, 1, 1, 1, 1); V(0, 1, 0, 0, 1);
            }
            else if (normal == Vector3.UnitY) // Top (Y+)
            {
                // Face at Y=1.
                // CCW looking from Top: (0,1,1) -> (1,1,1) -> (1,1,0) - Wait, this was CW.

                // Let's map X,Z. 
                // (0,1) -> (1,1) -> (1,0). This is CW.

                // We want CCW: (0,0) -> (1,0) -> (1,1) -> (0,1).
                // So verts: (0,1,0) -> (1,1,0) -> (1,1,1) -> (0,1,1).

                // Tri 1: (0,1,1) -> (1,1,1) -> (0,1,0). 
                //       (0,1) -> (1,1) -> (0,0)? No...

                // Let's use: (0,1,1) -> (1,1,1) -> (0,1,0) is weird diagonal.

                // Proper Quad CCW: (0,1,1) -> (1,1,1) -> (1,1,0) -> (0,1,0).

                // Tri 1: (0,1,1) -> (1,1,1) -> (0,1,0) -- wait (0,1,0) is bottom left? No (0,0).
                // Verts on top face:
                // TL: (0,1,1) [x=0, z=1]
                // TR: (1,1,1) [x=1, z=1]
                // BR: (1,1,0) [x=1, z=0]
                // BL: (0,1,0) [x=0, z=0]

                // CCW: TL -> BL -> BR. (0,1,1) -> (0,1,0) -> (1,1,0).
                //      TL -> BR -> TR. (0,1,1) -> (1,1,0) -> (1,1,1).

                V(0, 1, 1, 0, 0); V(1, 1, 0, 1, 1); V(0, 1, 0, 0, 1);
                V(0, 1, 1, 0, 0); V(1, 1, 1, 1, 0); V(1, 1, 0, 1, 1);
            }
            else if (normal == -Vector3.UnitY) // Bottom (Y-)
            {
                // Face at Y=0.
                // Looking from bottom up.
                // TL: (0,0,1). TR: (1,0,1). BR: (1,0,0). BL: (0,0,0).
                // CCW looking from bottom:
                // TL -> TR -> BR ??
                // Let's just mirror top.
                // (0,0,0) -> (1,0,0) -> (1,0,1) -> (0,0,1).
                // Tri 1: (0,0,0) -> (1,0,0) -> (1,0,1).
                // Tri 2: (0,0,0) -> (1,0,1) -> (0,0,1).

                V(0, 0, 0, 0, 0); V(1, 0, 0, 1, 0); V(1, 0, 1, 1, 1);
                V(0, 0, 0, 0, 0); V(1, 0, 1, 1, 1); V(0, 0, 1, 0, 1);
            }
        }

        public void Render(Shader shader)
        {
            if (!_isMeshGenerated) BuildMesh();

            GL.BindVertexArray(_vao);
            GL.DrawArrays(PrimitiveType.Triangles, 0, _vertexCount);
        }

        public void Dispose()
        {
            if (_isMeshGenerated)
            {
                GL.DeleteVertexArray(_vao);
                GL.DeleteBuffer(_vbo);
                _isMeshGenerated = false;
            }
        }
    }
}
