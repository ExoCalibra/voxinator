using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using _3D_project.Graphics;
using _3D_project.World;
using System;
using System.Diagnostics;
using System.IO;
using ImGuiNET;
using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;
using SharpGLTF.Materials;
using SharpGLTF.Scenes;

namespace _3D_project
{
    public enum GameState
    {
        MainMenu,       // White screen, PLAY / EXIT
        GameSetupMenu,  // Seed, game values, START GAME / 3D ASSET EDITOR / BACK
        Playing,
        Settings,
        AssetEditor
    }

    public class Game : GameWindow
    {
        private Camera _camera = null!;
        private Shader _shader = null!;
        private World.World _world = null!;
        private bool _firstMove = true;
        private Texture _atlas = null!;
        private bool _isFlyMode = false;

        private Vector3 _velocity;
        private bool _isGrounded;
        private const float Gravity = -32.0f;

        // UI and Settings
        private ImGuiController _controller = null!;
        private UserSettings _settings = new UserSettings();
        private GameState _state = GameState.MainMenu;

        private bool _escPressedLastFrame = false;
        private float _breakCooldown = 0f;
        private const float MaxBreakCooldown = 0.15f;

        // FPS Metrics
        private List<double> _frameTimeBuffer = new List<double>();
        private const int MaxFrameSamples = 1000;
        private double _avgFps, _onePercentLow, _zeroOnePercentLow;
        private double _statUpdateTimer = 0;

        // 3D Asset Editor Component
        private AssetEditor _assetEditor = null!;

        public Game(int width, int height, string title, int seed, int renderDistance, IWorldGenerator generator) : base(GameWindowSettings.Default, new NativeWindowSettings() { ClientSize = (width, height), Title = title })
        {
            _world = new World.World(seed, generator);
            _world.RenderDistance = renderDistance;

            _settings.Seed = seed;
            _settings.RenderDistance = renderDistance;

            if (generator is DetailedGenerator) _settings.SelectedGen = WorldGenType.Detailed;
            else if (generator is BasicGenerator) _settings.SelectedGen = WorldGenType.Basic;
            else _settings.SelectedGen = WorldGenType.Overworld;
        }

        protected override void OnLoad()
        {
            base.OnLoad();

            GL.ClearColor(0.5f, 0.7f, 1.0f, 1.0f); // Sky blue
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace); // Enable face culling for performance

            // Ensure world is updated once to load initial chunks
            _world.Update(new Vector3(8, 0, 8), _settings.EnableCaching, _settings.MultithreadedGen);

            // Wait for spawn chunk to be ready
            Vector2i spawnChunk = new Vector2i(0, 0);
            while (!_world.IsChunkReady(spawnChunk))
            {
                // Active wait for initial frame only
                System.Threading.Thread.Sleep(1);
            }

            int surfaceHeight = _world.GetSurfaceHeight(8, 8);

            // Spawn height calculation:
            // Feet at surfaceHeight + 2.0f (Safety offset)
            _camera = new Camera(new Vector3(8, surfaceHeight + 4.8f, 8), Size.X / (float)Size.Y);
            _camera.Fov = _settings.Fov;

            _shader = new Shader("Resources/Shaders/BlockShader.vert", "Resources/Shaders/BlockShader.frag");
            _atlas = new Texture();
            _controller = new ImGuiController(ClientSize.X, ClientSize.Y, FramebufferSize.X, FramebufferSize.Y);
            _assetEditor = new AssetEditor();

            CursorState = CursorState.Normal;
        }

