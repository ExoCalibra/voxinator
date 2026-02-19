# 3D Voxel Engine — Project Architecture & Features

This document describes how the project is structured, what each part does, and where every function and feature lives. It is written to be easy to follow.

---

## 1. High-Level Overview

The application is a **3D voxel engine** (block-based world, similar in concept to Minecraft). You can walk around, break and place blocks, and the world is generated procedurally. The tech stack is:

| Layer        | Technology        | Purpose                          |
|-------------|--------------------|----------------------------------|
| **Entry**   | C# .NET 9          | Main program and game logic     |
| **Window**  | OpenTK 4.9.4       | Window, input, game loop         |
| **Graphics**| OpenGL (via OpenTK)| 3D rendering                    |
| **UI**      | ImGui.NET 1.91     | Menus, HUD, settings            |

**In one sentence:** The game runs a loop (update → render), the **World** holds chunk data and generation, the **Camera** is the player view, **Graphics** (Shader, Texture, ImGui) draw everything, and **Game** ties input, physics, and UI together.

---

## 2. Architecture Diagram (Layers)

```
┌─────────────────────────────────────────────────────────────────┐
│  ENTRY: Program.cs                                               │
│  • Parses command-line (seed, render distance, generator name)   │
│  • Creates Game and runs it                                      │
└─────────────────────────────────────────────────────────────────┘
                                    │
                                    ▼
┌─────────────────────────────────────────────────────────────────┐
│  GAME LAYER: Game.cs                                              │
│  • Game loop (OnLoad, OnUpdateFrame, OnRenderFrame)               │
│  • Game states: MainMenu | Playing | Settings                     │
│  • Player: movement, fly mode, gravity, jump                     │
│  • Block break (raycast) / place (right-click)                   │
│  • FPS metrics, UI (HUD, menus)                                  │
└─────────────────────────────────────────────────────────────────┘
         │                │                    │
         ▼                ▼                    ▼
┌──────────────┐  ┌──────────────┐  ┌──────────────────────────────┐
│  Camera.cs   │  │  World/      │  │  Graphics/                   │
│  • View &    │  │  • World     │  │  • Shader, Texture            │
│    projection│  │  • Chunk     │  │  • ImGuiController           │
│  • FOV, yaw, │  │  • Block     │  │  • Block shaders + atlas      │
│    pitch     │  │  • Generators│  │  • ImGui rendering           │
└──────────────┘  │  • Noise     │  └──────────────────────────────┘
                  └──────────────┘
```

- **Program**: startup and CLI.
- **Game**: orchestration, input, physics, UI, block interaction.
- **Camera**: first-person view and projection.
- **World**: chunks, blocks, generation, collision, raycast.
- **Graphics**: OpenGL shaders, block texture atlas, ImGui.

---

## 3. Module Summary

| Module            | File(s)                    | Responsibility in one line                          |
|-------------------|----------------------------|-----------------------------------------------------|
| **Entry**         | `Program.cs`               | Parse args, pick generator, create and run Game.    |
| **Game**          | `Game.cs`                  | Loop, states, player, block actions, HUD, menus.    |
| **Camera**        | `Camera.cs`                | First-person view/projection and look direction.    |
| **User settings** | `UserSettings.cs`          | All config (speed, FOV, render distance, etc.).      |
| **World**         | `World/World.cs`           | Chunk storage, load/unload, collision, raycast.     |
| **Chunk**         | `World/Chunk.cs`          | 16×256×16 block array, mesh build, render.          |
| **Block**         | `World/Block.cs`           | Block ID and “is solid” (IsActive).                 |
| **Generation**    | `World/IWorldGenerator.cs` + 3 implementations + `Noise.cs` | Terrain generation and Perlin noise. |
| **Rendering**     | `Graphics/Shader.cs`, `Texture.cs` | Block shader, texture atlas.                |
| **UI**            | `Graphics/ImGuiController.cs`     | ImGui init, input, render.                  |

---

## 4. All Functions and Features by File

### 4.1 Program.cs

**Role:** Application entry point.

