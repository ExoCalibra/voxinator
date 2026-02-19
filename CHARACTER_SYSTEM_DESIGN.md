# Modular Character System — Design & Plan

This document defines a **modular, component-based character system** that works for both **players** and **NPCs**. It uses an **intent-driven, control-based** flow: a “brain” produces “intent” each frame; movement, collision, and abilities consume that intent. Extensions (e.g. inventory) plug on top. The design is reviewed for clarity, dependencies, and testability.

---

## 1. Goals

- **One character model** for player and NPCs: same movement, collision, and ability pipeline; only the “brain” and optional extensions differ.
- **Modular**: swap movement (e.g. walk vs fly), collision (e.g. ghost vs solid), abilities, and brain without rewriting the rest.
- **Control-based**: clear data flow — Brain → Intent → Movement / Abilities; no hidden coupling.
- **Extensible**: new abilities and “extra” features (inventory, dialogue, etc.) without changing core classes.

---

## 2. Core Idea: Intent-Driven Control

Every frame:

1. **Brain** (player input or AI) produces an **Intent** (desired move, jump, look, use ability, etc.).
2. **Character** takes that Intent and runs it through **Movement** (which uses **Collision**) and **Abilities**.
3. **Extensions** (inventory, etc.) are updated or queried as needed; they don’t drive movement by default.

So: **Brain = “what do you want to do?”** → **Intent** → **Movement + Collision + Abilities = “do it”**. That’s the control flow.

---

## 3. Proposed Components

### 3.1 Overview

| Component | Responsibility | Used by |
|-----------|-----------------|--------|
| **CharacterBody** | Position, size, eye offset, grounded flag, reference to World | Movement, Collision, Abilities, Brain (read-only) |
| **CharacterIntent** | One-frame “wish”: move dir, jump, fly, look delta, which ability, etc. | Brain (writes), Movement & Abilities (read) |
| **Movement** | Apply velocity, gravity, fly; resolve position using Collision | Character (each frame) |
| **Collision** | AABB vs World (query only); optional: resolve/slide | Movement (and optionally Abilities) |
| **Abilities** | Break block, place block, interact; uses raycast from body | Character (each frame) |
| **ICharacterBrain** | Produces Intent from input (player) or AI (NPC) | Character (each frame) |
| **ICharacterExtension** | Optional: Inventory, dialogue, loot, etc. | Character (attach/list); Brain or Abilities can use |

**Character** = owns Body + Movement + Collision + Abilities + Brain + list of Extensions.  
`Character.Update(dt)` = get Intent from Brain → Movement.Apply(intent) → Abilities.Apply(intent) → update Extensions.

---

## 4. Component Details

### 4.1 CharacterBody

**Role:** Single source of truth for position, size, and “am I grounded?”. Movement and Abilities read/write this; Collision only reads.

- **Position** (Vector3) — center of the AABB (or feet; pick one convention).
- **Size** (Vector3) — e.g. (0.6, 2.8, 0.6) for player.
- **EyeOffset** (Vector3) — offset from body center to “eye” (for raycast/camera).
- **IsGrounded** (bool) — set by Movement after resolving.
- **Velocity** (Vector3) — can live here or inside Movement; recommended in Body so Movement only “applies” to it.
- **World** (IWorld or World) — reference for collision and raycast.

Optional: **Rotation** (yaw/pitch) if NPCs need facing; for first-person player the Camera can still hold look direction and sync from Body.

---

### 4.2 CharacterIntent (struct or class)

**Role:** One frame of “what the agent wants to do”. Brain fills it; Movement and Abilities read it.

Suggested fields:

- **MoveDirection** (Vector3) — normalized desired move (horizontal + optional vertical for fly).
- **Jump** (bool) — request jump this frame.
- **FlyMode** (bool) — fly vs walk physics.
- **LookDelta** (Vector2) — mouse delta or AI look change (yaw, pitch).
- **UseAbility** (int or enum) — e.g. 0 = none, 1 = primary (break), 2 = secondary (place), 3 = interact.
- **Sprint** (bool) — optional speed modifier.

Add/remove fields as needed; keep it data-only (no logic).

---

### 4.3 Collision (class or static helper)

**Role:** Answer “is this AABB overlapping solid blocks?” and optionally “where can I slide to?”.