        protected override void OnRenderFrame(FrameEventArgs e)
        {
            base.OnRenderFrame(e);

            // Update FPS metrics buffer
            _frameTimeBuffer.Add(e.Time);
            if (_frameTimeBuffer.Count > MaxFrameSamples) _frameTimeBuffer.RemoveAt(0);

            _statUpdateTimer += e.Time;
            if (_statUpdateTimer > 0.1) // Update stats every 100ms
            {
                UpdateFpsStats();
                _statUpdateTimer = 0;
            }

            // Clear color by state
            if (_state == GameState.MainMenu || _state == GameState.GameSetupMenu)
                GL.ClearColor(1.0f, 1.0f, 1.0f, 1.0f); // White for menus
            else if (_state == GameState.AssetEditor)
                GL.ClearColor(0.12f, 0.12f, 0.14f, 1.0f); // Dark for editor
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            if (_state == GameState.MainMenu || _state == GameState.GameSetupMenu || _state == GameState.AssetEditor)
                GL.ClearColor(0.5f, 0.7f, 1.0f, 1.0f); // Restore for game

            if (_state == GameState.Playing)
            {
                _shader.Use();
                _atlas.Bind();

                // Dynamic Fog - Pushed further as requested
                float rd = _world.RenderDistance;
                float fogFar = rd * Chunk.SizeX * 1.5f; // Pushed from 0.9
                float fogNear = rd * Chunk.SizeX * 0.8f; // Pushed from 0.5

                _shader.SetFloat("fogNear", fogNear);
                _shader.SetFloat("fogFar", fogFar);

                // Set matrices
                _shader.SetMatrix4("model", OpenTK.Mathematics.Matrix4.Identity);
                _shader.SetMatrix4("view", _camera.GetViewMatrix());
                _shader.SetMatrix4("projection", _camera.GetProjectionMatrix());
                _shader.SetVector3("viewPos", _camera.Position);

                _world.Render(_shader, _camera.Position);
            }
            else if (_state == GameState.AssetEditor)
            {
                _assetEditor.Render(new Vector2(ClientSize.X, ClientSize.Y), new Vector2(FramebufferSize.X, FramebufferSize.Y));
                GL.Viewport(0, 0, FramebufferSize.X, FramebufferSize.Y);
            }

            _controller.Render();

            SwapBuffers();
        }