| Item        | Type     | Description |
|------------|----------|-------------|
| `Main(args)` | Method | Reads CLI: `args[0]` = seed, `args[1]` = render distance, `args[2]` = generator (`"basic"`, `"detailed"`, or else Overworld). Creates `Game` and runs it. |

**Features:** Optional world seed, optional render distance, choice of world generator from command line.

---

### 4.2 Game.cs

**Role:** Main game window, loop, and coordination of player, world, and UI.

**Game states:** `MainMenu` | `Playing` | `Settings`.

| Item | Type | Description |
|------|------|-------------|
| **Constructor** | Method | Creates `World` with seed and generator, sets initial render distance and copies to `UserSettings`. |
| `OnLoad()` | Override | Sets clear color, depth test, cull face. Waits for spawn chunk, gets surface height, creates Camera, Shader, Texture, ImGuiController. |
| `OnRenderFrame(e)` | Override | Updates FPS buffer, updates FPS stats every 100 ms, clears screen, sets fog uniforms, sets model/view/projection and viewPos, calls `_world.Render`, then ImGui, then swap buffers. |
| `OnUpdateFrame(e)` | Override | Updates ImGui, handles Escape (menu/back), builds UI. In Playing: block breaking, fly toggle (V), gravity/jump, WASD + fly up/down, mouse look, render distance P/O, then `_world.Update`. |
| `BuildUI()` | Method | Draws HUD (RAM, position, FPS, avg/1%/0.1% low, frame time), tag; Main Menu (Play, Settings, Exit); Settings (all sliders/checkboxes + Regenerate, Back). |
| `HandleBlockBreaking(dt)` | Method | Applies break cooldown; if playing and (continuous break or single click), calls `PerformBreak()`. |
| `PerformBreak()` | Method | Raycast from camera; if hit, sets block at hit position to 0 (air). |
| `OnMouseDown(e)` | Override | In Playing, raycast; on right-click, places block at `hit + faceNormal` (with simple player collision check). |
| `OnResize(e)` | Override | Updates viewport, camera aspect, ImGui controller size. |
| `OnTextInput(e)` | Override | Forwards character to ImGui. |
| `OnUnload()` | Override | Disposes shader, atlas, ImGui controller. |
| `UpdateFpsStats()` | Method | From frame-time buffer computes average FPS, 1% low, 0.1% low. |

**Constants:** `Gravity`, `MaxBreakCooldown`, `MaxFrameSamples`, player size and eye offset used in movement/collision.

**Features:**  
- First-person movement (WASD), jump (Space), fly mode (V), mouse look.  
- Block break (left-click, optional continuous) and place (right-click).  
- Main menu, settings menu, in-game HUD (RAM, position, FPS stats).  
- Configurable: walk speed, jump force, render distance, FOV, bunnyhop, continuous breaking, chunk caching, multithreaded generation, HUD scale, world seed, generator type.  
- World regeneration from Settings.  
- FPS metrics: current FPS, average, 1% low, 0.1% low, frame time.

---

### 4.3 Camera.cs

**Role:** First-person camera: position, orientation, view and projection matrices.

| Item | Type | Description |
|------|------|-------------|
| **Constructor** | Method | Sets `Position` and `AspectRatio`. |
| `Position` | Property | World position of the camera. |
| `AspectRatio` | Property | Width/height of the window (used for projection). |
| `Front`, `Up`, `Right` | Properties | Unit vectors for forward, up, right (derived from pitch/yaw). |
| `Pitch` | Property | Vertical look angle (degrees), clamped -89..89. |
| `Yaw` | Property | Horizontal look angle (degrees). |
| `Fov` | Property | Field of view (degrees), clamped 1..90. |
| `GetViewMatrix()` | Method | Returns LookAt matrix: eye = Position, target = Position + Front, up = Up. |
| `GetProjectionMatrix()` | Method | Returns perspective matrix (FOV, aspect, near 0.01, far 2000). |
| `UpdateVectors()` | Private | Recomputes _front, _right, _up from pitch and yaw. |

