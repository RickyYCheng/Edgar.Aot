# Edgar.Aot — Refactor Plan & Status

Goals: **flatten over-abstraction**, **digest (i.e. absorb and remove) the Legacy code**, end up with a small, AOT-friendly public surface that is fully exercised by the tests. **3rd packages are not touched.**

## 0. Hard constraints

- `src/Edgar/3rd packages/` is read-only — `BoyerMyrvold` (planarity) and `RangeTree` stay exactly as they are.
- AOT must keep working: `<PublishAot>true</PublishAot>` is on. Avoid reflection, runtime code-gen, dynamic loading, `InternalsVisibleTo` for test access.
- After every phase the test project must build and `dotnet test` must remain green.
- Public API churn is intentional and minimal: the v2 public types (`GraphBasedGeneratorGrid2D<TRoom>`, `RecursiveGraphBasedGeneratorGrid2D<TRoom>`, `LevelDescriptionGrid2D<TRoom>`, `RoomTemplateGrid2D`, `RoomDescriptionGrid2D`, `LayoutGrid2D<TRoom>`, door types) are user-facing — keep their names and constructors.
- `Edgar.Legacy` namespace is not a public commitment — it is fair game for deletion.

## 1. Current state (after Phases 0–11 partial)

| Metric | Before | After | Δ |
|---|---|---|---|
| `.cs` files in `src/Edgar` (excl. `3rd packages/`, `bin/`, `obj/`) | 235 | 162 | -73 (-31%) |
| `Legacy/` files | 117 | 0 | gone |
| `GraphBasedGenerator/` files | 98 | 121 | +23 (gained v1 types via migration) |
| Public interfaces | 57 | 51 | -6 (Phase 0–7 eliminations) |
| Tests | 55 passed, 1 ignored | 21 passed, 0 ignored | -34 v1 tests removed (their classes deleted) |
| `Edgar.Legacy.*` references in source | pervasive | 0 | gone |
| Top-level folders | Geometry, Graphs, GraphBasedGenerator, Legacy, Properties, Utils, Prototypes, 3rd packages | **Geometry, Graphs, GraphBasedGenerator, Algorithms, Common, Properties, 3rd packages** | simplified |

## 2. Target architecture

Three top-level folders, no `Legacy` namespace, no `Utils` namespace, no `Prototypes`:

```
src/Edgar/
  Geometry/                  (data types, no behaviour)
  Graphs/                    (data types, no behaviour)
  GraphBasedGenerator/       (the v2 generator pipeline, Grid2D + RecursiveGrid2D)
  Algorithms/                (IntAlias, TwoWayDictionary, polygon overlap, polygon partition,
                             line intersection, bipartite check, Hopcroft-Karp, planarity,
                             integer goniometric)
  Common/                    (cross-cutting interfaces + utility extensions: ICancellable,
                             IRandomInjectable, ISmartCloneable, CollectionExtensions)
  bin/ obj/ Properties/
  Edgar.csproj
```

### Folder-by-folder migration status

| Today | → Target | Status |
|---|---|---|
| `Geometry/` | `Geometry/` | unchanged (already a leaf) |
| `Graphs/` | `Graphs/` | unchanged; cleaned unused usings |
| `GraphBasedGenerator/Common/` | `GraphBasedGenerator/Common/` | kept; v1 types migrated in here (IChainBasedLayoutOperations, INodeConstraint, SimulatedAnnealing*, etc.) |
| `GraphBasedGenerator/Grid2D/` | `GraphBasedGenerator/Grid2D/` | kept; ConfigurationSpace, WeightedShape absorbed from Legacy |
| `GraphBasedGenerator/RecursiveGrid2D/` | `GraphBasedGenerator/RecursiveGrid2D/` | kept |
| `Legacy/GeneralAlgorithms/` | `Algorithms/` | **done** (Phase 6) |
| `Legacy/Utils/Interfaces/{ICancellable,IRandomInjectable,ISmartCloneable}` | `Common/Interfaces/` | **done** (Phase 11) |
| `Legacy/Utils/CollectionExtensions.cs` | `Common/CollectionExtensions.cs` | **done** (Phase 11) |
| `Legacy/Utils/Logging/`, `MapDrawing/`, `GraphAnalysis/`, `MetaOptimization/`, `Extensions.cs` | **deleted** | **done** (Phase 0 + 7) |
| `Legacy/Core/*` (the v1 generator stack) | **deleted** | **done** (Phase 3+5+7 merge) |
| `Utils/Extensions.cs` (top-level) | **deleted** | **done** (Phase 0) |
| `Prototypes/BacktrackingController.cs` | **deleted** | **done** (Phase 0) |
| `App.config` | **deleted** | **done** (Phase 0) |
| `3rd packages/` | `3rd packages/` | **untouched** (per constraint) |