        protected override void OnUpdateFrame(FrameEventArgs e)
        {
            base.OnUpdateFrame(e);

            _controller.Update(this, (float)e.Time);

            var input = KeyboardState;

            bool escDown = input.IsKeyDown(Keys.Escape);
            if (escDown && !_escPressedLastFrame)
            {
                if (_state == GameState.Playing)
                {
                    _state = GameState.GameSetupMenu;
                    CursorState = CursorState.Normal;
                }
                else if (_state == GameState.Settings || _state == GameState.AssetEditor)
                {
                    _state = GameState.GameSetupMenu;
                }
                else if (_state == GameState.GameSetupMenu)
                {
                    _state = GameState.MainMenu;
                }
            }
            _escPressedLastFrame = escDown;

            BuildUI();

            if (_state == GameState.AssetEditor)
            {
                _assetEditor.Update((float)e.Time, input, MouseState, new Vector2(ClientSize.X, ClientSize.Y), new Vector2(FramebufferSize.X, FramebufferSize.Y));
                return;
            }

            if (_state != GameState.Playing) return;

            if (e.Time > 0.5)
            {
                // console log could go here, but let's keep it clean
            }

            HandleBlockBreaking((float)e.Time);

            if (!IsFocused)
            {
                return;
            }

            if (input.IsKeyPressed(Keys.V))
            {
                _isFlyMode = !_isFlyMode;
                _velocity = OpenTK.Mathematics.Vector3.Zero;
                System.Console.WriteLine($"Fly Mode: {(_isFlyMode ? "ON" : "OFF")}");
            }

            // Physics/Gravity
            if (!_isFlyMode)
            {
                if (!_isGrounded)
                {
                    _velocity.Y += Gravity * (float)e.Time;
                }
                else if (_velocity.Y < 0)
                {
                    _velocity.Y = 0;
                }

                // Jump
                bool jumpPressed = _settings.Bunnyhop ? input.IsKeyDown(Keys.Space) : input.IsKeyPressed(Keys.Space);
                if (jumpPressed && _isGrounded)
                {
                    _velocity.Y = _settings.JumpForce;
                    _isGrounded = false;
                }
            }

            // Render Distance Controls moved to settings, but keeping P/O for legacy
            if (input.IsKeyPressed(Keys.P)) { _world.RenderDistance++; _settings.RenderDistance = _world.RenderDistance; }
            if (input.IsKeyPressed(Keys.O)) { if (_world.RenderDistance > 1) { _world.RenderDistance--; _settings.RenderDistance = _world.RenderDistance; } }

            const float sensitivity = 0.2f;

            OpenTK.Mathematics.Vector3 moveDir = OpenTK.Mathematics.Vector3.Zero;
            if (input.IsKeyDown(Keys.W))
                moveDir += OpenTK.Mathematics.Vector3.Normalize(new OpenTK.Mathematics.Vector3(_camera.Front.X, _isFlyMode ? _camera.Front.Y : 0, _camera.Front.Z));
            if (input.IsKeyDown(Keys.S))
                moveDir -= OpenTK.Mathematics.Vector3.Normalize(new OpenTK.Mathematics.Vector3(_camera.Front.X, _isFlyMode ? _camera.Front.Y : 0, _camera.Front.Z));
            if (input.IsKeyDown(Keys.A))
                moveDir -= _camera.Right;
            if (input.IsKeyDown(Keys.D))
                moveDir += _camera.Right;

            if (_isFlyMode)
            {
                if (input.IsKeyDown(Keys.Space)) moveDir += OpenTK.Mathematics.Vector3.UnitY;
                if (input.IsKeyDown(Keys.LeftControl)) moveDir -= OpenTK.Mathematics.Vector3.UnitY;
            }

            OpenTK.Mathematics.Vector3 playerSize = new OpenTK.Mathematics.Vector3(0.6f, 2.8f, 0.6f);
            float eyeOffset = 1.2f; // Camera is 1.2 units above center (total height 2.8, so eye is 2.6 from feet)

            OpenTK.Mathematics.Vector3 lastPos = _camera.Position;
            float speed = _isFlyMode ? 30.0f : _settings.WalkSpeed;

            // Horizontal Movement (X)
            if (moveDir.X != 0)
            {
                _camera.Position += new OpenTK.Mathematics.Vector3(moveDir.X, 0, 0) * speed * (float)e.Time;
                if (!_isFlyMode && _world.IsCollision(_camera.Position - new OpenTK.Mathematics.Vector3(0, eyeOffset, 0), playerSize))
                    _camera.Position = new OpenTK.Mathematics.Vector3(lastPos.X, _camera.Position.Y, _camera.Position.Z);
            }

            // Horizontal Movement (Z)
            lastPos = _camera.Position;
            if (moveDir.Z != 0)
            {
                _camera.Position += new OpenTK.Mathematics.Vector3(0, 0, moveDir.Z) * speed * (float)e.Time;
                if (!_isFlyMode && _world.IsCollision(_camera.Position - new OpenTK.Mathematics.Vector3(0, eyeOffset, 0), playerSize))
                    _camera.Position = new OpenTK.Mathematics.Vector3(_camera.Position.X, _camera.Position.Y, lastPos.Z);
            }

            // Vertical Movement
            lastPos = _camera.Position;
            if (_isFlyMode)
            {
                _camera.Position += new Vector3(0, moveDir.Y, 0) * speed * (float)e.Time;
                _isGrounded = false;
            }
            else
            {
                _camera.Position += new Vector3(0, _velocity.Y, 0) * (float)e.Time;

                if (_world.IsCollision(_camera.Position - new Vector3(0, eyeOffset, 0), playerSize))
                {
                    _camera.Position = new Vector3(_camera.Position.X, lastPos.Y, _camera.Position.Z);
                    _velocity.Y = 0;
                }

                // Robust Grounded Check: Check slightly below the player's current position
                _isGrounded = _world.IsCollision(_camera.Position - new Vector3(0, eyeOffset + 0.1f, 0), playerSize);
            }

            var mouse = MouseState;

            if (_firstMove)
            {
                _firstMove = false;
            }
            else
            {
                var deltaX = mouse.Delta.X;
                var deltaY = mouse.Delta.Y;

                _camera.Yaw += deltaX * sensitivity;
                _camera.Pitch -= deltaY * sensitivity;
            }

            _world.Update(_camera.Position, _settings.EnableCaching, _settings.MultithreadedGen);
        }

