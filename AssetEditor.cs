using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using _3D_project.Graphics;
using ImGuiNET;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;
using SharpGLTF.Materials;
using SharpGLTF.Scenes;

namespace _3D_project
{
    public class AssetEditor : IDisposable
    {
        private List<EditorBlock> _blocks = new List<EditorBlock>();
        private EditorCamera _camera = new EditorCamera();
        private EditorGrid _grid = new EditorGrid();
        private Shader _blockShader;
        private Shader _lineShader;
        private Texture _atlas;

        private int _cubeVao, _cubeVbo;
        private int _cubeVertexCount;

        private EditorBlock? _hologramBlock;
        private const float ViewportLeft = 280f;
        private const float ToolbarHeight = 56f;

        private string? _currentAssetName;
        private bool _createAssetPopupOpen;
        private string _newAssetNameBuffer = "";

        // Logging
        private DateTime _lastLogTime;
        private const double LogInterval = 1.0; // Log every 1 second
        private string _logFilePath;

        public enum EditorTool { Place, Delete }
        public enum EditorPlaneLock { None, XY, YZ, ZX }
        private EditorTool _editorTool = EditorTool.Place;
        private EditorPlaneLock _editorPlaneLock = EditorPlaneLock.None;

        public AssetEditor()
        {
            _blockShader = new Shader("Resources/Shaders/BlockShader.vert", "Resources/Shaders/BlockShader.frag");
            _lineShader = new Shader("Resources/Shaders/LineShader.vert", "Resources/Shaders/LineShader.frag");
            _atlas = new Texture();
            CreateCubeMesh();
            _camera.FocusCenter(16f);
            
            // Initialize logging
            _logFilePath = Path.Combine(AppContext.BaseDirectory, "editor_debug.log");
            try { File.Delete(_logFilePath); } catch { }
            Log("=== Editor Debug Log Started ===");
        }

