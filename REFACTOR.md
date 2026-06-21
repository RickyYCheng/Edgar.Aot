# Edgar.Aot — Refactor Plan

Goals: **flatten over-abstraction**, **digest (i.e. absorb and remove) the Legacy code**, end up with a small, AOT-friendly public surface that is fully exercised by the tests. **3rd packages are not touched.**

## 0. Hard constraints

- `src/Edgar/3rd packages/` is read-only — `BoyerMyrvold` (planarity) and `RangeTree` stay exactly as they are.
- AOT must keep working: `<PublishAot>true</PublishAot>` is on. Avoid reflection, runtime code-gen, dynamic loading, `InternalsVisibleTo` for test access (use `[assembly: InternalsVisibleTo("Edgar.Tests")]` sparingly and only after we genuinely need it).
- After every phase the test project must build and `dotnet test` must remain green (55 passed / 1 ignored / 0 failed).
- Public API churn must be intentional and minimal: the v2 public types (`GraphBasedGeneratorGrid2D<TRoom>`, `RecursiveGraphBasedGeneratorGrid2D<TRoom>`, `LevelDescriptionGrid2D<TRoom>`, `RoomTemplateGrid2D`, `RoomDescriptionGrid2D`, `LayoutGrid2D<TRoom>`, door types) are user-facing — keep their names and constructors.
- `Edgar.Legacy` namespace is **not** a public commitment**. Nothing in `src/Edgar.Tests/` exercises it as a whole package; the tests reach into individual Legacy sub-namespaces for a handful of helpers. We can break `Edgar.Legacy` freely; we cannot break the v2 public API.

## 1. Current state (numbers)

| Metric | Value |
|---|---|
| `.cs` files in `src/Edgar` (excl. `3rd packages/`, `bin/`, `obj/`) | **235** |
| `Legacy/` files | 117 (50 %) |
| `GraphBasedGenerator/` files | 98 (42 %) |
| Public interfaces | 57 |
| Public types total | ~219 |
| Files that are dead/empty/comment-only | ≥ 24 |
| Files with unused `using` directives | ≥ 6 |
| TODO / FIXME comments in main src | 40+ |
| Test files that import `Edgar.Legacy.*` | ~9 of 15 |
| Test files that import `Edgar.GraphBasedGenerator.*` | ~5 of 15 |
| `dotnet test` baseline | **55 passed, 1 ignored, 0 failed** |

The v2 generator (`GraphBasedGeneratorGrid2D`, `RecursiveGraphBasedGeneratorGrid2D`) is **not self-contained**: it imports ~19 Legacy namespaces. The Legacy imports v2 in **one place only** (the result DTOs `LayoutDoorGrid2D` / `LayoutRoomGrid2D` exposed via `MapLayout<TNode>`).

## 2. Target architecture

Three top-level folders, no `Legacy` namespace:

```
src/Edgar/
  Geometry/                  (data types, no behaviour)
  Graphs/                    (data types, no behaviour)
  Generators/                (the v2 generator pipeline, Grid2D + RecursiveGrid2D + future flavours)
  Algorithms/                (IntAlias, TwoWayDictionary, polygon overlap, polygon partition, line
                             intersection, bipartite check, Hopcroft-Karp, planarity, etc. —
                             moved out of Legacy/GeneralAlgorithms)
  Common/                    (LevelDescription, IDoorSocket, IDoorSocketResolver, EnergyData,
                             Constraints, ChainDecomposition, LayoutControllers,
                             SimulatedAnnealingEvolver, Interfaces (ICancellable, IRandomInjectable,
                             ISmartCloneable))
  bin/ obj/ Properties/
  Edgar.csproj
  (no Utils/, no Prototypes/, no App.config, no 3rd packages change)
```

### Folder-by-folder migration map