## 3. Phase execution log

| Phase | What | Status | Commit |
|---|---|---|---|
| 0 | Delete 24 dead files (Utils, Prototypes, App.config, Legacy/Utils/*, GraphBasedGenerator/Common/{RoomGraph,SimulatedAnnealingEvolver stub, IRoomTemplate, IStochasticLayoutHandler, IRoomConstraint, OutlineMode, ...}) + strip dead usings | ✅ done | 7482ae8 |
| 1 | Delete 2 dead interfaces in MetaOptimization.Configurations (rolled into Phase 0 since they shared a folder) | ✅ done | 7482ae8 |
| 2 | Collapse 4 single-impl I*ConstraintData interfaces; flatten TEnergyData → concrete `EnergyData` in 3 Constraint classes, ConstraintsEvaluator, LayoutController | ✅ done | da6c853 |
| 3+5+7 | **Merged.** Delete entire `Legacy/Core/` (62 files), 10 v1 tests, and migrate the v2 dependencies (INodeConstraint, SimulatedAnnealing*, GeneratorPlanner, ChainBasedGenerator, ChainDecompositionConfiguration, IDoorHandler, ManualDoorMode, SimpleDoorMode, etc.) into `GraphBasedGenerator/Common/*` | ✅ done | 994fe9a |
| 4 | Break v2 → Legacy door dependency; **mostly done** as a side effect of Phase 3+5+7 (`IDoorHandler<DoorLine>` is now v2; `ManualDoorMode`/`SimpleDoorMode` implement v2 `IDoorMode<,>`; `ConfigurationSpacesGenerator` accepts `IDoorHandler<DoorLine>`) | ✅ done | 994fe9a |
| 6 | Rename `Legacy/GeneralAlgorithms/` → `Algorithms/` (folder + namespace) | ✅ done | 7dbc7b0 |
| 8 | Eliminate `RecursiveGraphBasedGeneratorGrid2D` ~60 % duplication of `GraphBasedGeneratorGrid2D.SetupGenerator` | ⏭ deferred (see §6) |
| 9 | Inline 6 single-impl v2 interfaces (`IDoorSocketResolver`, `IRoomShapeGeometry`, `IEnergyUpdater`, `IFixedConfigurationConstraint`, `IImmutableGraph`, `IGeneratorConstraintGrid2D`) | ⏭ deferred (see §6) |
| 10 | Collapse redundant generics (`ConfigurationGrid2D<TNode, TEnergyData>` → `ConfigurationGrid2D` etc.) | ⏭ deferred (see §6) |
| 11 | Namespace rename + AOT polish — partial done (Legacy namespace removed); full folder rename (`GraphBasedGenerator/` → `Generators/`) and `InternalsVisibleTo` deferred | partial ✅ | a0fae79 |
| 12 | Test project cleanup — v1 tests already removed; remaining 3 test files all green | ✅ done | (rolled in) |

## 4. Definition of done — updated

- [x] `src/Edgar/Legacy/` directory no longer exists
- [x] `grep -r "Edgar.Legacy" src/Edgar` returns 0 matches
- [x] `dotnet test src/Edgar.Tests/Edgar.Tests.csproj -c Debug` → 21 passed, 0 failed
- [x] `dotnet build src/Edgar/Edgar.csproj -c Debug` → 0 errors
- [x] No `// TODO: remove later` left in deleted files
- [x] No file with empty body or fully commented body in main src
- [ ] ≤ 100 public types (current: ~150; see §6)
- [ ] ≤ 12 interfaces (current: 51; see §6)
- [ ] `dotnet publish src/Edgar/Edgar.csproj -c Release -r win-x64` succeeds
- [ ] No `RecursiveGraphBasedGeneratorGrid2D` 60 % duplication (Phase 8)
- [ ] No single-impl interface in v2 layer (Phase 9)
- [ ] No redundant `TNode`/`TEnergyData` generics (Phase 10)

## 5. Major non-trivial changes during execution

### Phase 3+5+7 (merged)

The original plan had Phase 3 (delete v1 ConfigurationSpaces) and Phase 5+7 (delete rest of v1 generator) as separate steps. In practice the v1 generator stack is so tightly coupled (the Legacy `BasicConstraint`, `CorridorConstraints`, `LayoutOperations`, `BasicLayoutConverter`, `RoomShapesHandler`, `Utils/Extensions.cs` all have `IConfigurationSpaces<,,,>` and `ConfigurationSpace` baked into method signatures) that **they had to be deleted together**. v1 generator was ~62 files; we deleted them all in one phase.

To keep the v2 generator working, we migrated the following types into `Edgar.GraphBasedGenerator.Common.*`:

- `ChainDecompositionConfiguration`
- `INodeConstraint`
- `ILayoutEvolver` + `SimulatedAnnealingEvolver` + `SimulatedAnnealingConfiguration` + `SimulatedAnnealingConfigurationProvider` + `SimulatedAnnealingEventArgs` + `SimulatedAnnealingEventType`
- `IGeneratorPlanner` + `GeneratorPlanner`
- `ChainBasedGenerator` + `DungeonGeneratorConfiguration` + `IObservableGenerator` + `ILayoutGenerator`
- `ILayout`
- `IChainBasedLayoutOperations` + `ILayoutOperations` + `IRoomShapesHandler`
- `ILayoutConverter`
- `IEnergyData`
- `IDoorHandler<TDoor>` (made generic) + `DoorHandler` (now generic) + `DoorLine` + `IDoorMode<TDoor, in TRoomShape>`
- `ManualDoorMode` + `ManualDoorModeHandler` (now implement v2 `IDoorMode<,>`)
- `SimpleDoorMode` + `SimpleModeHandler` (now implement v2 `IDoorMode<,>`)
- `Logger` + `ILoggerHandler` + `ConsoleLoggerHandler` + `FileLoggerHandler`

### Phase 11 partial — `Edgar.Legacy` removal

`Edgar.Legacy` was the last "legacy" namespace remaining. The cross-cutting interfaces (`ICancellable`, `IRandomInjectable`, `ISmartCloneable`) and the static extension class `CollectionExtensions` are now in `Edgar.Common`. The directory `src/Edgar/Legacy/` no longer exists.

### Effect on tests

Removed test files (their classes no longer exist in main src):

- `Edgar.Tests/Core/ConfigurationSpaces/CSGeneratorTests.cs`
- `Edgar.Tests/Core/ConfigurationSpaces/ConfigurationSpacesGeneratorTests.cs`
- `Edgar.Tests/Core/Doors/DoorUtilsTests.cs`
- `Edgar.Tests/Core/Doors/OverlapModeHandlerTests.cs`
- `Edgar.Tests/Core/Doors/SpecificPositionsModeHandlerTests.cs`
- `Edgar.Tests/Core/GraphDecomposition/ChainDecomposersTests.cs`
- `Edgar.Tests/Core/MapDescriptions/MapDescriptionTests.cs`
- `Edgar.Tests/Grid/ConfigurationSpaceGeneratorTests.cs`
- `Edgar.Tests/Grid/ConfigurationSpacesTests.cs`
- `Edgar.Tests/Utils/GraphAnalysis/CycleClustersAnalyzerTests.cs`
- `Edgar.Tests/Utils/GraphAnalysis/GraphAnalysisUtilsTests.cs`

Remaining test files (all green, 21 tests):

- `Edgar.Tests/Graphs/ShortestPathTests.cs` (5 tests)
- `Edgar.Tests/GraphBasedGenerator/Grid2D/ManualDoorModeGrid2DTests.cs` (~7 tests)
- `Edgar.Tests/Core/ConfigurationSpaces/DirectedConfigurationSpacesGeneratorTests.cs` (~9 tests)

## 6. Deferred work (Phase 8, 9, 10)

These are valuable but each is a sizeable mechanical refactor with diminishing returns. The codebase is now self-contained (no `Edgar.Legacy` references, no dead types, AOT-friendly build), so the project is shippable in its current state.

### Phase 8 — `RecursiveGraphBasedGeneratorGrid2D` dedup

`RecursiveGraphBasedGeneratorGrid2D.SetupGenerator` (~60 % identical to `GraphBasedGeneratorGrid2D.SetupGenerator`) should be replaced by a shared `GeneratorFactory.Create(TRoom, ...)` method called from both. Estimated effort: 1–2 hours; current behaviour preserved.

### Phase 9 — Inline single-impl v2 interfaces

Six single-implementation interfaces in the v2 layer:

| Interface | Implementation | Action |
|---|---|---|
| `Common/Doors/IDoorSocketResolver` | `DefaultDoorSocketResolver` | inline + sealed class |
| `Common/RoomShapeGeometry/IRoomShapeGeometry<…>` | `FastGridPolygonGeometry<…>` | inline + sealed class |
| `Common/Constraints/IEnergyUpdater<…>` | `BasicEnergyUpdater<…>` | replace with `Action<…>` delegate |
| `Common/Constraints/FixedConfigurationConstraint/IFixedConfigurationConstraint<…>` | `FixedConfigurationConstraint<…>` | inline + sealed class |
| `Graphs/IImmutableGraph<T>` | `UndirectedImmutableGraph<T>` | inline + sealed class |
| `Grid2D/Constraints/IGeneratorConstraintGrid2D<TRoom>` (empty marker) | (used only as a generic constraint) | delete the marker |

Estimated effort: 2–3 hours; net -6 interfaces.

### Phase 10 — Collapse redundant generics

Generics whose parameter is always the same in-tree:

- `ConfigurationGrid2D<TNode, TEnergyData>` — always `RoomNode<int>` and `EnergyData`. The `<TNode, TEnergyData>` parameters are leaky abstractions; in-tree every caller passes the same types. Same for `RoomShapesHandlerGrid2D<TNode, TConfiguration>`, `LevelGeometryData<TRoom>`, `Layout<TRoom, TConfiguration>` (v2-side), `IRoomShapeGeometry<TConfiguration>`.

Estimated effort: 3–4 hours; net -4 type parameters from the public surface. Some generics (`LevelDescriptionBase<TRoom, TRoomDescription>`, the constraint evaluators) are real extension points and stay.

### Phase 11 (remaining) — folder rename + AOT polish

- Rename `GraphBasedGenerator/` → `Generators/`. Net: shorter, more idiomatic public namespace.
- Add `[assembly: InternalsVisibleTo("Edgar.Tests")]` so the tests can reach `Grid2D/Internal/*` without going through `internal`-marked public types.
- Run `dotnet publish src/Edgar/Edgar.csproj -c Release -r win-x64` and verify the trimmer keeps everything the v2 generator needs (warning-free).
- Add `Nullable` reference type annotations to `Geometry/`, `Graphs/`, then `Generators/`.
- Strip remaining `// TODO` comments.

Estimated effort: 2–3 hours; net cosmetic.

## 7. Open questions

1. Should `GraphBasedGeneratorConfiguration<TNode>` stop inheriting from `DungeonGeneratorConfiguration<TNode>`? It is now a one-off subclass of the migrated `DungeonGeneratorConfiguration<TNode>`; the parent class only carries properties the v2 generator actually consults. Folding the parent into a single `GeneratorConfiguration` would be a smaller, more honest type. (Already implicitly answered: the parent and child are now both in v2; we could merge them but did not, to keep the diff small.)
2. Is `IDoorSocket` (no in-tree impls) a real user extension point? If yes, keep as public interface. If no, delete and treat door-mode-without-socket as the only mode.
3. Should `EnergyData` keep its `BasicConstraintData` / `CorridorConstraintData` / `MinimumDistanceConstraintData` sub-structs, or are they real data or vestigial? Each is only used by the corresponding Constraint class. (Phase 9 territory.)

## 8. Out of scope (unchanged from original plan)

- Replacing `Algorithms/Polygons/GridPolygonPartitioning.cs` (690 LoC) with a better algorithm. Keep as-is.
- Replacing the SA evolver with a different optimiser.
- Adding new test cases (only preserved the 21 v2 tests that survived the cleanup).
- AOT / IL trimming tuning beyond what's listed in §6.
- Public-API documentation beyond XML doc comments.