**Features:** Configurable FOV and aspect ratio; view and projection used by the block shader.

---

### 4.4 UserSettings.cs

**Role:** Single place for all user and engine settings (no persistence to disk in current code).

| Property | Type | Meaning |
|----------|------|---------|
| `Seed` | int | World seed. |
| `WalkSpeed` | float | Movement speed when walking. |
| `JumpForce` | float | Upward speed on jump. |
| `RenderDistance` | int | Chunk radius for rendering. |
| `Fov` | float | Camera field of view. |
| `Bunnyhop` | bool | Allow repeated jump while holding Space. |
| `ContinuousBreaking` | bool | Hold left-click to keep breaking. |
| `SelectedGen` | WorldGenType | Overworld / Detailed / Basic. |
| `EnableCaching` | bool | Use cache distance (RenderDistance + 8) for chunk loading. |
| `MultithreadedGen` | bool | Generate chunks on background threads. |
| `HudScale` | float | Scale factor for HUD text. |

---

### 4.5 World/World.cs

**Role:** Holds all chunks, drives loading/unloading, and provides block access, collision, and raycast.

| Item | Type | Description |
|------|------|-------------|
| `RenderDistance` | Property | Chunk radius for rendering. |
| `CacheDistance` | Property | RenderDistance + 8 (chunks to generate/cache). |
| **Constructor** | Method | Stores seed, creates `Noise(seed)` and keeps `IWorldGenerator`. |
| `Update(playerPosition, enableCaching, useMultithreading)` | Method | Removes chunks beyond cache; queues missing chunks in concentric rings; generates chunks (task or inline) and adds to dictionary. |
| `GenerateChunk(pos)` | Private | Creates Chunk, calls `GenerateTerrain()`, adds to _chunks, removes from _pendingChunks. |
| `IsChunkReady(chunkPos)` | Method | True if chunk exists and is not still generating. |
| `GetSurfaceHeight(startX, startZ)` | Method | Scans 2×2 column from top; returns highest solid block Y, or 80 as default. |
| `GetBlock(x,y,z)` | Method | Resolves chunk from world coordinates; returns block or air (ID 0) if chunk missing. |
| `SetBlock(x,y,z, id)` | Method | Writes block in chunk; if block on chunk edge, requests mesh rebuild of neighbor chunk(s). |
| `RebuildChunk(pos)` | Private | If chunk exists, calls `chunk.BuildMesh()`. |
| `IsCollision(pos, size)` | Method | AABB vs blocks: tests all blocks overlapping the box; returns true if any solid. |
| `Raycast(origin, direction, maxDistance)` | Method | DDA raycast through blocks; returns RaycastResult (Hit, BlockPos, FaceNormal). |
| `Render(shader, playerPosition)` | Method | Concentric ring order; for each chunk in range: build mesh (up to 2 per frame) if needed, then draw. |
| `Dispose()` | Method | Disposes all chunks and clears dictionary. |

**RaycastResult:** `Hit` (bool), `BlockPos` (Vector3i), `FaceNormal` (Vector3i).

**Features:**  
- Chunk load/unload by distance; concentric ring loading so nearby chunks load first.  
- Optional multithreading and larger cache distance.  
- Block get/set with neighbor chunk mesh invalidation.  
- AABB collision and DDA raycast for block pick and place.

---

### 4.6 World/Chunk.cs

**Role:** One chunk of the world (16×256×16 blocks), terrain generation hook, mesh build, and OpenGL draw.

**Constants:** `SizeX = 16`, `SizeY = 256`, `SizeZ = 16`.

