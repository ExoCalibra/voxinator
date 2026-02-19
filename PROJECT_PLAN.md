# 3D Asset Editor — Project Plan (Human Review)

## Mission

**Voxel 3D asset generation UI:** Provide a dedicated UI and workflow for creating, editing, and exporting voxel-based 3D assets. Users work in a 3D Asset Area with an asset library, editor viewport, and block-level tools (place, delete, mirror, snap, planes). Assets are stored and exchanged as glTF/GLB so they fit into standard pipelines and tools (e.g. Blender, runtimes). The editor is the place where voxel 3D content is generated and maintained.

---

**Document purpose:** Plan for adding a **3D Asset Area** (voxel asset editor) to the existing 3D voxel engine, with a **core glTF-based system design** (GLB storage, glTF interchange, node graph, mesh/material pipeline). Written for human review: priorities, dependencies, existing vs new work, and library choices.

**Status:** Draft for review  
**Last updated:** 2025-02-08

---

## 1. Current Project Snapshot

### 1.1 Existing Stack (Use As-Is)

| Layer        | Technology              | Version   | Use in plan                          |
|-------------|--------------------------|-----------|--------------------------------------|
| Runtime     | C# / .NET                | 9.0       | No change                            |
| Window/Input| OpenTK                   | 4.9.4     | Window, input, game loop              |
| Math        | OpenTK.Mathematics       | 4.9.4     | Vectors, matrices, math              |
| UI          | ImGui.NET                | 1.91.6.1  | All panels, buttons, lists, HUD       |
| Graphics    | OpenGL (via OpenTK)      | —         | Shaders, textures, rendering         |

**Existing code to reuse (no new libraries):**

- **World/Block/Chunk:** `World`, `Chunk`, `Block` — block storage, mesh build, render. Editor will use a **separate** “asset world” (bounded volume, no procedural gen); this layer maps to glTF via the **Voxel/Block Integration Layer** (section 2.6).
- **Raycast:** `World.Raycast` — already returns `BlockPos` + `FaceNormal` → reuse for face-based placement and delete hit detection.
- **Block place/break:** `World.SetBlock`, `World.GetBlock` — same API for editor.
- **Camera:** `Camera.cs` — first-person only today; **new** orbit/pan/zoom camera needed for editor viewport.
- **Graphics:** `Shader`, `Texture`, `ImGuiController` — reuse for editor viewport and UI.
- **Game loop / states:** `Game.cs` — add new state(s) or mode for “3D Asset Area” and route input accordingly.

### 1.2 Libraries to Add — SharpGLTF