        private void CreateCubeMesh()
        {
            // Simple cube from 0,0,0 to 1,1,1
            float[] vertices = {
                // Front
                0,0,1, 0,0, 0,0,1,  1,0,1, 1,0, 0,0,1,  1,1,1, 1,1, 0,0,1,
                0,0,1, 0,0, 0,0,1,  1,1,1, 1,1, 0,0,1,  0,1,1, 0,1, 0,0,1,
                // Back
                1,0,0, 0,0, 0,0,-1, 0,0,0, 1,0, 0,0,-1, 0,1,0, 1,1, 0,0,-1,
                1,0,0, 0,0, 0,0,-1, 0,1,0, 1,1, 0,0,-1, 1,1,0, 0,1, 0,0,-1,
                // Right
                1,0,1, 0,0, 1,0,0,  1,0,0, 1,0, 1,0,0,  1,1,0, 1,1, 1,0,0,
                1,0,1, 0,0, 1,0,0,  1,1,0, 1,1, 1,0,0,  1,1,1, 0,1, 1,0,0,
                // Left
                0,0,0, 0,0, -1,0,0, 0,0,1, 1,0, -1,0,0, 0,1,1, 1,1, -1,0,0,
                0,0,0, 0,0, -1,0,0, 0,1,1, 1,1, -1,0,0, 0,1,0, 0,1, -1,0,0,
                // Top
                0,1,1, 0,0, 0,1,0,  1,1,1, 1,0, 0,1,0,  1,1,0, 1,1, 0,1,0,
                0,1,1, 0,0, 0,1,0,  1,1,0, 1,1, 0,1,0,  0,1,0, 0,1, 0,1,0,
                // Bottom
                0,0,0, 0,0, 0,-1,0, 1,0,0, 1,0, 0,-1,0, 1,0,1, 1,1, 0,-1,0,
                0,0,0, 0,0, 0,-1,0, 1,0,1, 1,1, 0,-1,0, 0,0,1, 0,1, 0,-1,0
            };

            _cubeVertexCount = vertices.Length / 8;
            _cubeVao = GL.GenVertexArray();
            _cubeVbo = GL.GenBuffer();
            GL.BindVertexArray(_cubeVao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _cubeVbo);
            GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);

            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 8 * sizeof(float), 0);
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 8 * sizeof(float), 3 * sizeof(float));
            GL.EnableVertexAttribArray(2);
            GL.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, 8 * sizeof(float), 5 * sizeof(float));
        }

        public void Update(float dt, KeyboardState input, MouseState mouse, Vector2 clientSize, Vector2 framebufferSize)
        {
            float vpW = clientSize.X - ViewportLeft;
            float vpH = clientSize.Y;
            float scaleX = framebufferSize.X / clientSize.X;
            float scaleY = framebufferSize.Y / clientSize.Y;

            // Mouse position in client space, adjusted for DPI scaling if needed
            float mouseX = mouse.X;
            float mouseY = mouse.Y;
            
            // Adjust if mouse coordinates are in framebuffer space instead of client space
            if (mouse.X > clientSize.X * 1.1f) mouseX = mouse.X / scaleX;
            if (mouse.Y > clientSize.Y * 1.1f) mouseY = mouse.Y / scaleY;

            // Check if mouse is within the editor viewport
            bool inViewport = mouseX >= ViewportLeft && mouseY > ToolbarHeight && mouseX < clientSize.X && mouseY < clientSize.Y;
            if (!inViewport) { _hologramBlock = null; return; }

            if (mouse.IsButtonDown(MouseButton.Right)) _camera.Orbit(mouse.Delta.X, mouse.Delta.Y);
            if (mouse.IsButtonDown(MouseButton.Middle)) _camera.Pan(mouse.Delta.X, mouse.Delta.Y);
            if (mouse.ScrollDelta.Y != 0) _camera.Zoom(mouse.ScrollDelta.Y);

            if (vpH > 0)
            {
                _camera.SetAspect(vpW, vpH);
                UpdateHologram(mouseX, mouseY, vpW, vpH);
            }
        }

        private void UpdateHologram(float mouseX, float mouseY, float vpW, float vpH)
        {
            var (origin, direction) = _camera.GetRayFromViewport(ViewportLeft, 0, vpW, vpH, mouseX, mouseY);

            float bestT = float.MaxValue;
            EditorBlock? hitBlock = null;
            Vector3i hitNormal = Vector3i.Zero;

            foreach (var block in _blocks)
            {
                if (RayAABB(origin, direction, block.Position, block.Position + Vector3.One, out float t, out Vector3i normal) && t < bestT)
                {
                    bestT = t;
                    hitBlock = block;
                    hitNormal = normal;
                }
            }

            if (_editorTool == EditorTool.Delete)
            {
                _hologramBlock = hitBlock != null ? new EditorBlock(hitBlock.Position) { Color = new Vector4(1.0f, 0.2f, 0.2f, 0.5f) } : null;
                return;
            }

            Vector3i placePos;
            if (hitBlock != null)
            {
                placePos = new Vector3i((int)hitBlock.Position.X, (int)hitBlock.Position.Y, (int)hitBlock.Position.Z) + hitNormal;
            }
            else
            {
                // Default plane lock: use Z-plane (ground) for better placement feedback
                Vector3 planeNormal = _editorPlaneLock == EditorPlaneLock.XY ? Vector3.UnitZ : _editorPlaneLock == EditorPlaneLock.YZ ? Vector3.UnitX : (_editorPlaneLock == EditorPlaneLock.ZX ? Vector3.UnitY : Vector3.UnitZ);
                float denom = Vector3.Dot(planeNormal, direction);
                if (MathF.Abs(denom) < 1e-6f) { _hologramBlock = null; return; }
                
                float t = Vector3.Dot(-origin, planeNormal) / denom;
                if (t <= 0 || t >= 200f) { _hologramBlock = null; return; }
                
                Vector3 worldPos = origin + direction * t;
                placePos = new Vector3i((int)MathF.Floor(worldPos.X), (int)MathF.Floor(worldPos.Y), (int)MathF.Floor(worldPos.Z));
            }

            if (_editorPlaneLock == EditorPlaneLock.XY) placePos.Z = 0;
            else if (_editorPlaneLock == EditorPlaneLock.YZ) placePos.X = 0;
            else if (_editorPlaneLock == EditorPlaneLock.ZX) placePos.Y = 0;

            _hologramBlock = new EditorBlock(new Vector3(placePos.X, placePos.Y, placePos.Z)) { Color = new Vector4(0.5f, 0.8f, 1.0f, 0.4f) };
            
            // Log every second
            if ((DateTime.Now - _lastLogTime).TotalSeconds > LogInterval)
            {
                Vector3 planeNormal = _editorPlaneLock == EditorPlaneLock.XY ? Vector3.UnitZ : _editorPlaneLock == EditorPlaneLock.YZ ? Vector3.UnitX : Vector3.UnitY;
                float t = Vector3.Dot(-origin, planeNormal) / Vector3.Dot(planeNormal, direction);
                Vector3 worldPos = origin + direction * t;
                
                Log($"Mouse: ({mouseX:F2}, {mouseY:F2}) | Ray Origin: ({origin.X:F2}, {origin.Y:F2}, {origin.Z:F2}) | Ray Dir: ({direction.X:F4}, {direction.Y:F4}, {direction.Z:F4}) | PlaneNormal: ({planeNormal.X}, {planeNormal.Y}, {planeNormal.Z}) | t: {t:F2} | WorldPos: ({worldPos.X:F2}, {worldPos.Y:F2}, {worldPos.Z:F2}) | PlacePos: ({placePos.X}, {placePos.Y}, {placePos.Z}) | HologramBlock: ({_hologramBlock.Position.X:F0}, {_hologramBlock.Position.Y:F0}, {_hologramBlock.Position.Z:F0})");
                _lastLogTime = DateTime.Now;
            }
        }

        private void Log(string message)
        {
            try
            {
                string logMessage = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}";
                File.AppendAllText(_logFilePath, logMessage + Environment.NewLine);
            }
            catch { }
        }

        private EditorBlock? FindBlockAt(Vector3i pos) => _blocks.FirstOrDefault(b => new Vector3i((int)b.Position.X, (int)b.Position.Y, (int)b.Position.Z) == pos);

        private bool RayAABB(Vector3 origin, Vector3 dir, Vector3 min, Vector3 max, out float t, out Vector3i normal)
        {
            const float eps = 1e-10f;
            Vector3 invDir = new Vector3(1.0f / (MathF.Abs(dir.X) < eps ? eps : dir.X), 1.0f / (MathF.Abs(dir.Y) < eps ? eps : dir.Y), 1.0f / (MathF.Abs(dir.Z) < eps ? eps : dir.Z));
            
            float tmin = float.NegativeInfinity, tmax = float.PositiveInfinity;
            for (int i = 0; i < 3; i++)
            {
                float minV = i == 0 ? min.X : i == 1 ? min.Y : min.Z;
                float maxV = i == 0 ? max.X : i == 1 ? max.Y : max.Z;
                float originV = i == 0 ? origin.X : i == 1 ? origin.Y : origin.Z;
                float invDirV = i == 0 ? invDir.X : i == 1 ? invDir.Y : invDir.Z;
                float t0 = (minV - originV) * invDirV;
                float t1 = (maxV - originV) * invDirV;
                tmin = MathF.Max(tmin, MathF.Min(t0, t1));
                tmax = MathF.Min(tmax, MathF.Max(t0, t1));
            }
            
            if (tmax < MathF.Max(0, tmin)) { t = 0; normal = Vector3i.Zero; return false; }
            
            t = tmin;
            Vector3 d = (origin + dir * t) - (min + max) * 0.5f;
            const float bias = 1.0001f;
            normal = MathF.Abs(d.X) > MathF.Abs(d.Y) * bias && MathF.Abs(d.X) > MathF.Abs(d.Z) * bias ? new Vector3i(d.X > 0 ? 1 : -1, 0, 0)
                   : MathF.Abs(d.Y) > MathF.Abs(d.X) * bias && MathF.Abs(d.Y) > MathF.Abs(d.Z) * bias ? new Vector3i(0, d.Y > 0 ? 1 : -1, 0)
                   : new Vector3i(0, 0, d.Z > 0 ? 1 : -1);
            return true;
        }

        public void Render(Vector2 clientSize, Vector2 framebufferSize)
        {
            float vpW = clientSize.X - ViewportLeft;
            float vpH = clientSize.Y;
            if (vpW <= 0 || vpH <= 0) return;

            // Viewport uses pixels! Scale logical units by DPI factor
            float scaleX = framebufferSize.X / clientSize.X;
            float scaleY = framebufferSize.Y / clientSize.Y;

            int vpX = (int)(ViewportLeft * scaleX);
            int vpY = 0; // OpenGL origin is bottom-left
            int vpwPx = (int)(vpW * scaleX);
            int vphPx = (int)(vpH * scaleY);

            GL.Viewport(vpX, vpY, vpwPx, vphPx);
            GL.Scissor(vpX, vpY, vpwPx, vphPx);
            GL.Enable(EnableCap.ScissorTest);
            GL.ClearColor(0.12f, 0.12f, 0.14f, 1.0f);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            _blockShader.Use();
            _atlas.Bind();
            _blockShader.SetMatrix4("view", _camera.GetViewMatrix());
            _blockShader.SetMatrix4("projection", _camera.GetProjectionMatrix());
            _blockShader.SetVector3("viewPos", _camera.Position);
            _blockShader.SetFloat("fogNear", 200f);
            _blockShader.SetFloat("fogFar", 500f);

            GL.BindVertexArray(_cubeVao);
            foreach (var block in _blocks)
            {
                _blockShader.SetMatrix4("model", block.GetModelMatrix());
                _blockShader.SetVector4("overrideColor", block.Color);
                _blockShader.SetBool("useOverrideColor", true);
                GL.DrawArrays(PrimitiveType.Triangles, 0, _cubeVertexCount);
            }

            if (_hologramBlock != null)
            {
                GL.Enable(EnableCap.Blend);
                GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
                _blockShader.SetMatrix4("model", _hologramBlock.GetModelMatrix());
                _blockShader.SetVector4("overrideColor", _hologramBlock.Color);
                _blockShader.SetBool("useOverrideColor", true);
                GL.DrawArrays(PrimitiveType.Triangles, 0, _cubeVertexCount);
                GL.Disable(EnableCap.Blend);
            }
            _blockShader.SetBool("useOverrideColor", false);

            _grid.Draw(_lineShader, _camera.GetViewMatrix(), _camera.GetProjectionMatrix());

            GL.Disable(EnableCap.ScissorTest);
        }

        public void HandleClick(MouseButton button)
        {
            if (button != MouseButton.Left || _hologramBlock == null) return;

            Vector3i pos = new Vector3i((int)_hologramBlock.Position.X, (int)_hologramBlock.Position.Y, (int)_hologramBlock.Position.Z);
            if (_editorTool == EditorTool.Place)
            {
                if (!_blocks.Any(b => b.Position == _hologramBlock.Position))
                    _blocks.Add(new EditorBlock(_hologramBlock.Position));
            }
            else if (_editorTool == EditorTool.Delete)
            {
                var block = FindBlockAt(pos);
                if (block != null) _blocks.Remove(block);
            }
        }

        public void BuildUI(Vector2 clientSize)
        {
            // Left Panel
            ImGui.SetNextWindowPos(new System.Numerics.Vector2(0, 0));
            ImGui.SetNextWindowSize(new System.Numerics.Vector2(ViewportLeft, clientSize.Y));
            ImGui.Begin("Asset Library", ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove);

            if (ImGui.Button("Create Asset", new System.Numerics.Vector2(-1, 0)))
            {
                _newAssetNameBuffer = _currentAssetName ?? "";
                _createAssetPopupOpen = true;
            }
            if (_createAssetPopupOpen && !ImGui.IsPopupOpen("New Asset"))
                ImGui.OpenPopup("New Asset");

            if (ImGui.BeginPopupModal("New Asset", ref _createAssetPopupOpen, ImGuiWindowFlags.AlwaysAutoResize))
            {
                ImGui.Text("Asset name:");
                ImGui.SetNextItemWidth(220);
                ImGui.InputText("##assetname", ref _newAssetNameBuffer, 128);
                if (ImGui.Button("Create"))
                {
                    _currentAssetName = string.IsNullOrWhiteSpace(_newAssetNameBuffer) ? "Untitled" : _newAssetNameBuffer.Trim();
                    _blocks.Clear();
                    _camera.FocusCenter(16f);
                    _createAssetPopupOpen = false;
                    ImGui.CloseCurrentPopup();
                }
                ImGui.SameLine();
                if (ImGui.Button("Cancel")) { _createAssetPopupOpen = false; ImGui.CloseCurrentPopup(); }
                ImGui.EndPopup();
            }

            ImGui.Separator();
            if (!string.IsNullOrEmpty(_currentAssetName))
            {
                ImGui.Text($"Editing: {_currentAssetName}");
                if (ImGui.Button("Save GLB", new System.Numerics.Vector2(-1, 0)))
                    SaveAsset(_currentAssetName);
            }
            else ImGui.TextDisabled("Create an asset to edit");

            ImGui.Separator();
            ImGui.Text("Blocks Count: " + _blocks.Count);

            ImGui.End();

            // Toolbar
            float vpW = clientSize.X - ViewportLeft;
            ImGui.SetNextWindowPos(new System.Numerics.Vector2(ViewportLeft, 0));
            ImGui.SetNextWindowSize(new System.Numerics.Vector2(vpW, ToolbarHeight));
            ImGui.Begin("Editor Toolbar", ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoScrollbar);

            ImGui.Text("Tool:"); ImGui.SameLine();
            if (ImGui.RadioButton("Place", _editorTool == EditorTool.Place)) _editorTool = EditorTool.Place; ImGui.SameLine();
            if (ImGui.RadioButton("Delete", _editorTool == EditorTool.Delete)) _editorTool = EditorTool.Delete;

            ImGui.SameLine(); ImGui.Text("  Plane:"); ImGui.SameLine();
            if (ImGui.RadioButton("None", _editorPlaneLock == EditorPlaneLock.None)) _editorPlaneLock = EditorPlaneLock.None; ImGui.SameLine();
            if (ImGui.RadioButton("XY", _editorPlaneLock == EditorPlaneLock.XY)) _editorPlaneLock = EditorPlaneLock.XY; ImGui.SameLine();
            if (ImGui.RadioButton("YZ", _editorPlaneLock == EditorPlaneLock.YZ)) _editorPlaneLock = EditorPlaneLock.YZ; ImGui.SameLine();
            if (ImGui.RadioButton("ZX", _editorPlaneLock == EditorPlaneLock.ZX)) _editorPlaneLock = EditorPlaneLock.ZX;

            ImGui.SameLine();
            if (ImGui.Button("Focus")) _camera.FocusCenter(16f);

            ImGui.SameLine();
            ImGui.TextDisabled("LMB place/delete | RMB orbit | MMB pan | Scroll zoom");

            ImGui.End();
        }

        public void SaveAsset(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            string dir = Path.Combine(AppContext.BaseDirectory, "Assets");
            try { Directory.CreateDirectory(dir); } catch { }
            string path = Path.Combine(dir, name.TrimEnd() + ".glb");

            var meshBuilder = new MeshBuilder<MaterialBuilder, VertexPositionNormal, VertexEmpty, VertexEmpty>("VoxelMesh");
            var material = new MaterialBuilder("mat").WithMetallicRoughnessShader();
            var prim = meshBuilder.UsePrimitive(material);

            foreach (var block in _blocks)
            {
                AddCubeToMesh(prim, block);
            }

            var scene = new SceneBuilder();
            scene.AddRigidMesh(meshBuilder, System.Numerics.Matrix4x4.Identity);
            var model = scene.ToGltf2();
            using (var fs = File.Create(path)) model.WriteGLB(fs);
        }

        private void AddCubeToMesh(PrimitiveBuilder<MaterialBuilder, VertexPositionNormal, VertexEmpty, VertexEmpty> prim, EditorBlock block)
        {
            // Simplified: Add 12 triangles for the cube
            void AddFace(Vector3 n, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 v4)
            {
                var norm = new System.Numerics.Vector3(n.X, n.Y, n.Z);
                var p1 = new System.Numerics.Vector3(v1.X, v1.Y, v1.Z);
                var p2 = new System.Numerics.Vector3(v2.X, v2.Y, v2.Z);
                var p3 = new System.Numerics.Vector3(v3.X, v3.Y, v3.Z);
                var p4 = new System.Numerics.Vector3(v4.X, v4.Y, v4.Z);

                var vert1 = new VertexBuilder<VertexPositionNormal, VertexEmpty, VertexEmpty>(new VertexPositionNormal(p1, norm));
                var vert2 = new VertexBuilder<VertexPositionNormal, VertexEmpty, VertexEmpty>(new VertexPositionNormal(p2, norm));
                var vert3 = new VertexBuilder<VertexPositionNormal, VertexEmpty, VertexEmpty>(new VertexPositionNormal(p3, norm));
                var vert4 = new VertexBuilder<VertexPositionNormal, VertexEmpty, VertexEmpty>(new VertexPositionNormal(p4, norm));
                prim.AddTriangle(vert1, vert2, vert3);
                prim.AddTriangle(vert1, vert3, vert4);
            }

            Vector3 p = block.Position;
            AddFace(new Vector3(0, 0, 1), p + new Vector3(0, 0, 1), p + new Vector3(1, 0, 1), p + new Vector3(1, 1, 1), p + new Vector3(0, 1, 1)); // Front
            AddFace(new Vector3(0, 0, -1), p + new Vector3(1, 0, 0), p + new Vector3(0, 0, 0), p + new Vector3(0, 1, 0), p + new Vector3(1, 1, 0)); // Back
            AddFace(new Vector3(1, 0, 0), p + new Vector3(1, 0, 1), p + new Vector3(1, 0, 0), p + new Vector3(1, 1, 0), p + new Vector3(1, 1, 1)); // Right
            AddFace(new Vector3(-1, 0, 0), p + new Vector3(0, 0, 0), p + new Vector3(0, 0, 1), p + new Vector3(0, 1, 1), p + new Vector3(0, 1, 0)); // Left
            AddFace(new Vector3(0, 1, 0), p + new Vector3(0, 1, 1), p + new Vector3(1, 1, 1), p + new Vector3(1, 1, 0), p + new Vector3(0, 1, 0)); // Top
            AddFace(new Vector3(0, -1, 0), p + new Vector3(0, 0, 0), p + new Vector3(1, 0, 0), p + new Vector3(1, 0, 1), p + new Vector3(0, 0, 1)); // Bottom
        }

        public void Dispose()
        {
            _blockShader.Dispose();
            _lineShader.Dispose();
            _atlas.Dispose();
            _grid.Dispose();
            GL.DeleteVertexArray(_cubeVao);
            GL.DeleteBuffer(_cubeVbo);
        }
    }
}