| Item | Type | Description |
|------|------|-------------|
| `Position` | Property | Chunk coordinates (X, Z) in chunk space. |
| `IsMeshGenerated` | Property | True when GPU mesh is built. |
| `IsGenerating` | Property | True while terrain is being generated. |
| **Constructor** | Method | Stores position, noise, generator; allocates 3D block array. |
| `GenerateTerrain()` | Method | Calls generator.Generate(this, noise), then CalculateMesh(); sets IsGenerating = false. |
| `CalculateMesh()` | Method | For each block: if solid, for each of 6 faces, if neighbor is transparent, adds quad to vertex list (position, UV from atlas, normal). Stores result in _pendingVertices. |
| `BuildMesh()` | Method | Uploads _pendingVertices to GPU (VAO/VBO), sets vertex attributes (position, texcoord, normal), clears _pendingVertices. |
| `GetBlock(x,y,z)` | Method | Returns block or air for out-of-bounds. |
| `SetBlock(x,y,z, id)` | Method | Writes block; sets _isMeshGenerated = false. |
| `IsTransparent(x,y,z)` | Private | True if out of bounds or block ID is 0. |
| `AddFace(vertices, pos, normal, blockId)` | Private | Appends 6 vertices (2 triangles) for one face with atlas UVs (16×16 grid, ID 1–3 = grass, dirt, stone). |
| `Render(shader)` | Method | If mesh not built, builds it; binds VAO and draws triangles. |
| `Dispose()` | Method | Deletes VAO and VBO. |

**Features:**  
- Only visible faces (face culling at mesh level).  
- Texture atlas UVs by block ID.  
- Mesh marked invalid on block change; rebuild (and neighbor rebuild) triggered from World.

---

### 4.7 World/Block.cs

**Role:** Represents a single voxel.

| Item | Type | Description |
|------|------|-------------|
| `ID` | byte | 0 = air, 1 = grass, 2 = dirt, 3 = stone (convention). |
| `IsActive` | Property | True when ID != 0 (solid). |

**Features:** Used everywhere for “is this block solid?” and for rendering (ID → atlas).

---

### 4.8 World/IWorldGenerator.cs & WorldGenType

**Role:** Plug-in terrain generation.

| Item | Type | Description |
|------|------|-------------|
| `WorldGenType` | Enum | Basic, Detailed, Overworld. |
| `IWorldGenerator.Generate(chunk, noise)` | Method | Fills the chunk’s blocks using the provided Noise. |

---

### 4.9 World/Noise.cs

**Role:** Seeded Perlin-like noise for terrain and caves.

| Item | Type | Description |
|------|------|-------------|
| **Constructor** | Method | Builds permutation table (256 → 512) from seed. |
| `GetNoise(x, y)` | Method | 2D Perlin noise. |
| `GetNoise(x, y, z)` | Method | 3D Perlin noise. |
| `Fade(t)` | Private | Smoothstep-style curve. |
| `Lerp(t, a, b)` | Private | Linear interpolation. |
| `Grad(hash, x, y)` | Private | 2D gradient. |
| `Grad(hash, x, y, z)` | Private | 3D gradient. |

**Features:** Deterministic from seed; used by all three generators.

---

### 4.10 World/BasicGenerator.cs

**Role:** Simple hilly terrain.

- One main noise layer (frequency 0.05) scaled to height ~30 + detail.  
- Extra detail noise (0.1) added.  
- Column: stone below, dirt in top 4, grass on top; rest air.

**Method:** `Generate(chunk, noise)` — fills chunk as above.

---

### 4.11 World/DetailedGenerator.cs

**Role:** Multi-octave terrain (more varied and natural).

- 4 octaves: amplitude 30, frequency 0.01, persistence 0.5, lacunarity 2.  
- Base height +50.  
- Same layering: grass top, then dirt, then stone.

**Method:** `Generate(chunk, noise)` — fills chunk as above.

---

### 4.12 World/OverworldGenerator.cs

**Role:** Biomes (mountains vs plains) + “noodle” caves.

- **Biome mask:** Low-frequency 2D noise, raised to power 3 for sharp boundaries.  
- **Mountains:** 6 octaves, high amplitude.  
- **Plains:** 2 octaves, low amplitude.  
- **Blend:** plains + mountains × mask, base +80.  
- **Caves:** 3D noise absolute value; threshold varies by depth and “entrance” 2D noise (surface openings, denser below).  
- Same block layers: grass / dirt / stone.

**Method:** `Generate(chunk, noise)` — fills chunk with terrain and carves caves where noise &lt; threshold.