| Today | → Target | Notes |
|---|---|---|
| `Geometry/` | `Geometry/` | unchanged (already a leaf) |
| `Graphs/` | `Graphs/` | unchanged; remove unused `using Edgar.Utils;` from `GraphAlgorithms.cs` (line references an empty type) |
| `GraphBasedGenerator/Common/` | `Common/` | rename folder; do not move content yet |
| `GraphBasedGenerator/Grid2D/` | `Generators/Grid2D/` | rename |
| `GraphBasedGenerator/RecursiveGrid2D/` | `Generators/RecursiveGrid2D/` | rename |
| `Legacy/GeneralAlgorithms/` | `Algorithms/` | rename; keep sub-folder structure (`Algorithms/Polygons/`, `Algorithms/Graphs/`, `Algorithms/Common/`, `Algorithms/Math/`, `DataStructures/Common/`, `DataStructures/Polygons/`) — see §4 |
| `Legacy/Utils/Interfaces/{ICancellable,IRandomInjectable,ISmartCloneable}` | `Common/Interfaces/` | the three real cross-cutting interfaces |
| `Legacy/Utils/Logging/` | **delete** (no callers outside chain decomposers; chain decomposers get a one-line `Console.WriteLine` shim, see §3) | |
| `Legacy/Utils/MapDrawing/` | **delete** (both files are dead) | |
| `Legacy/Utils/GraphsDatabase.cs`, `FileNamesHelper.cs`, `MapDescriptionUtils.cs`, `RoomExtensions.cs`, `Extensions.cs` | **delete** | all dead |
| `Legacy/Utils/MetaOptimization/` | **delete** (`IGeneratorEvaluation` + `DataSplit` are dead; the two `*Configuration` interfaces are redundant — see §4) | |
| `Legacy/Utils/Interfaces/ISerializer.cs`, `IWebGuiRunData.cs` | **delete** | dead |
| `Legacy/Utils/GraphAnalysis/` | `Algorithms/GraphAnalysis/` | move (used by tests) |
| `Legacy/Core/ChainDecompositions/`, `ConfigurationSpaces/`, `Constraints/`, `Configurations/`, `Doors/`, `GeneratorPlanners/`, `LayoutConverters/`, `LayoutEvolvers/`, `LayoutGenerators/`, `LayoutOperations/`, `Layouts/`, `MapDescriptions/`, `MapLayouts/` | **delete or absorb** — see §5 | the v1 generator stack |
| `Legacy/Core/Doors/Interfaces/IDoorHandler` + `SimpleModeHandler` + `ManualDoorModeHandler` + `DoorHandler` + `SimpleDoorMode` + `ManualDoorMode` + `Legacy/Core/Doors/DoorLine` + `Legacy/Core/Doors/DoorUtils` | **delete** after the v2 generator is rewired off the Legacy door machinery (see §5.2) | the only reason the Legacy doors exist is the v2 generator still calls into them |
| `Legacy/GeneralAlgorithms/` (algorithms portion) | keep; move folder to `Algorithms/` | the polygon/graph algorithms are real and used by both v2 and tests |
| `Utils/Extensions.cs` (top-level) | **delete** (empty; only brought in by a stray `using`) | |
| `Prototypes/BacktrackingController.cs` | **delete** (empty) | |
| `App.config` | **delete** (`.NETFramework,Version=v4.6.1` startup tag is meaningless on `net9.0`) | |

## 3. Phase plan

Each phase is a self-contained commit. Tests must be green at the end of every phase. Phases are ordered so that each one **shrinks** the Legacy namespace rather than adding to it.

### Phase 0 — stop-the-bleeding deletions (no behaviour change)

Delete files that are 100 % dead (zero references in `src/Edgar` AND `src/Edgar.Tests`):