        private void BuildUI()
        {
            if (_state != GameState.MainMenu && _state != GameState.GameSetupMenu)
            {
                // HUD - Top Left (hidden on main/setup menus)
                // Outlined text: readable on both black and white backgrounds
                ImGui.SetNextWindowPos(new System.Numerics.Vector2(10, 10));
                ImGui.Begin("HUD", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.AlwaysAutoResize);

                ImGui.SetWindowFontScale(_settings.HudScale);

                long memory = Process.GetCurrentProcess().WorkingSet64 / 1024 / 1024;
                HUDTextOutlined($"RAM: {memory} MB");
                HUDTextOutlined($"Pos: {_camera.Position.X:F1}, {_camera.Position.Y:F1}, {_camera.Position.Z:F1}");
                HUDTextOutlined($"FPS: {1.0 / ImGui.GetIO().DeltaTime:F0}");
                HUDTextOutlined($"AVG: {_avgFps:F0}");
                HUDTextOutlined($"1%: {_onePercentLow:F0}");
                HUDTextOutlined($"0.1%: {_zeroOnePercentLow:F0}");
                HUDTextOutlined($"FT: {ImGui.GetIO().DeltaTime * 1000:F1} ms");

                ImGui.End();

                // ExoCalibra Tag
                ImGui.SetNextWindowPos(new System.Numerics.Vector2((float)Size.X - 120, (float)Size.Y - 40));
                ImGui.Begin("Tag", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.AlwaysAutoResize);
                HUDTextOutlined("ExoCalibra");
                ImGui.End();
            }

            if (_state == GameState.MainMenu)
            {
                PushMenuLightTheme();
                ImGui.SetNextWindowSize(new System.Numerics.Vector2(400, 290));
                ImGui.SetNextWindowPos(new System.Numerics.Vector2((float)ClientSize.X / 2 - 200, (float)ClientSize.Y / 2 - 145));
                ImGui.Begin("Main Menu", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground);

                ImGui.SetWindowFontScale(2.0f);
                ImGui.Text("3D VOXEL ENGINE");
                ImGui.SetWindowFontScale(1.2f);
                ImGui.Dummy(new System.Numerics.Vector2(0, 30));

                if (ImGui.Button("PLAY", new System.Numerics.Vector2(380, 60)))
                {
                    _state = GameState.GameSetupMenu;
                }
                ImGui.Dummy(new System.Numerics.Vector2(0, 10));
                if (ImGui.Button("3D MODEL LIBRARY & EDITOR", new System.Numerics.Vector2(380, 60)))
                {
                    _state = GameState.AssetEditor;
                }
                ImGui.Dummy(new System.Numerics.Vector2(0, 10));
                if (ImGui.Button("EXIT", new System.Numerics.Vector2(380, 60)))
                {
                    Close();
                }
                ImGui.PopStyleColor(13);
                ImGui.End();
            }
            else if (_state == GameState.GameSetupMenu)
            {
                BuildGameSetupMenuUI();
            }
            else if (_state == GameState.Settings)
            {
                ImGui.SetNextWindowSize(new System.Numerics.Vector2(400, 500));
                ImGui.SetNextWindowPos(new System.Numerics.Vector2((float)Size.X / 2 - 200, (float)Size.Y / 2 - 250));
                ImGui.Begin("Settings");

                int seed = _settings.Seed;
                if (ImGui.InputInt("World Seed", ref seed)) _settings.Seed = seed;

                float ws = _settings.WalkSpeed;
                if (ImGui.SliderFloat("Walk Speed", ref ws, 5f, 50f)) _settings.WalkSpeed = ws;

                float jf = _settings.JumpForce;
                if (ImGui.SliderFloat("Jump Force", ref jf, 5f, 20f)) _settings.JumpForce = jf;

                int rd = _settings.RenderDistance;
                if (ImGui.SliderInt("Render Distance", ref rd, 2, 32))
                {
                    _settings.RenderDistance = rd;
                    _world.RenderDistance = rd;
                }

                float fov = _settings.Fov;
                if (ImGui.SliderFloat("FOV", ref fov, 30f, 120f))
                {
                    _settings.Fov = fov;
                    _camera.Fov = fov;
                }

                bool bh = _settings.Bunnyhop;
                if (ImGui.Checkbox("Bunnyhop", ref bh)) _settings.Bunnyhop = bh;

                bool cb = _settings.ContinuousBreaking;
                if (ImGui.Checkbox("Continuous Breaking", ref cb)) _settings.ContinuousBreaking = cb;

                bool ec = _settings.EnableCaching;
                if (ImGui.Checkbox("Background Chunk Caching", ref ec)) _settings.EnableCaching = ec;

                bool mt = _settings.MultithreadedGen;
                if (ImGui.Checkbox("Multithreaded Generation", ref mt)) _settings.MultithreadedGen = mt;

                float hs = _settings.HudScale;
                if (ImGui.SliderFloat("HUD Scale", ref hs, 1.0f, 4.0f)) _settings.HudScale = hs;

                ImGui.Separator();
                ImGui.Text("Generator Type");
                if (ImGui.RadioButton("Overworld (Tunnels)", _settings.SelectedGen == WorldGenType.Overworld)) _settings.SelectedGen = WorldGenType.Overworld;
                if (ImGui.RadioButton("Detailed", _settings.SelectedGen == WorldGenType.Detailed)) _settings.SelectedGen = WorldGenType.Detailed;
                if (ImGui.RadioButton("Basic", _settings.SelectedGen == WorldGenType.Basic)) _settings.SelectedGen = WorldGenType.Basic;

                if (ImGui.Button("REGENERATE WORLD", new System.Numerics.Vector2(380, 40)))
                {
                    // Simple world regen
                    _world.Dispose();
                    IWorldGenerator gen = _settings.SelectedGen switch
                    {
                        WorldGenType.Detailed => new DetailedGenerator(),
                        WorldGenType.Basic => new BasicGenerator(),
                        _ => new OverworldGenerator()
                    };

                    _world = new World.World(_settings.Seed, gen);
                    _world.RenderDistance = _settings.RenderDistance;

                    _world.Update(new Vector3(8, 0, 8), _settings.EnableCaching, _settings.MultithreadedGen);
                    int sh = _world.GetSurfaceHeight(8, 8);
                    _camera.Position = new Vector3(8, sh + 4, 8);
                }

                if (ImGui.Button("BACK", new System.Numerics.Vector2(380, 40)))
                {
                    _state = GameState.GameSetupMenu;
                }

                ImGui.End();
            }
            else if (_state == GameState.AssetEditor)
            {
                _assetEditor.BuildUI(new Vector2(ClientSize.X, ClientSize.Y));
            }
        }