**Features:** Large-scale variation, underground tunnel systems, optional surface entrances.

---

### 4.13 Graphics/Shader.cs

**Role:** Load and use OpenGL shader programs; set uniforms.

| Item | Type | Description |
|------|------|-------------|
| **Constructor (paths)** | Method | Loads vertex/fragment files, compiles, links, checks errors. |
| `Use()` | Method | GL.UseProgram(Handle). |
| `SetMatrix4(name, data)` | Method | Sets uniform mat4. |
| `SetVector3(name, data)` | Method | Sets uniform vec3. |
| `SetFloat(name, data)` | Method | Sets uniform float. |
| `GetUniformLocation(name)` | Method | Returns uniform location. |
| `GetAttribLocation(attribName)` | Method | Returns attribute location. |
| `CheckShaderCompileStatus` / `CheckProgramLinkStatus` | Private | Throw if compile/link fails. |
| `Dispose()` | Method | Deletes program. |

---

### 4.14 Graphics/Texture.cs

**Role:** Block texture atlas (procedural 256×256).

| Item | Type | Description |
|------|------|-------------|
| **Constructor** | Method | Creates texture, calls GenerateAtlasData, uploads to GPU, sets nearest filter and clamp. |
| `GenerateAtlasData(width, height)` | Private | 16×16 grid: (0,0)=grass, (1,0)=dirt, (2,0)=stone (with small random variation); rest magenta. |
| `Bind(unit)` | Method | Binds texture to given unit. |
| `Dispose()` | Method | Deletes texture. |

**Features:** One atlas for all block types; UVs in Chunk derived from block ID.

---

### 4.15 Graphics/ImGuiController.cs

**Role:** Initialize ImGui, feed input, and render ImGui draw lists.

| Item | Type | Description |
|------|------|-------------|
| **Constructor** | Method | Creates ImGui context, default font, VAO/VBO for draw data, font texture, built-in ImGui shader. |
| `CreateDeviceResources()` | Private | Allocates buffers, sets vertex attributes for ImDrawVert. |
| `RecreateFontDeviceTexture()` | Private | Builds font atlas and uploads to OpenGL. |
| `WindowResized(...)` | Method | Stores new window/framebuffer size. |
| `Update(wnd, deltaSeconds)` | Method | Sets ImGui display size, scale, delta time; calls UpdateImGuiInput; begins new frame. |
| `SetPerFrameImGuiData(deltaSeconds)` | Private | Updates IO display size, framebuffer scale, delta time. |
| `UpdateImGuiInput(wnd)` | Private | Feeds mouse buttons, position, wheel; key down/up; modifier keys. |
| `MapKeys(key)` | Private | Maps OpenTK Keys to ImGuiKey. |
| `Render()` | Method | Renders ImGui (RenderImDrawData). |
| `RenderImDrawData(drawData)` | Private | Resizes buffers if needed; enables blend/scissor; draws all ImGui command lists. |
| `PressChar(keyChar)` | Method | Adds character for text input. |
| `Dispose()` | Method | Disposes shader, deletes VAO, VBO, font texture, destroys context. |

**Features:** Full keyboard/mouse and window resize support for ImGui; used for HUD and all menus.

---

### 4.16 Resources/Shaders/BlockShader.vert

**Role:** Vertex stage for blocks.

- Inputs: `aPosition` (vec3), `aTexCoord` (vec2), `aNormal` (vec3).  
- Uniforms: `model`, `view`, `projection`.  
- Outputs: `TexCoord`, `Normal`, `FragPos` (world position).  
- Transforms position by model-view-projection; passes through UV and normal.

---

### 4.17 Resources/Shaders/BlockShader.frag

**Role:** Fragment stage for blocks: lighting and fog.

- Uniforms: `viewPos`, `textureAtlas`, `fogNear`, `fogFar`.  
- Directional light (0.5, 1, 0.3); N·L with ambient; darkens back faces.  
- Samples block color from atlas.  
- Height-based darkening (FragPos.y / 120).  
- Linear fog between fogNear and fogFar; mix with sky color (0.5, 0.7, 1.0).

