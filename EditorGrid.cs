using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using _3D_project.Graphics;
using System;
using System.Collections.Generic;

namespace _3D_project
{
    /// <summary>
    /// Draws the editor floor grid (XZ plane) and origin axes for the 3D Asset Editor.
    /// </summary>
    public class EditorGrid : IDisposable
    {
        private int _vao, _vbo;
        private int _vertexCount;
        private bool _disposed;

        private const int GridExtent = 16;  // lines from -GridExtent to +GridExtent
        private const float OriginAxisLength = 1.5f;
        private static readonly Vector3 GridColor = new Vector3(0.35f, 0.35f, 0.4f);
        private static readonly Vector3 OriginX = new Vector3(0.6f, 0.2f, 0.2f);
        private static readonly Vector3 OriginY = new Vector3(0.2f, 0.6f, 0.2f);
        private static readonly Vector3 OriginZ = new Vector3(0.2f, 0.2f, 0.6f);

        public EditorGrid()
        {
            var vertices = new List<float>();

            // Floor grid on XZ at Y=0
            for (int i = -GridExtent; i <= GridExtent; i++)
            {
                // Line along Z at X=i
                AddLine(vertices, new Vector3(i, 0, -GridExtent), new Vector3(i, 0, GridExtent), GridColor);
                // Line along X at Z=i
                AddLine(vertices, new Vector3(-GridExtent, 0, i), new Vector3(GridExtent, 0, i), GridColor);
            }

            // Origin axes: X red, Y green, Z blue
            AddLine(vertices, Vector3.Zero, new Vector3(OriginAxisLength, 0, 0), OriginX);
            AddLine(vertices, Vector3.Zero, new Vector3(0, OriginAxisLength, 0), OriginY);
            AddLine(vertices, Vector3.Zero, new Vector3(0, 0, OriginAxisLength), OriginZ);

            _vertexCount = vertices.Count / 6;

            _vao = GL.GenVertexArray();
            _vbo = GL.GenBuffer();
            GL.BindVertexArray(_vao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, vertices.Count * sizeof(float), vertices.ToArray(), BufferUsageHint.StaticDraw);

            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 0);
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 3 * sizeof(float));

            GL.BindVertexArray(0);
        }

        private static void AddLine(List<float> vertices, Vector3 a, Vector3 b, Vector3 color)
        {
            vertices.Add(a.X); vertices.Add(a.Y); vertices.Add(a.Z);
            vertices.Add(color.X); vertices.Add(color.Y); vertices.Add(color.Z);
            vertices.Add(b.X); vertices.Add(b.Y); vertices.Add(b.Z);
            vertices.Add(color.X); vertices.Add(color.Y); vertices.Add(color.Z);
        }

        public void Draw(Shader shader, Matrix4 view, Matrix4 projection)
        {
            shader.Use();
            shader.SetMatrix4("view", view);
            shader.SetMatrix4("projection", projection);

            GL.BindVertexArray(_vao);
            GL.DrawArrays(PrimitiveType.Lines, 0, _vertexCount);
            GL.BindVertexArray(0);
        }

        public void Dispose()
        {
            if (_disposed) return;
            GL.DeleteBuffer(_vbo);
            GL.DeleteVertexArray(_vao);
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