        private void BuildGameSetupMenuUI()
        {
            PushMenuLightTheme();
            ImGui.SetNextWindowSize(new System.Numerics.Vector2(420, 560));
            ImGui.SetNextWindowPos(new System.Numerics.Vector2((float)ClientSize.X / 2 - 210, (float)ClientSize.Y / 2 - 260));
            ImGui.Begin("Game Setup", ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize);

            ImGui.Text("World & Game Settings");
            ImGui.Separator();

            int seed = _settings.Seed;
            if (ImGui.InputInt("Seed", ref seed)) _settings.Seed = seed;

            int rd = _settings.RenderDistance;
            if (ImGui.SliderInt("Render Distance", ref rd, 2, 32)) _settings.RenderDistance = rd;

            ImGui.Text("Generator Type");
            if (ImGui.RadioButton("Overworld (Tunnels)", _settings.SelectedGen == WorldGenType.Overworld)) _settings.SelectedGen = WorldGenType.Overworld;
            if (ImGui.RadioButton("Detailed", _settings.SelectedGen == WorldGenType.Detailed)) _settings.SelectedGen = WorldGenType.Detailed;
            if (ImGui.RadioButton("Basic", _settings.SelectedGen == WorldGenType.Basic)) _settings.SelectedGen = WorldGenType.Basic;

            ImGui.Separator();
            ImGui.Text("Player");
            float ws = _settings.WalkSpeed;
            if (ImGui.SliderFloat("Walk Speed", ref ws, 5f, 50f)) _settings.WalkSpeed = ws;

            float jf = _settings.JumpForce;
            if (ImGui.SliderFloat("Jump Force", ref jf, 5f, 20f)) _settings.JumpForce = jf;

            float fov = _settings.Fov;
            if (ImGui.SliderFloat("FOV", ref fov, 30f, 120f)) _settings.Fov = fov;

            bool bh = _settings.Bunnyhop;
            if (ImGui.Checkbox("Bunnyhop", ref bh)) _settings.Bunnyhop = bh;

            ImGui.Separator();
            if (ImGui.Button("START GAME", new System.Numerics.Vector2(400, 50)))
            {
                _world.Dispose();
                IWorldGenerator gen = _settings.SelectedGen switch
                {
                    WorldGenType.Detailed => new DetailedGenerator(),
                    WorldGenType.Basic => new BasicGenerator(),
                    _ => new OverworldGenerator()
                };
                _world = new World.World(_settings.Seed, gen);
                _world.RenderDistance = _settings.RenderDistance;
                _world.Update(new Vector3(8, 0, 8), _settings.EnableCaching, _settings.MultithreadedGen);
                Vector2i spawnChunk = new Vector2i(0, 0);
                while (!_world.IsChunkReady(spawnChunk))
                    System.Threading.Thread.Sleep(1);
                int surfaceHeight = _world.GetSurfaceHeight(8, 8);
                _camera.Position = new Vector3(8, surfaceHeight + 4.8f, 8);
                _camera.Fov = _settings.Fov;
                _state = GameState.Playing;
                CursorState = CursorState.Grabbed;
            }
            if (ImGui.Button("3D ASSET EDITOR", new System.Numerics.Vector2(400, 40)))
            {
                _state = GameState.AssetEditor;
            }
            if (ImGui.Button("SETTINGS", new System.Numerics.Vector2(400, 40)))
            {
                _state = GameState.Settings;
            }
            if (ImGui.Button("BACK", new System.Numerics.Vector2(400, 40)))
            {
                _state = GameState.MainMenu;
            }

            ImGui.PopStyleColor(13);
            ImGui.End();
        }