- **Query:** `bool IsCollision(World world, Vector3 position, Vector3 size)` — reuse your existing `World.IsCollision(pos, size)` or wrap it here so all character code goes through one place.
- Optional: **Resolve** — given desired position and size, return corrected position (e.g. slide or step). Movement then uses this instead of manual axis-by-axis rollback.

**Dependencies:** World only. No reference to Character or Movement. Keeps collision testable and reusable.

---

### 4.4 Movement (class)

**Role:** Apply intent to body: move direction, gravity, jump, fly. Use Collision to resolve position and set IsGrounded.

- **Update(CharacterBody body, CharacterIntent intent, float dt, MovementSettings settings)**  
  - If intent.FlyMode: apply move direction * flySpeed * dt; set velocity.Y = 0; set IsGrounded = false.  
  - Else: apply gravity to velocity; if intent.Jump && body.IsGrounded, set velocity.Y = jumpForce; apply horizontal move; apply vertical velocity; use Collision to resolve position (and optionally slide); set IsGrounded from a check below feet.

**Dependencies:** CharacterBody (read/write), Collision (read World via Body), MovementSettings (speed, jump force, gravity). Movement does **not** know about input or AI — only Intent.

---

### 4.5 Abilities (class or registry)

**Role:** Execute “use ability” from intent: raycast from eye, break/place/interact.

- **Update(CharacterBody body, CharacterIntent intent, World world, float dt)**  
  - If intent.UseAbility == Primary: raycast from body.EyePosition, break block.  
  - If intent.UseAbility == Secondary: raycast, place block at hit + normal (with collision check).  
  - If intent.UseAbility == Interact: raycast, trigger interaction (door, NPC, etc.).

Can be implemented as a list of **IAbility** (e.g. BreakBlockAbility, PlaceBlockAbility) and Abilities just invokes the one matching intent. That keeps adding new abilities easy.

**Dependencies:** Body (position, eye), World (raycast, SetBlock), Intent. Optional: Extensions (e.g. Inventory for “place block from slot”).

---

### 4.6 ICharacterBrain (interface) — “Logic / Brain”

**Role:** Decide what the agent wants to do this frame; output only Intent.

- **void UpdateIntent(Character character, float dt, out CharacterIntent intent)**  
  - **PlayerBrain:** read keyboard/mouse → set intent.MoveDirection, Jump, FlyMode, LookDelta, UseAbility.  
  - **AIBrain:** run behavior (wander, chase, flee) → set same fields from AI state (target position, etc.).

Character is passed so Brain can read position, grounded, or extensions (e.g. “do I have blocks to place?”). Brain should **not** write to Body directly — only through Intent.

**Dependencies:** For PlayerBrain — input device (GameWindow or an IInputProvider). For AI — optional: world, other entities, blackboard. No dependency on Movement/Collision/Abilities internals.

---

### 4.7 ICharacterExtension (interface) — “Extra function class”

**Role:** Optional modules that attach to a character: inventory (player), loot table (NPC), dialogue, quests, etc.

- **void Update(Character character, float dt)** — optional per-frame update.
- Character holds `List<ICharacterExtension>`. When you add “inventory”, you add an InventoryExtension; Abilities or Brain can cast `character.GetExtension<InventoryExtension>()` and use it.

So: “extra function” = implement ICharacterExtension and register on the character. Keeps Character core clean and lets you add features without touching Movement/Collision/Abilities/Brain.

---

## 5. Character (aggregate)

**Role:** Owns Body, Movement, Collision, Abilities, Brain, and Extensions; runs the per-frame pipeline.

- **Constructor:** Create Body (with World reference), Movement, Collision, Abilities, set Brain, optionally add Extensions.
- **Update(dt):**  
  1. Brain.UpdateIntent(this, dt, out intent)  
  2. Movement.Update(Body, intent, dt, settings)  
  3. Abilities.Update(Body, intent, World, dt)  
  4. For each Extension: Extension.Update(this, dt)

- **Getters:** Body, World, GetExtension<T>() for optional modules.

For the **player**, you still have a **Camera**; Game ties Camera position to Character.Body.Position (and Camera yaw/pitch from either a separate input path or from Intent.LookDelta applied to Camera). So: Character = movement/collision/abilities; Camera = view only, driven by same input as PlayerBrain or by Body + look.

---

## 6. Suggested Additions (Optional)

Your set (Movement, Collision, Abilities, Extensions, Brain) is already sufficient. These are optional improvements:

| Addition | Purpose |
|----------|--------|
| **CharacterBody** (explicit) | Single place for position/size/velocity/grounded. Avoids duplication and gives Movement/Collision a clear contract. |
| **CharacterIntent** (struct) | Decouples Brain from Movement/Abilities; enables testing and different controllers (player, AI, replay, network). |
| **MovementSettings** | Speed, jump force, gravity, fly speed in one place (can be shared with UserSettings for player). |
| **Health / Stats** | Simple health + damage later; can be an ICharacterExtension or a small component Body references. |
| **Perception / Sensors** (for AI) | “What blocks/entities do I see?” — can live inside AIBrain or as an extension that Brain reads. |
| **IAbility** (small interface) | Break, Place, Interact as separate classes; Abilities just picks by intent. Easier to add new abilities. |

You don’t need all of these for v1; Body + Intent + your five pieces are enough to be modular and control-based.

---

## 7. Control-Based Development Review

- **Single responsibility**  
  - Movement = apply intent to position/velocity.  
  - Collision = query/resolve AABB vs world.  
  - Abilities = interpret “use ability” and perform raycast/block ops.  
  - Brain = produce intent.  
  - Extensions = extra data/behavior (inventory, etc.).  

- **Dependency direction (no cycles)**  
  - Brain → Intent (output only).  
  - Movement → Body, Collision, Intent, Settings.  
  - Collision → World only.  
  - Abilities → Body, World, Intent.  
  - Character → all of the above; Brain and Extensions don’t depend on Movement/Collision.  

- **Data flow = control flow**  
  - Intent is the only “control” data from Brain to the rest. No Brain → Movement direct calls.  

- **Open for extension**  
  - New brain: implement ICharacterBrain (player, NPC, bot).  
  - New ability: add to Abilities or implement IAbility.  
  - New “extra”: implement ICharacterExtension and register.  

- **Testability**  
  - Movement: fake Body + Intent + mock World/Collision.  
  - Collision: unit test with a small world.  
  - Brain: test intent output for given input or AI state.  

So the design fits **component-based** and **intent/control-based** development: clear responsibilities, one-way dependencies, and a single control path (Intent).

---

## 8. File / Namespace Layout (Suggested)

```
Character/
├── Character.cs           # Aggregate: Body + Movement + Collision + Abilities + Brain + Extensions
├── CharacterBody.cs       # Position, Size, EyeOffset, Velocity, IsGrounded, World ref
├── CharacterIntent.cs     # Intent struct (move, jump, fly, look, use ability)
├── Movement.cs            # Apply intent + gravity; uses Collision
├── CollisionHelper.cs     # IsCollision (and optional Resolve) vs World
├── Abilities.cs           # Break, place, interact from intent (or list of IAbility)
├── ICharacterBrain.cs     # UpdateIntent(character, dt, out intent)
├── ICharacterExtension.cs # Update(character, dt); optional getters
├── MovementSettings.cs     # Speeds, jump, gravity (can mirror UserSettings for player)
├── Brains/
│   ├── PlayerBrain.cs     # Keyboard/mouse → Intent
│   └── AIBrain.cs         # Simple AI (wander/chase) → Intent
└── Extensions/
    ├── InventoryExtension.cs  # Player inventory (optional)
    └── ...                     # Loot, dialogue, etc.
```

World stays in `World/`; Character only needs a reference to it (interface or concrete).

---

## 9. Summary

- **Movement** — applies intent (move, jump, fly) and uses **Collision** to resolve position; reads/writes **CharacterBody**.
- **Collision** — AABB vs World; used by Movement (and optionally Abilities).
- **Abilities** — break/place/interact from Intent using Body + World.
- **Brain** — produces **CharacterIntent** each frame; player = input, NPC = AI.
- **Extensions** — optional **ICharacterExtension** (inventory, etc.) attached to Character.

Adding **CharacterBody** and **CharacterIntent** makes the system intent-driven and keeps dependencies one-way. Optional extras: MovementSettings, Health, IAbility, Perception. The design is suitable for **component-based, control-based** development and works for both players and NPCs.

If you want, next step can be a minimal C# skeleton (Character, CharacterBody, CharacterIntent, Movement, CollisionHelper, ICharacterBrain, one PlayerBrain and one simple AIBrain) that you can plug into your current Game and Camera.