- `src/Edgar/Utils/Extensions.cs` (and the `using Edgar.Utils;` line in `Graphs/GraphAlgorithms.cs`)
- `src/Edgar/Prototypes/BacktrackingController.cs`
- `src/Edgar/App.config`
- `src/Edgar/Legacy/Utils/MapDrawing/AbstractLayoutDrawer.cs`
- `src/Edgar/Legacy/Utils/MapDrawing/SVGLayoutDrawer.cs`
- `src/Edgar/Legacy/Utils/GraphsDatabase.cs`
- `src/Edgar/Legacy/Utils/FileNamesHelper.cs`
- `src/Edgar/Legacy/Utils/MapDescriptionUtils.cs`
- `src/Edgar/Legacy/Utils/RoomExtensions.cs`
- `src/Edgar/Legacy/Utils/Interfaces/ISerializer.cs`
- `src/Edgar/Legacy/Utils/Interfaces/IWebGuiRunData.cs`
- `src/Edgar/Legacy/Utils/MetaOptimization/IGeneratorEvaluation.cs`
- `src/Edgar/Legacy/Utils/MetaOptimization/DataSplit.cs`
- `src/Edgar/Legacy/GeneralAlgorithms/DataStructures/Polygons/IPolygon.cs` (no implementation; only unused `using`s reference it)
- `src/Edgar/Legacy/GeneralAlgorithms/DataStructures/Common/SimpleBitVector32.cs` (zero callers in main src)
- `src/Edgar/GraphBasedGenerator/Common/RoomGraph.cs` (every method throws)
- `src/Edgar/GraphBasedGenerator/Common/LayoutEvolvers/SimulatedAnnealingEvolver.cs` (the stub; the *real* one is `GraphBasedGenerator/Common/SimulatedAnnealingEvolver.cs`)
- `src/Edgar/GraphBasedGenerator/Common/LayoutEvolvers/IStochasticLayoutHandler.cs` (no impl)
- `src/Edgar/GraphBasedGenerator/Common/RoomTemplates/RoomTemplateInstance.cs` (no usable ctor; not referenced)
- `src/Edgar/GraphBasedGenerator/Common/RoomTemplates/IRoomTemplate.cs`, `IRoomTemplateInstance.cs` (no impl)
- `src/Edgar/GraphBasedGenerator/Common/Constraints/Interfaces/IRoomConstraint.cs` (no impl)
- `src/Edgar/GraphBasedGenerator/Common/OutlineMode.cs` (zero references)

After Phase 0: 24 files deleted; tests still green (we need to verify the test for `ChainDecomposersTests` still passes — it imports `BreadthFirstChainDecompositionOld` which is NOT in this phase's list, and `CycleClustersAnalyzerTests` which imports `CycleClustersAnalyzer` which is NOT in this phase's list).

### Phase 1 — drop `Edgar.Legacy.Utils.MetaOptimization.Configurations.*` interfaces (1 file, 2 interfaces)

Both interfaces (`IChainDecompositionConfiguration<TNode>`, `ISimulatedAnnealingConfiguration`) are implemented only by `DungeonGeneratorConfiguration<TNode>`. Inline them as direct property getters on the configuration class and delete the interfaces. (Once we move to Phase 5 where `DungeonGeneratorConfiguration` is itself deleted, this becomes free.)

### Phase 2 — collapse the `EnergyData` interface pyramid in v2

Delete the four single-implementation interfaces in `GraphBasedGenerator/Common/Constraints/`:
- `Interfaces/IConstraintData.cs`
- `BasicConstraint/IBasicConstraintData.cs`
- `CorridorConstraint/ICorridorConstraintData.cs`
- `MinimumDistanceConstraint/IMinimumDistanceConstraintData.cs`

The `EnergyData` struct keeps its fields as **plain fields**; code that previously did `((IConstraintData) data).IsValid` becomes `data.IsValid`. Net: -4 files, -4 interfaces, ~0 behavioural change.

In the same commit, also remove the second redundant `IEnergyConfiguration<TEnergyData>` declaration on `Legacy.Core.Configurations.Configuration<TEnergyData>` and remove `IMutableConfiguration<…>` (already commented out as a constraint in `LayoutController.cs:27`).

### Phase 3 — collapse the v2 `ConfigurationSpace` / `IConfigurationSpace` / `IConfigurationSpaces` / `ConfigurationSpacesGrid2D` / `ConfigurationSpacesGenerator` stack

Today there are six overlapping types across two hierarchies (Legacy and v2) doing the same job. Action:

- Delete the **Legacy** stack: `Legacy/Core/ConfigurationSpaces/{ConfigurationSpace,ConfigurationSpaces,AbstractConfigurationSpaces,WeightedShape}.cs` and the `Interfaces/IConfigurationSpaces.cs`.
- Delete the v2 interfaces `Common/ConfigurationSpaces/IConfigurationSpace.cs` and `Common/ConfigurationSpaces/IConfigurationSpaces.cs` (1 impl each, in-tree, with no consumer that needs polymorphism).
- Rename `GraphBasedGenerator/Grid2D/Internal/ConfigurationSpacesGrid2D` → `GraphBasedGenerator/Grid2D/ConfigurationSpaces` (make it a concrete `class`, drop the `<TConfiguration, TNode>` generic — always `ConfigurationGrid2D<RoomNode<int>, EnergyData>` — see §4 generics).
- Same for `ConfigurationSpaceGrid2D`.
- `DirectedConfigurationSpacesGenerator` stays; it's a real algorithm.

Net: -5 files, -2 interfaces, but the v2 generator no longer touches `Edgar.Legacy.Core.ConfigurationSpaces.*`.

### Phase 4 — break the v2 → Legacy "door" dependency

The v2 `ConfigurationSpacesGenerator` (v2) dispatches to `Legacy.Core.Doors.DoorHandler.DefaultHandler` to obtain a door position. This is the only reason the v2 generator pulls in `Edgar.Legacy.Core.Doors.*`.

Action:

- Inline a tiny door dispatcher directly into `GraphBasedGenerator/Grid2D/Internal/ConfigurationSpacesGenerator`: two handlers (`Simple`, `Manual`) that operate on the v2 `DoorLineGrid2D` type. (The v2 `ManualDoorModeGrid2D` and `SimpleDoorModeGrid2D` already exist and are tested.)
- Delete `Legacy/Core/Doors/{DoorHandler,DoorLine,DoorUtils}.cs` and `Legacy/Core/Doors/Interfaces/{IDoorHandler,IDoorMode}.cs` and `Legacy/Core/Doors/{ManualMode,SimpleMode}/`.
- Drop the v2 `IDoorMode` empty marker interface (just have `SimpleDoorModeGrid2D` and `ManualDoorModeGrid2D` be plain classes with a `GetDoors(PolygonGrid2D)` method — there are only two impls and one is the existing tests' target).

After Phase 4, the only Legacy namespaces still imported by the v2 generator are:
- `Edgar.Legacy.GeneralAlgorithms.*` (real, kept, moved to `Algorithms/` in Phase 6)
- `Edgar.Legacy.Core.LayoutEvolvers.SimulatedAnnealing.SimulatedAnnealingEvolver` and `.SimulatedAnnealingConfiguration`
- `Edgar.Legacy.Core.GeneratorPlanners.GeneratorPlanner`
- `Edgar.Legacy.Core.LayoutGenerators.ChainBasedGenerator`
- `Edgar.Legacy.Core.Layouts.Interfaces.ILayout`
- `Edgar.Legacy.Utils.Interfaces.{ICancellable,IRandomInjectable,ISmartCloneable}`
- `Edgar.Legacy.Core.ChainDecompositions.ChainDecompositionConfiguration`

### Phase 5 — replace `DungeonGeneratorConfiguration` inheritance

`GraphBasedGeneratorConfiguration<TNode>` extends `DungeonGeneratorConfiguration<TNode>` (which is a 203-line class with 20+ properties about SA, ChainDecomposition, etc., most of which the v2 doesn't expose). Action:

- Give `GraphBasedGeneratorConfiguration<TRoom>` its own self-contained property set (it only needs the properties the v2 generation actually consults: the v2-style repeat mode + per-chain config defaults).
- Delete `Legacy/Core/LayoutGenerators/DungeonGenerator/DungeonGeneratorConfiguration.cs` and the entire `DungeonGenerator/DungeonGenerator.cs` + `LayoutGenerators/ChainBasedGenerator.cs` + `LayoutGenerators/Interfaces/IObservableGenerator.cs` + `LayoutGenerators/Interfaces/ILayoutGenerator.cs` + `GeneratorPlanners/GeneratorPlanner.cs` + the dead `PlatformersGenerator` + `LayoutEvolvers/PlatformersEvolver` + `LayoutEvolvers/Interfaces/ISimulatedAnnealingData.cs`.
- Delete `Legacy/Core/MapDescriptions/{MapDescription,MapDescriptionMapping,BasicRoomDescription,CorridorRoomDescription,RoomTemplate,RoomTemplateInstance,Interfaces/IMapDescription,Interfaces/IRoomDescription}.cs` and the v2 `LevelDescriptionMapping.cs` (tested only via `MapDescriptionTests.cs`; the v2 generator uses `LevelDescriptionBase<TRoom, RoomDescriptionGrid2D>`).

After Phase 5 the v2 generator is **self-contained** except for the SA evolver and the chain-decomposition algorithm (which are real pieces of logic, not boilerplate).

### Phase 6 — move `Legacy/GeneralAlgorithms/` to `Algorithms/`

Pure rename. Update `using` directives in every consuming file. The 3rd-party `RangeTree` and `GraphPlanarityTesting` source files stay where they are inside `3rd packages/` — only the *consuming* namespace moves. Net: no public-API change, all tests still pass.

### Phase 7 — flatten `DungeonGenerator`-style generator plumbing

Delete:
- `Legacy/Core/MapLayouts/{MapLayout,Room}.cs` (their only consumers, the dead `DungeonGenerator` and `PlatformersGenerator`, are already gone in Phase 5; v2 returns `LayoutGrid2D<TRoom>` directly).
- `Legacy/Core/Layouts/{Layout,Interfaces/ILayout}.cs` after inlining `ILayout` into the v2 `Layout<TRoom, TConfiguration>` (no second impl will ever exist).
- `Legacy/Core/LayoutOperations/{AbstractLayoutOperations,LayoutOperations,RoomShapesHandler}.cs` and `Interfaces/IChainBasedLayoutOperations`, `ILayoutOperations`, `IRoomShapesHandler` (these are the v1 mutation API; v2 has its own `LayoutController` and `RoomShapesHandlerGrid2D`).
- `Legacy/Core/LayoutConverters/{BasicLayoutConverter,Interfaces/ILayoutConverter}.cs` after inlining the conversion logic into v2's `BasicLayoutConverterGrid2D` (the v2 converter is the only one that survives).
- `Legacy/Core/Configurations/{Configuration,EnergyData/*,Interfaces/*}.cs` — replaced by v2 `ConfigurationGrid2D` and `EnergyData` (Phase 2).
- `Legacy/Core/Constraints/{BasicConstraint,CorridorConstraints,TouchingConstraints,ConstraintsEvaluator,Interfaces/INodeConstraint}.cs` — replaced by v2 `Common/Constraints/{BasicConstraint,CorridorConstraint,…}` and `ConstraintsEvaluator`.
- `Legacy/Core/ChainDecompositions/{BreadthFirstChainDecompositionOld,ChainDecompositionConfiguration,TwoStageChainDecomposition}.cs` — replaced by v2 `Common/ChainDecomposition/Legacy/BreadthFirstChainDecomposition` and `Common/ChainDecomposition/{ChainDecompositionBase,TwoStageChainDecomposition,FixedRoomsChainDecompositionPreprocessing,FixedRoomsChainDecomposition,ChainDecompositionLegacyBridge,ChainDecompositionUtils,ChainDecompositionGraphUtils,ChainCandidate,PartialDecomposition,Chain,IChainDecomposition}.cs` (the v2 stack is the one tested, and the Legacy stack was already unused outside `ChainDecomposersTests` — that test will be ported to the v2 type as part of this phase).

After Phase 7: `Legacy/` is **empty**. Folder can be deleted.

### Phase 8 — kill the `RecursiveGraphBasedGeneratorGrid2D` duplication

`RecursiveGraphBasedGeneratorGrid2D.SetupGenerator` duplicates ~60 % of `GraphBasedGeneratorGrid2D.SetupGenerator`. Pull the shared wiring into a single static factory (`Generators/Grid2D/GeneratorFactory` or simply into `GraphBasedGeneratorGrid2DUtils` after it's renamed) and have both generators call it with a different "inner generator" strategy.

### Phase 9 — collapse dead interfaces left over

After Phases 0–8, the following single-impl v2 interfaces should be inlined (delete the interface, change all `: IX` to a sealed class or to the inherited base):

- `Common/Doors/IDoorSocketResolver` → fold into `DefaultDoorSocketResolver` (sealed class)
- `Common/RoomShapeGeometry/IRoomShapeGeometry<…>` → fold into `FastGridPolygonGeometry<…>` (sealed class; one impl)
- `Common/Constraints/IEnergyUpdater<…>` → delegate `Action<TEnergyData>` in `ConstraintsEvaluator`
- `Common/Constraints/FixedConfigurationConstraint/IFixedConfigurationConstraint` → fold into `FixedConfigurationConstraint`
- `Graphs/IImmutableGraph<T>` → fold into `UndirectedImmutableGraph<T>` (sealed class)
- `GraphBasedGenerator/Grid2D/Constraints/IGeneratorConstraintGrid2D<TRoom>` → drop the marker; type the constraint as the concrete class.

### Phase 10 — generics that always have the same argument

Replace the always-same-arg generics with their concrete form (or drop the parameter and inline). After this phase:

- `ConfigurationGrid2D<TNode, TEnergyData>` → `ConfigurationGrid2D` (always `TNode = RoomNode<int>`, `TEnergyData = EnergyData` — verifiable by grep)
- `RoomShapesHandlerGrid2D<TNode, TConfiguration>` → `RoomShapesHandlerGrid2D`
- `LevelGeometryData<TRoom>` → `LevelGeometryData` (depends on the non-generic `RoomTemplateInstanceGrid2D`)
- `Layout<TRoom, TConfiguration>` → `LayoutGrid2D<TRoom>`-shaped (re-use the existing v2 layout type; or drop the wrapper)
- `LevelDescriptionBase<TRoom, TRoomDescription>` → keep; the test surface implies TRoomDescription is `RoomDescriptionGrid2D` but other room-descriptions are user extensions, so this generic earns its keep.

If a generic really only ever has one arg in the in-tree tests, we make it concrete. If users might want their own TRoomDescription, we keep the generic and only fix the over-genericised TConfiguration/TEnergyData/TNode.

### Phase 11 — final cleanup: namespace and folder rename, AOT polish

- Rename `GraphBasedGenerator/` → `Generators/` (or, even simpler: top-level namespace becomes `Edgar` and the v2 public types live at `Edgar.Generators.*`).
- Move all `using Edgar.Legacy.*;` lines to point at the new `Algorithms/`, `Common/Interfaces/` namespaces.
- Switch `[Obsolete]` markers on:
  - `Graphs/IGraph<T>.GetNeighbours` (use `GetNeighbors`)
  - `Common/ChainDecomposition/Chain<TNode>(...)` old ctor
  - `Legacy/GeneralAlgorithms.Algorithms.Common.Extensions.Mod` — make it an instance method on the new namespace, drop the `using static` alias.
- Add `[assembly: InternalsVisibleTo("Edgar.Tests")]` to allow tests to reach `Generators/Grid2D/Internal/*` directly.
- Add `Nullable` reference types incrementally (start with `Generators/`, then `Geometry/`, then `Graphs/`, then the rest).
- Add `[MethodImpl(MethodImplOptions.AggressiveInlining)]` discipline to `Geometry/Vector2Int`, `RectangleGrid2D`, `OrthogonalLineGrid2D` (the hot geometry types — AOT benefits from inlining).
- Remove all 40+ `// TODO: remove later` comments that are no longer relevant.

### Phase 12 — tests project cleanup

- Move `Edgar.Tests/Core/ConfigurationSpaces/CSGeneratorTests.cs` (commented-out body) to a `disabled/` folder or delete it.
- Delete `Edgar.Tests/Grid/ConfigurationSpaceGeneratorTests.cs` and `Edgar.Tests/Grid/ConfigurationSpacesTests.cs` (all bodies are commented out).
- Re-enable `Edgar.Tests/Utils/Statistics/EntropyCalculatorTests.cs` only after we have actually implemented `Edgar.Legacy.Utils.Statistics.EntropyCalculator`; otherwise leave the `<Compile Remove>` line in place.

## 4. Generics collapse rules

The rule: a generic parameter is justified only if (a) there is a second concrete in-tree instantiation, OR (b) the type is part of the public extension surface and the parameter is *documented* as a user extension point (e.g. `LevelDescriptionBase<TRoom, TRoomDescription>`).

For each in-tree generic, the order is:

1. Grep for in-tree usages of the generic.
2. If the parameter is always one type, make it non-generic.
3. If the parameter has 2+ types, decide whether the second one is a real extension point (documented public API) or vestigial — if vestigial, delete the second and make it non-generic.
4. Otherwise keep the generic and document the extension point.

## 5. Risk register

| Risk | Mitigation |
|---|---|
| The v2 generator's `LayoutController` uses `((IRandomInjectable) collab).InjectRandomGenerator(random);` in 10+ places; deleting `IRandomInjectable` would be a large mechanical refactor. | Keep `IRandomInjectable` (in `Common/Interfaces/`) for now; add a TODO to absorb into constructor injection in a later phase. |
| The tests file `MapDescriptionTests.cs` exercises `Legacy.Core.MapDescriptions.MapDescription<int>`. After Phase 5, this test will fail to build. | Update the test to use `LevelDescriptionGrid2D<int>` (or `LevelDescriptionBase<int, RoomDescriptionGrid2D>`) instead. Map the assertions. |
| The tests file `ChainDecomposersTests.cs` uses `BreadthFirstChainDecompositionOld`. After Phase 7, this type is gone. | Port the test to `GraphBasedGenerator.Common.ChainDecomposition.Legacy.BreadthFirstChainDecomposition<int>` (the algorithm is identical). |
| `3rd packages/RangeTree` is used only by `Legacy.GeneralAlgorithms.Algorithms.Polygons.GridPolygonPartitioning` (after the move: `Algorithms/Polygons/GridPolygonPartitioning`). The vendored package still has its own namespace; only the consumer's namespace moves. | After Phase 6, the consumer file's `using` directives point at the vendored package's namespace, not at `Edgar.Legacy.*` — so the rename is one-shot. |
| AOT and `InternalsVisibleTo` — AOT strips what the linker thinks is unused. `Internal` types used only via the public API are fine; types used only from `Edgar.Tests` are at risk of being stripped. | After Phase 11's `InternalsVisibleTo("Edgar.Tests")`, also add `<IsTrimmable>true</IsTrimmable>` to `Edgar.csproj` and run a publish test (`dotnet publish -c Release -r win-x64`) to verify nothing is over-stripped. |
| Removing `IConfiguration<out TShapeContainer, out TNode>` (Legacy) may break the `TouchingConstraints<…>` class (already unused but referenced as a generic constraint somewhere). | `TouchingConstraints` is dead; delete it in Phase 0. |
| The 5-segment namespace `Edgar.Legacy.Utils.GraphAnalysis.Analyzers.NodesInsideCycle` collapses when the parent is deleted, but tests reference it. | After Phase 7 there is no `Legacy/`; the analysis code moves to `Algorithms/GraphAnalysis/...` and tests get a `using Edgar.Algorithms.GraphAnalysis.Analyzers.NodesInsideCycle;`. |

## 6. Definition of done

- [ ] `src/Edgar/Legacy/` directory no longer exists.
- [ ] `dotnet test src/Edgar.Tests/Edgar.Tests.csproj -c Debug` → **55 passed, 1 ignored, 0 failed** (or better — additional tests we add for the new public types).
- [ ] `dotnet publish src/Edgar/Edgar.csproj -c Release -r win-x64` succeeds and the published DLL has fewer public types than today (target: ≤ 100 public types, vs. today's ~219).
- [ ] No `// TODO: remove later` comments in the main source.
- [ ] No file whose body is empty or fully commented out.
- [ ] No file whose `using` directives contain only unused types.
- [ ] No single-implementation interface in the v2 layer (with the documented exception of `IDoorSocket` which is a user extension point).
- [ ] Grep for `Edgar.Legacy` in `src/Edgar` returns 0 matches.
- [ ] Grep for `Edgar.Legacy` in `src/Edgar.Tests` returns 0 matches (the tests no longer reach into Legacy).

## 7. Open questions (to resolve before / during execution)

1. **Is `GraphBasedGeneratorConfiguration<TNode>` a user-extensible public class?** If yes, keep its public surface but stop inheriting from `DungeonGeneratorConfiguration`. If no, fold it into a static factory that takes the few knobs users actually set.
2. **Should `IDoorSocket` stay a public interface?** It has zero in-tree implementations and is the only point where a user *must* write code to make a door mode work. Recommend keeping it as a public extension point.
3. **Should `LevelDescriptionBase<TRoom, TRoomDescription>` stay generic on `TRoomDescription`?** Users can write their own room descriptions. Recommend keeping the generic; recommend dropping the redundant `TRoom` (always `int` in tests).
4. **What to do with `RoomNode<TRoom>`?** It carries only an `id` and a `room`. The commented-out `==`/`!=` suggests the type was meant to be a value type. Consider converting to `readonly record struct` and re-adding the equality operators.
5. **Are we comfortable deleting the v1 `DungeonGenerator` (260 LoC) and the entire v1 stack?** It's only referenced by `DungeonGeneratorConfiguration.SmartClone` (which is called from the v2 `GraphBasedGeneratorConfiguration.SmartClone`, which we are rewriting in Phase 5). The only non-test user is the dead `PlatformersGenerator`.
6. **What is the policy on breaking the package's public API?** This is `2.0.0-alpha.1`, so breaking is acceptable. The 1.0.x public API in the upstream NuGet is `DungeonGenerator<TNode>` / `MapDescription<TRoom>` — deleting those is a deliberate API break documented in the alpha-2 release notes.

## 8. Order of execution summary

```
Phase 0  : delete 24 dead files                              (no test changes)
Phase 1  : delete 2 dead interfaces                          (config inline)
Phase 2  : collapse EnergyData interface pyramid             (-4 interfaces)
Phase 3  : delete Legacy ConfigurationSpaces stack           (-5 files, -2 interfaces)
Phase 4  : break v2 → Legacy doors dependency                (-7 files)
Phase 5  : replace DungeonGeneratorConfiguration inheritance(-12 files)
Phase 6  : rename Legacy/GeneralAlgorithms → Algorithms/      (rename only)
Phase 7  : delete remaining Legacy/Core/                     (-30+ files)
Phase 8  : kill RecursiveGenerator duplication              (refactor)
Phase 9  : collapse dead v2 interfaces                       (-6 interfaces)
Phase 10 : collapse redundant generics                       (-4 type params)
Phase 11 : namespace rename + AOT polish                     (rename + InternalsVisibleTo)
Phase 12 : tests project cleanup                             (test refactor)
```

Estimated outcome: from 235 files / 219 public types / 57 interfaces to **~95 files / ≤ 100 public types / ≤ 12 interfaces** (target), with `Legacy/` gone and a single coherent v2 generator stack.

## 9. Out of scope

- Replacing `Legacy/GeneralAlgorithms/Algorithms/Polygons/GridPolygonPartitioning.cs` (690 LoC) with a better algorithm. Keep as-is; the algo is tested via the polygons tests in the upstream.
- Replacing the SA evolver with a different optimiser.
- Adding new test cases (we will only port / preserve the existing 56 tests).
- AOT / IL trimming tuning beyond what's listed in Phase 11.
- Documentation beyond what's in the public-API symbols.