        private void HUDTextOutlined(string text)
        {
            var drawList = ImGui.GetWindowDrawList();
            var pos = ImGui.GetCursorScreenPos();
            var font = ImGui.GetFont();
            var fontSize = ImGui.GetFontSize();
            var black = ImGui.ColorConvertFloat4ToU32(new System.Numerics.Vector4(0, 0, 0, 1f));
            var white = ImGui.ColorConvertFloat4ToU32(new System.Numerics.Vector4(1, 1, 1, 1f));

            // 8-direction black outline for readability on any background
            const float o = 1.5f;
            foreach (var (dx, dy) in new[] { (-o, -o), (-o, 0), (-o, o), (0, -o), (0, o), (o, -o), (o, 0), (o, o) })
            {
                drawList.AddText(font, fontSize, pos + new System.Numerics.Vector2(dx, dy), black, text);
            }
            drawList.AddText(font, fontSize, pos, white, text);

            ImGui.Dummy(ImGui.CalcTextSize(text));
        }

        private void PushMenuLightTheme()
        {
            var white = new System.Numerics.Vector4(1.0f, 1.0f, 1.0f, 1f);
            var darkText = new System.Numerics.Vector4(0.1f, 0.1f, 0.12f, 1f);
            var lightGray = new System.Numerics.Vector4(0.92f, 0.92f, 0.94f, 1f);
            var medGray = new System.Numerics.Vector4(0.78f, 0.78f, 0.82f, 1f);
            var darkGray = new System.Numerics.Vector4(0.35f, 0.35f, 0.38f, 1f);
            ImGui.PushStyleColor(ImGuiCol.Text, darkText);
            ImGui.PushStyleColor(ImGuiCol.WindowBg, white);
            ImGui.PushStyleColor(ImGuiCol.TitleBg, lightGray);
            ImGui.PushStyleColor(ImGuiCol.TitleBgActive, medGray);
            ImGui.PushStyleColor(ImGuiCol.Button, lightGray);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, medGray);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, darkGray);
            ImGui.PushStyleColor(ImGuiCol.FrameBg, lightGray);
            ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, medGray);
            ImGui.PushStyleColor(ImGuiCol.FrameBgActive, medGray);
            ImGui.PushStyleColor(ImGuiCol.SliderGrab, darkGray);
            ImGui.PushStyleColor(ImGuiCol.SliderGrabActive, darkText);
            ImGui.PushStyleColor(ImGuiCol.CheckMark, darkText);
        }


        private void HandleBlockBreaking(float dt)
        {
            if (_breakCooldown > 0)
            {
                _breakCooldown -= dt;
            }

            if (_state != GameState.Playing) return;

            var mouse = MouseState;
            bool isBreaking = mouse.IsButtonDown(MouseButton.Left);

            if (isBreaking)
            {
                if (_settings.ContinuousBreaking)
                {
                    if (_breakCooldown <= 0)
                    {
                        PerformBreak();
                        _breakCooldown = MaxBreakCooldown;
                    }
                }
                else
                {
                    // Only break on the first frame it's pressed
                    if (mouse.IsButtonPressed(MouseButton.Left))
                    {
                        PerformBreak();
                    }
                }
            }
        }

        private void PerformBreak()
        {
            var result = _world.Raycast(_camera.Position, _camera.Front, 5.0f);
            if (result.Hit)
            {
                _world.SetBlock(result.BlockPos.X, result.BlockPos.Y, result.BlockPos.Z, 0);
            }
        }

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            // 3D area is right of panel, below toolbar (no ImGui window there), so we receive LMB here
            if (_state == GameState.AssetEditor && e.Button == MouseButton.Left)
            {
                _assetEditor.HandleClick(e.Button);
                return;
            }

            if (_state != GameState.Playing) return;
            base.OnMouseDown(e);

            var result = _world.Raycast(_camera.Position, _camera.Front, 5.0f);
            if (result.Hit)
            {
                if (e.Button == MouseButton.Right)
                {
                    Vector3i placePos = result.BlockPos + result.FaceNormal;
                    // Don't place block inside player
                    Vector3 playerSize = new Vector3(0.6f, 2.8f, 0.6f);
                    float eyeOffset = 1.2f;
                    if (!_world.IsCollision(_camera.Position - new Vector3(0, eyeOffset, 0), playerSize))
                    {
                        _world.SetBlock(placePos.X, placePos.Y, placePos.Z, 1);
                    }
                    else
                    {
                        // Check if placing it specifically at placePos would collide
                        // (For now, let's just keep the basic check or allow it)
                        _world.SetBlock(placePos.X, placePos.Y, placePos.Z, 1);
                    }
                }
            }
        }

        protected override void OnResize(ResizeEventArgs e)
        {
            base.OnResize(e);

            GL.Viewport(0, 0, FramebufferSize.X, FramebufferSize.Y);
            if (_camera != null)
            {
                _camera.AspectRatio = ClientSize.X / (float)ClientSize.Y;
            }
            if (_controller != null) _controller.WindowResized(ClientSize.X, ClientSize.Y, FramebufferSize.X, FramebufferSize.Y);
        }

        protected override void OnTextInput(TextInputEventArgs e)
        {
            base.OnTextInput(e);
            _controller.PressChar((char)e.Unicode);
        }

        protected override void OnUnload()
        {
            base.OnUnload();
            _shader.Dispose();
            _atlas.Dispose();
            _controller.Dispose();
            _assetEditor.Dispose();
        }

        private void UpdateFpsStats()
        {
            if (_frameTimeBuffer.Count == 0) return;

            var sorted = _frameTimeBuffer.OrderBy(t => t).ToList();
            _avgFps = 1.0 / _frameTimeBuffer.Average();

            // 1% Low is the 99th percentile of frame times (slowest frames)
            int index1 = (int)(sorted.Count * 0.99);
            _onePercentLow = 1.0 / sorted[Math.Clamp(index1, 0, sorted.Count - 1)];

            // 0.1% Low is the 99.9th percentile of frame times
            int index01 = (int)(sorted.Count * 0.999);
            _zeroOnePercentLow = 1.0 / sorted[Math.Clamp(index01, 0, sorted.Count - 1)];
        }
    }
}