**Source:** [SharpGLTF (vpenades/SharpGLTF)](https://github.com/vpenades/SharpGLTF) — glTF 2.0 reader/writer for .NET Standard, MIT license.

Official package breakdown:

| Package | Purpose | Use in this project |
|---------|---------|---------------------|
| **SharpGLTF.Core** | Read/Write glTF/GLB, low-level model access | **Required.** Load/save GLB/GLTF; build model from voxel mesh for export; read mesh for import. |
| **SharpGLTF.Toolkit** | Create, manipulate, evaluate glTF models | **Optional.** Helpers when building a glTF from our block mesh (e.g. mesh builders, validation); add if Core feels verbose. |
| **SharpGLTF.Runtime** | Helper classes for rendering glTF in a scene | **Optional.** Only if we render *imported* GLB in the viewport; our editor mainly renders voxels via existing pipeline. |

- **Rationale:** No existing 3D model I/O. SharpGLTF is .NET Standard 2.0+, compatible with .NET 9; [NuGet: SharpGLTF.Core](https://www.nuget.org/packages/SharpGLTF.Core).
- **Quickstart (from repo):** `ModelRoot.Load("model.gltf")` / `model.SaveGLB("model.glb")` — we’ll use the same API for P10 Export/Import.

**MVP:** Add **SharpGLTF.Core** when implementing P9/P10. Add Toolkit (or Runtime) later if needed.

**No other new libraries** for MVP: asset list uses GLB/glTF as primary format; thumbnails = placeholder or small offscreen render.

### 1.3 Menu Flow & Game Setup (Deferred from current plan)

**Menu structure** (implemented separately from 3D Asset Editor work):

1. **Main Menu** — White background; first screen on launch.
   - **PLAY** → Game Setup Menu
   - **EXIT** → Close application

2. **Game Setup Menu** — Seed and game values selected before entering game/map.
   - **World:** Seed, Render Distance, Generator Type (Overworld / Detailed / Basic)
   - **Player:** Walk Speed, Jump Force, FOV, Bunnyhop
   - **START GAME** → Regenerate world with selected settings; spawn player; enter Playing
   - **3D ASSET EDITOR** → Enter asset editor
   - **SETTINGS** → Advanced options (HUD scale, caching, multithreading, etc.)
   - **BACK** → Main Menu

3. **Values set UserSettings when spawned** — Seed, generator, render distance, walk speed, jump force, FOV, etc. flow into `UserSettings` and influence world generation and player behavior.

**Note:** This flow ensures the main menu appears before entering the game or map. Game setup values are applied at spawn and affect world generation. Documented here so it does not distract from the 3D Asset Editor implementation order (section 5).

---

## 2. Core glTF-Based System Design

The asset editor is built around **glTF 2.0** as the core format. GLB is primary storage; glTF is interchange. The engine’s voxel layer maps onto glTF nodes, meshes, and materials so that save/load, export, and future interop (e.g. Blender) stay aligned with the standard.

### 2.1 Asset Format Layer (glTF Core)

- **GLB** as primary storage format (single file, embedded buffers).
- **glTF** as interchange format (JSON + optional external buffers).
- Binary buffer support; external buffer support; embedded buffer support.
- Texture embedding; external texture linking.
- Compression-ready structure; extension support (future).

### 2.2 Node & Scene Graph (glTF-Native)

- glTF Node ↔ Engine Node mapping.
- Transform hierarchy: parent/child, local transforms, world transforms, pivot support.
- Node selection system; Node ID system; Node tagging system.

### 2.3 Mesh System (glTF Mesh Model)

- Primitive-based mesh structure; multi-primitive meshes.
- Index buffers; vertex buffers; normal, UV, tangent, color attributes.
- Multiple materials per mesh; submesh support.

### 2.4 Material System (PBR-Ready)

- PBR: baseColor, metallic, roughness; normal maps, emissive.
- Alpha modes: OPAQUE, MASK, BLEND; transparency flag mapping; cutout materials.
- Double-sided flag; depth write flag; render queue mapping.

### 2.5 Transparency Pipeline (glTF Compatible)

- AlphaMode detection; separate transparent render queue.
- Back-to-front sorting; depth write OFF for transparent; depth test ON.
- Opaque first, transparent second; cutout pipeline.

### 2.6 Voxel / Block Integration Layer

- Block → glTF node mapping; Block → mesh primitive mapping; Block material → glTF material.
- Chunk → glTF scene; Chunk → glTF mesh bake.
- Face culling; internal face removal; surface extraction.
- Mesh merging; mesh batching; material grouping; opaque/transparent separation.

### 2.7 Mesh Optimization Layer

- Vertex deduplication; index buffer generation; triangle winding normalization.
- Normal recalculation; tangent generation; UV packing.
- Mesh compression ready; static mesh baking; GPU buffer packing.

### 2.8 Editor Integration

- glTF scene import; glTF scene export.
- Node editing; transform editing; mesh editing hooks; material editing.
- Scene preview; real-time rebuild; live serialization.

### 2.9 Serialization System (SharpGLTF Layer)

- SceneBuilder, MeshBuilder, NodeBuilder, MaterialBuilder, AnimationBuilder, BufferBuilder integration.
- GLB export; glTF export; embedded export; external export.

### 2.10 Asset Pipeline

- Import GLB; Import glTF.
- Asset normalization: unit scaling, axis normalization, coordinate system conversion.
- Validation; schema validation; repair system.

### 2.11 Data Model (glTF-Aligned)

```
Project
 └ Asset
    └ Scene
       └ Node
          └ Mesh
             └ Primitive
                └ Attributes
                └ Indices
                └ Material
```

### 2.12 Export Structure

- Node hierarchy preserved; mesh merged per chunk; materials grouped.
- Textures embedded; buffers packed; scene metadata.
- Tool metadata extension; editor metadata extension.

### 2.13 Tool Metadata (Custom glTF Extension)

- Custom extension namespace (editor-only data).
- Block placement data; mirror data; grid data; tool history; build planes; user tags; tool states.
- glTF allows custom extensions → use them for round-trip editor state.

### 2.14 Render System Compatibility

- OpenGL compatibility (current); Vulkan/WebGPU/mobile pipeline ready.
- Instancing support; LOD ready.

### 2.15 Interop (Blender etc.)

- Blender import/export compatibility; node hierarchy, materials, transforms, textures, metadata preserved; animation compatibility (future).

---

### 2.16 Minimal glTF-Friendly MVP Set

If scope is cut to the minimum while staying glTF-native:

| Item | Scope |
|------|--------|
| **Storage** | GLB as storage |
| **Scene** | Node graph |
| **Mesh** | Mesh primitives |
| **Materials** | Material system; opaque/transparent separation |
| **Voxel layer** | Chunk mesh baking; mesh merging |
| **I/O** | glTF import; glTF export |
| **Metadata** | glTF metadata extension (tool/editor data) |
| **Serialization** | SharpGLTF serialization |
| **Editor** | Editor ↔ glTF live mapping |

This set defines the **minimal technical MVP** when the plan is implemented on the glTF-based design above.

---

## 3. MVP Feature List (Ordered by Priority)

### P0 — Entry & Navigation

| # | Feature | Description | Existing / New | Notes |
|---|---------|-------------|----------------|-------|
| 1 | UI button → open 3D Asset Area | Main menu or HUD button that switches to the asset editor | New | New game state or sub-state, e.g. `AssetEditor`. |
| 2 | UI layout | Asset Library panel + Create Asset button + Editor viewport | New | ImGui: dockable or fixed layout; viewport = OpenGL render target (same window or region). |

**Deliverable:** From main flow, one click enters the 3D Asset Area with the three regions visible.

---

### P1 — Asset Library

| # | Feature | Description | Existing / New | Notes |
|---|---------|-------------|----------------|-------|
| 1 | Asset folder on disk | Dedicated folder (e.g. `Assets/` under game dir) for asset files | New | `Directory.CreateDirectory`, config path in `UserSettings` or constant. |
| 2 | Load assets from folder | Scan folder and build list of known assets | New | Enumerate **.glb** / **.gltf** files (section 2: GLB primary, glTF interchange); store paths/metadata. |
| 3 | Asset list UI | List or grid of assets in Asset Library panel | New | ImGui listbox or child window with scroll. |
| 4 | Preview thumbnail (basic) | Small preview per asset | New | Optional MVP: icon or small render; can start with placeholder/icon. |
| 5 | Select asset from library | Click to select; highlight in UI | New | ImGui selection state. |
| 6 | Open asset in editor | Load selected asset into editor viewport (blocks + camera) | New | Depends on P9 Load. |
| 7 | Import asset → save into folder | “Import” (e.g. from GLB) and save as project asset | New | Depends on P10 Import; save path under asset folder. |

**Deliverable:** User sees asset folder contents, selects an asset, opens it in the editor; can import and save into that folder.

---

### P2 — Creation Space

| # | Feature | Description | Existing / New | Notes |
|---|---------|-------------|----------------|-------|
| 1 | Empty 3D workspace | Bounded volume of blocks (no procedural terrain) | New | Reuse `World`/`Chunk`/`Block` with fixed size; maps to **glTF Scene/Node** (section 2.2, 2.11). Chunk → glTF scene, block → node/mesh (section 2.6). |
| 2 | World grid | Visible grid on floor/planes | New | Simple grid mesh or lines (existing shader or minimal new one). |
| 3 | Origin point | Clear origin (0,0,0) indicator | New | Line or cross at origin. |
| 4 | Default camera spawn | When opening empty asset or new asset, camera at sensible position | New | Orbit camera: distance and angles from origin. |
| 5 | Basic lighting | Directional light so blocks are visible | Reuse | Reuse `BlockShader.frag`; material/transparency pipeline (sections 2.4, 2.5) for future PBR/alpha. |

**Deliverable:** Editor viewport shows an empty (or loaded) voxel space with grid, origin, and lit blocks; structure aligns with glTF data model.

---

### P3 — Camera

| # | Feature | Description | Existing / New | Notes |
|---|---------|-------------|----------------|-------|
| 1 | Click + drag look | Click-drag in viewport rotates view | New | New **orbit camera**: rotate around target (e.g. scene center). |
| 2 | Orbit camera | Orbit around focus point | New | Implement in new class (e.g. `EditorCamera` or extend `Camera` with orbit mode). |
| 3 | Pan | Move camera target / view sideways | New | Middle mouse or modifier + drag. |
| 4 | Zoom | In/out (scroll or pinch) | New | Change distance to target; clamp min/max. |
| 5 | Focus center | Reset or focus on center/origin | New | Button or shortcut: set target to origin, optional reset distance. |

**Deliverable:** In editor viewport, user can orbit, pan, zoom, and focus center; no first-person movement in asset mode.

**Existing:** `Camera.cs` remains for main game; editor uses a separate camera implementation.

---

### P4 — Build System

| # | Feature | Description | Existing / New | Notes |
|---|---------|-------------|----------------|-------|
| 1 | Block primitive | Single block type (or reuse existing block ID) | Reuse | Reuse `Block` (e.g. ID 1) and current mesh/atlas. |
| 2 | Place block on grid | Place at integer coordinates | Reuse + extend | Reuse `World.SetBlock`; placement logic in editor. |
| 3 | Face-based placement | Click face → place new block on that face | Reuse | `World.Raycast` already returns `FaceNormal`; place at `BlockPos + FaceNormal`. |
| 4 | Stack placement (top) | Place on top of existing block | Reuse | Same as face-based with face = +Y. |
| 5 | Side placement | Place on side faces | Reuse | Same raycast + face normal. |
| 6 | Continuous placement | Hold click to place multiple | New | Repeat place while mouse held (with cooldown or per-face logic to avoid duplicates). |

**Deliverable:** User can place blocks by clicking faces; stack and side placement work; optional hold-to-place.

---

### P5 — Snapping & Planes

| # | Feature | Description | Existing / New | Notes |
|---|---------|-------------|----------------|-------|
| 1 | Axis snap (X / Y / Z) | Constrain placement or movement to one axis | New | Snap placement position or preview to chosen axis. |
| 2 | 2D plane build mode | Restrict placement to a plane (e.g. XZ, XY, YZ) | New | Project ray hit onto selected plane; place on plane only. |
| 3 | Grid snap | Snap to integer grid (already true for blocks; optional for gizmos) | Reuse / New | Block placement is already grid-aligned; explicit “grid snap” toggle for consistency. |
| 4 | Plane lock toggle buttons | UI buttons to lock current plane | New | ImGui buttons: XZ, XY, YZ (or “horizontal” / “vertical”). |

**Deliverable:** Axis snap and plane lock available; placement respects plane and axis toggles.

---

### P6 — Edit Tools

| # | Feature | Description | Existing / New | Notes |
|---|---------|-------------|----------------|-------|
| 1 | Select block | Click to select (highlight) block | Reuse + New | `World.Raycast` for hit; store selected block pos; draw highlight (e.g. outline or tint). |
| 2 | Delete block (click) | Click block in Delete tool to set to air | Reuse | `World.SetBlock(..., 0)`. |
| 3 | Multi-select (optional MVP+) | Select multiple blocks | Optional | Defer to post-MVP if needed. |
| 4 | Clear scene | Remove all blocks in asset | New | Iterate bounds, set all to air; rebuild mesh. |

**Deliverable:** Select and delete single block; clear scene button.

---

### P7 — Mirror

| # | Feature | Description | Existing / New | Notes |
|---|---------|-------------|----------------|-------|
| 1 | Mirror mode toggle | Enable/disable mirroring | New | Boolean state; when on, placement (and delete) mirrored. |
| 2 | Mirror axis select (X/Y/Z) | Choose axis for mirror plane | New | One or more axes (e.g. X = mirror left/right). |
| 3 | Real-time mirrored placement | Place block → same block placed on mirror side | New | On place: compute mirrored position (e.g. `mirrorX = 2*originX - x`), SetBlock both. |
| 4 | Real-time mirrored delete | Delete block → delete mirror block too | New | On delete: delete at mirrored position as well. |

**Deliverable:** Toggle mirror, pick axis, placement and delete apply to both sides.

---

### P8 — Tool Control

| # | Feature | Description | Existing / New | Notes |
|---|---------|-------------|----------------|-------|
| 1 | Tool modes: Build, Delete, Select | Current tool affects click behavior | New | Enum or state; raycast + tool switch in editor. |
| 2 | Keyboard shortcuts | Tool switch, axis toggle, mirror toggle, plane toggle | New | Map keys in editor (e.g. B/D/S, X/Y/Z, M, P); don’t conflict with ImGui. |

**Deliverable:** User can switch tools and toggles via keyboard; UI can show current tool.

---

### P9 — Save / Load

| # | Feature | Description | Existing / New | Notes |
|---|---------|-------------|----------------|-------|
| 1 | Save asset | Write current editor scene to file | New | **GLB as primary storage** (section 2); build glTF from voxel layer (node graph, mesh bake, materials). |
| 2 | Save as file in folder | Save into asset folder with name | New | Path = asset folder + name + `.glb` (or `.gltf`). |
| 3 | Load asset from folder | Load GLB/glTF into editor | New | SharpGLTF load; map to editor world / node graph; reset camera if needed. |
| 4 | Overwrite save | Save replaces existing file | New | Same path; confirm overwrite optional. |
| 5 | Basic autosave (optional MVP+) | Periodic save to temp file | Optional | Defer to post-MVP. |

**Deliverable:** Save/Load from asset folder as GLB/glTF; overwrite supported. Aligns with **Editor ↔ glTF live mapping** (section 2.16).

**Library:** SharpGLTF (section 1.2); optional custom extension for tool metadata (section 2.13).

---

### P10 — Export / Interchange

| # | Feature | Description | Existing / New | Notes |
|---|---------|-------------|----------------|-------|
| 1 | Export asset (GLB/glTF) | Export current editor scene as GLB or glTF | New | SharpGLTF write; node hierarchy preserved; mesh merged per chunk; materials grouped (section 2.12). |
| 2 | Import asset (GLB/glTF) | Load GLB/glTF into editor | New | SharpGLTF read; asset pipeline: normalization, validation (section 2.10); voxelize or map to block layer. |

**Deliverable:** Export to GLB/glTF for interchange and storage; import with normalization and optional voxelization. Compatible with Blender/interop goals (section 2.15).

**Library:** [SharpGLTF.Core](https://www.nuget.org/packages/SharpGLTF.Core) — see section 1.2 and [SharpGLTF repo](https://github.com/vpenades/SharpGLTF).

---

## 4. Minimal Working MVP (Bare Minimum Cut)

If scope must be reduced, the following is the **minimum usable** set:

- **P0:** UI button → 3D Asset Area; layout (Asset Library panel, Create Asset, Editor viewport).
- **P1:** Asset folder; asset list UI (**.glb**/**.gltf**); open asset in editor (requires load).
- **P2:** Empty 3D space; grid; origin; default camera; basic lighting.
- **P3:** Camera look + move (orbit, pan, zoom, focus center).
- **P4:** Block placement; face snap placement; continuous placement optional.
- **P5:** Axis snap; plane build; plane lock toggles.
- **P7:** Mirror mode; axis select; mirrored place and delete.
- **P6:** Delete block; (optional: select; clear scene).
- **P8:** Tool modes; keyboard tool/axis/mirror/plane shortcuts.
- **P9:** Save as **GLB**; Load from GLB/glTF; Overwrite save.
- **P10:** Export GLB/glTF; Import GLB/glTF.

**Droppable for “bare minimum”:** Multi-select, autosave, fancy thumbnails (placeholder only), optional Toolkit package.

**Technical alignment:** This cut should satisfy the **Minimal glTF-Friendly MVP Set** (section 2.16): GLB storage, node graph, mesh primitives, material system, opaque/transparent separation, chunk mesh baking, mesh merging, glTF import/export, metadata extension, SharpGLTF serialization, Editor ↔ glTF live mapping.

---

## 5. Implementation Order (Suggested)

1. **P0** — Entry and layout so there is a place to implement the rest.
2. **P2** — Creation space (editor world, grid, origin, lighting); align with glTF data model (Scene/Node, section 2.11).
3. **P3** — Editor camera (orbit, pan, zoom, focus) so user can navigate.
4. **P4** — Build system (place block, face-based, continuous); block → node/mesh mapping (section 2.6).
5. **P5** — Snapping and planes.
6. **P6** — Edit tools (select, delete, clear).
7. **P7** — Mirror (store in tool metadata extension for round-trip, section 2.13).
8. **P8** — Tool control and shortcuts.
9. **glTF serialization** — SharpGLTF integration: SceneBuilder, MeshBuilder, NodeBuilder, MaterialBuilder, BufferBuilder (section 2.9). Chunk mesh bake + merge (sections 2.6, 2.7).
10. **P9** — Save/Load as **GLB** (primary); **P1** (asset list, open, import) in parallel.
11. **P10** — Export/Import GLB/glTF; asset pipeline normalization and validation (section 2.10).

---

## 6. Dependencies Between Features

- **P1 (Asset Library)** depends on: P9 (Load) and P10 (Import); assets are **GLB/glTF** files (section 2).
- **P4 (Build)** depends on: P2 (world to place into), P3 (camera + raycast from viewport).
- **P6 (Edit)** depends on: P2, P3, raycast and tool mode (P8).
- **P7 (Mirror)** depends on: P4/P6 and P8; mirror state can live in **tool metadata extension** (section 2.13) for round-trip.
- **P9/P10** share the **glTF-aligned data model** (Project → Asset → Scene → Node → Mesh → Primitive, section 2.11). Voxel layer (Block/Chunk) maps to glTF via section 2.6; serialization via SharpGLTF (section 2.9).

---

## 7. Risks and Open Decisions (For Review)

| Item | Options | Recommendation |
|------|---------|----------------|
| Editor world size | Fixed (e.g. 32³) vs configurable | Start fixed; expand later if needed. |
| Save format | **Decided:** **GLB as primary**, glTF as interchange (section 2). | No custom binary; SharpGLTF for all save/load/export/import. |
| Tool/editor state round-trip | In-memory only vs glTF custom extension | Use **custom glTF extension** (section 2.13) for mirror, grid, build planes, tool state so assets round-trip. |
| Viewport input | Dedicated window vs fullscreen region | Start with a clear ImGui “viewport” region and route mouse to editor when hovered. |
| Thumbnails | Offscreen render vs placeholder icon | Placeholder for MVP; offscreen render as enhancement. |
| PBR / transparency (MVP) | Full PBR vs opaque-only | Minimal glTF MVP (section 2.16): material system + opaque/transparent separation; full PBR/cutout can follow. |

---

## 8. Checklist for Human Review

- [ ] Priorities P0–P10 match product intent.
- [ ] **Core glTF-Based System Design** (section 2) and **Minimal glTF-Friendly MVP Set** (section 2.16) are accepted as the technical foundation.
- [ ] **GLB as primary storage**, glTF as interchange, and Editor ↔ glTF live mapping are agreed.
- [ ] “Minimal Working MVP” cut (section 4) and its alignment with the glTF-Friendly MVP are acceptable.
- [ ] Reuse of existing `World`/`Chunk`/`Block` and `Raycast` for the **voxel integration layer** (section 2.6) is agreed.
- [ ] New **EditorCamera** (orbit/pan/zoom) instead of reusing first-person only is agreed.
- [ ] **SharpGLTF.Core** for serialization (section 2.9), save/load, and export/import is agreed.
- [ ] **Custom glTF extension** for tool metadata (section 2.13) for round-trip editor state is agreed.
- [ ] Implementation order (section 5) and dependencies (section 6) make sense.
- [ ] Open decisions (section 7) are resolved or accepted as deferred.

---

*End of plan. Adjust priorities and scope as needed before implementation.*