**Features:** Simple directional lighting, height-based shading, distance fog.

---

## 5. Data Flow (Simplified)

1. **Startup:** Program → Game(seed, renderDistance, generator) → OnLoad: World, Camera, Shader, Texture, ImGui; World.Update for spawn area; surface height → camera position.  
2. **Every frame:**  
   - **Update:** Input → Game state and menu; if Playing: block break/place, fly/gravity/jump/move, mouse look, World.Update(playerPos, caching, multithread).  
   - **Render:** Clear → Shader + Texture + matrices + fog → World.Render (chunks in rings, build up to 2 meshes) → ImGui.Render → SwapBuffers.  
3. **Block change:** SetBlock in World → Chunk.SetBlock (mesh invalidated) → next Render, Chunk.BuildMesh (and neighbor if edge).  
4. **New chunk:** World.Update queues chunk pos → GenerateChunk (generator fills blocks, CalculateMesh) → chunk added; Render builds GPU mesh when processing that chunk (max 2 per frame).

---

## 6. Feature Checklist (Quick Reference)

| Category | Feature | Where |
|----------|---------|--------|
| **World** | Chunk-based world 16×256×16 | Chunk.cs |
| | Three generators (Basic, Detailed, Overworld) | Basic/Detailed/OverworldGenerator.cs |
| | Noodle caves, biomes | OverworldGenerator.cs |
| | Concentric load/unload | World.Update, World.Render |
| | Multithreaded generation | World.Update (Task.Run) |
| | Chunk caching (CacheDistance) | World (EnableCaching) |
| **Player** | First-person camera | Camera.cs, Game movement |
| | WASD, jump, fly (V) | Game.OnUpdateFrame |
| | Gravity and collision | Game (IsCollision), World.IsCollision |
| **Blocks** | Break (raycast) | Game.PerformBreak, World.Raycast |
| | Place (right-click) | Game.OnMouseDown |
| | Block types 0–3 (air, grass, dirt, stone) | Block.ID, Chunk UVs, Texture atlas |
| **Rendering** | Face culling (only visible faces) | Chunk.CalculateMesh |
| | Mesh build limit (2 per frame) | World.Render |
| | Fog | BlockShader.frag, Game sets fogNear/fogFar |
| | Lighting | BlockShader.frag |
| **UI** | Main menu (Play, Settings, Exit) | Game.BuildUI |
| | Settings (all options + regenerate) | Game.BuildUI |
| | HUD (RAM, pos, FPS, 1%/0.1% low) | Game.BuildUI |
| **Config** | Seed, render distance, FOV, speeds, etc. | UserSettings.cs, Game, Settings UI |

---

## 7. File Layout (Tree)

```
3D_project/
├── Program.cs              # Entry, CLI, Game run
├── Game.cs                 # Game loop, player, UI, block actions
├── Camera.cs               # First-person view/projection
├── UserSettings.cs         # All settings
├── World/
│   ├── World.cs            # Chunks, update, collision, raycast, render
│   ├── Chunk.cs            # Block array, mesh, draw
│   ├── Block.cs            # Block ID, IsActive
│   ├── IWorldGenerator.cs  # Interface + WorldGenType
│   ├── Noise.cs            # Perlin 2D/3D
│   ├── BasicGenerator.cs   # Simple hills
│   ├── DetailedGenerator.cs# Multi-octave terrain
│   └── OverworldGenerator.cs# Biomes + caves
├── Graphics/
│   ├── Shader.cs           # Load/use shaders, uniforms
│   ├── Texture.cs          # Block atlas
│   └── ImGuiController.cs  # ImGui init, input, render
└── Resources/
    └── Shaders/
        ├── BlockShader.vert
        └── BlockShader.frag
```

---

This document is the single place to see **how the project is built**, **what each file and function does**, and **where each feature is implemented**. Use it for onboarding, refactoring, or adding new features (e.g. new block types in Block + Chunk UVs + Texture, new generators via IWorldGenerator).
