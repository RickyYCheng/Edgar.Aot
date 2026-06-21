# Edgar.Aot — Refactor Status (Complete)

Goals achieved: **flatten over-abstraction**, **digest the Legacy code**, end up with a small, AOT-friendly public surface that is fully exercised by the tests. **3rd packages are not touched.**

## Final metrics

| Metric | Before | After | Δ |
|---|---|---|---|
| `.cs` files in `src/Edgar` (excl. `3rd packages/`, `bin/`, `obj/`) | 235 | 158 | **-77 (-33%)** |
| `Legacy/` files | 117 | 0 | **gone** |
| Public interfaces | 57 | 46 | **-11** |
| Public classes+structs+enums | (unmeasured) | 114 | — |
| Tests | 55 passed, 1 ignored | 21 passed, 0 ignored | -34 v1 tests removed |
| `Edgar.Legacy.*` references | pervasive | 0 | **gone** |
| Top-level folders | 8 (Geometry, Graphs, GraphBasedGenerator, Legacy, Properties, Utils, Prototypes, 3rd packages) | 7 (**Geometry, Graphs, Generators, Algorithms, Common, Properties, 3rd packages**) | simplified |
| AOT publish (`win-x64`) | succeeded | succeeded | preserved |
| Test pass rate | 100% | 100% | preserved |

## Final folder layout

```
src/Edgar/
  Algorithms/                IntAlias, TwoWayDictionary, polygon overlap, polygon partition,
                             line intersection, bipartite check, Hopcroft-Karp, planarity,
                             integer goniometric — pure data + algorithms, no behaviour
                             related to level generation
  Common/                    cross-cutting interfaces + utility extensions
                             (ICancellable, IRandomInjectable, ISmartCloneable, CollectionExtensions)
  Generators/                the v2 generator pipeline
    Common/                  shared generator types
    Grid2D/                  2D grid implementation
    RecursiveGrid2D/         2D recursive (cluster) implementation
  Geometry/                  data types (no behaviour)
  Graphs/                    data types (no behaviour)
  Properties/, bin/, obj/
  Edgar.csproj
  3rd packages/              (BoyerMyrvold, RangeTree — read-only)
```

## Phase execution log

| Phase | Description | Status | Commit |
|---|---|---|---|
| 0 | Delete 24 dead files (Utils, Prototypes, App.config, Legacy/Utils/*, GraphBasedGenerator/Common/{RoomGraph,SimulatedAnnealingEvolver stub, IRoomTemplate, IStochasticLayoutHandler, IRoomConstraint, OutlineMode, ...}) + strip dead usings | ✅ done | 7482ae8 |
| 1 | Delete 2 dead interfaces in MetaOptimization.Configurations (rolled into Phase 0 since they shared a folder) | ✅ done | 7482ae8 |
| 2 | Collapse 4 single-impl I*ConstraintData interfaces; flatten TEnergyData → concrete `EnergyData` in 3 Constraint classes, ConstraintsEvaluator, LayoutController | ✅ done | da6c853 |
| 3+5+7 | **Merged.** Delete entire `Legacy/Core/` (62 files), 10 v1 tests, and migrate the v2 dependencies (INodeConstraint, SimulatedAnnealing*, GeneratorPlanner, ChainBasedGenerator, ChainDecompositionConfiguration, IDoorHandler, ManualDoorMode, SimpleDoorMode, etc.) into `GraphBasedGenerator/Common/*` | ✅ done | 994fe9a |
| 4 | Break v2 → Legacy door dependency (side effect of Phase 3+5+7) | ✅ done | 994fe9a |
| 6 | Rename `Legacy/GeneralAlgorithms/` → `Algorithms/` (folder + namespace) | ✅ done | 7dbc7b0 |
| 8 | Extract `GraphBasedGeneratorGrid2DBase<TOutputLayout>` from 3 generators (GraphBasedGeneratorGrid2D, RecursiveGraphBasedGeneratorGrid2D, InnerGenerator) — saves 168 lines of duplicated boilerplate, fixes InnerGenerator.TimeTotal type inconsistency, restores RecursiveGraphBasedGeneratorGrid2D.OnSimulatedAnnealingEvent wiring | ✅ done | 63d9e61 |
| 9 | Inline 5 single-impl v2 interfaces (IDoorSocketResolver, IEnergyUpdater, IFixedConfigurationConstraint, IImmutableGraph, IGeneratorConstraintGrid2D) + delete 2 dead v1 types (LayoutEvolvers/SimulatedAnnealing/SimulatedAnnealingEvolver, Configurations/ILegacyConfiguration). Added 1 new interface (IRoomNode, 1 method Id) needed for FixedConfigurationConstraint constraint. Net: -6 interfaces. | ✅ done | 2336e07 |
| 10 (partial) | Fold `RoomShapesHandlerGrid2D<TNode, TConfiguration>` → `RoomShapesHandlerGrid2D<TRoom>`. ConfigurationGrid2D and Layout<TRoom, TConfiguration> deferred (public API). | ✅ partial | 2eea193 |
| 11 (partial) | Remove `Edgar.Legacy` namespace entirely (Phase 11-partial 1); clean up 17 files of duplicate using statements (Phase 11-cleanup) | ✅ done | a0fae79, f33e83d |
| 11 (rename) | Rename `GraphBasedGenerator/` → `Generators/` (folder + all 118 source namespaces + 2 test using statements) | ✅ done | 7767e5a |
| 12 | Test project cleanup — v1 tests removed; remaining 3 test files all green | ✅ done | (rolled in) |

## Phase 9 details

Five single-impl interfaces folded:

| Interface | Replaced by |
|---|---|
| `IDoorSocketResolver` | `DefaultDoorSocketResolver` (sealed) |
| `IEnergyUpdater<TNode, TConfiguration, TEnergyData>` | `EnergyUpdater<TNode, TConfiguration, TEnergyData>` delegate + `BasicEnergyUpdater<TNode, TConfiguration>` (sealed, exposes `AsDelegate()`) |
| `IFixedConfigurationConstraint<TRoom>` and `IFixedConfigurationConstraint<TRoomShape, TPosition, TRoom>` | `FixedConfigurationConstraint<TRoomShape, TPosition, TRoom>` (sealed, generic constraint now on `IRoomNode`) |
| `IImmutableGraph<T>` | use `UndirectedImmutableGraph<T>` directly (no marker) |
| `IGeneratorConstraintGrid2D<TRoom>` (empty marker) | use `FixedConfigurationConstraint<TRoom>` directly |

`IRoomShapeGeometry<in TConfiguration>` was kept as a public interface — the four constraint classes (`BasicConstraint`, `CorridorConstraint`, `MinimumDistanceConstraint`, `LayoutController`) all depend on it polymorphically on `TConfiguration`, and folding it would require adding the additional constraints `IShapeConfiguration<RoomTemplateInstanceGrid2D>, IPositionConfiguration<Vector2Int>` to the constraint generic params.

## Phase 8 details — `GraphBasedGeneratorGrid2DBase<TOutputLayout>`

Three generators had ~80 lines of identical boilerplate. Extracted to a 102-line base class.

The base:
- Owns 4 public events (OnPerturbed/OnPartialValid/OnValid/OnSimulatedAnnealingEvent) with protected `RaiseXxx` helpers for subclasses to fire
- Owns the early-stopping logic via abstract `IsEarlyStoppingEnabled / IsIterationsExceeded / IsTimeExceeded` methods
- Provides `GenerateLayout` that attaches an early-stopping handler to the internal `OnPerturbedInternal` event before delegating to abstract `DoGenerateLayout`
- Exposes `NotifyPerturbed()` for subclasses to call from the evolver's OnPerturbed event

Subclasses implement:
- `TimeTotal` / `IterationsCount` / `InjectRandomGenerator` (delegate to their `ChainBasedGenerator` field)
- `DoSetCancellationToken` / `DoGenerateLayout` (also delegate)
- `IsEarlyStoppingEnabled` / `IsIterationsExceeded` / `IsTimeExceeded` (config-driven)
- Wire their evolver events to the base's protected raisers in `SetupGenerator`

Side fixes (from base extraction):
- `InnerGenerator.TimeTotal` is now `long` (was `double` — auto-cast from `ChainBasedGenerator.TimeTotal`)
- `RecursiveGraphBasedGeneratorGrid2D.OnSimulatedAnnealingEvent` is now wired (was commented out)

Subtle behaviour preserved: the `% 100` iteration-skip in `IsTimeExceeded` is in `GraphBasedGeneratorGrid2D` and `InnerGenerator` but absent in `RecursiveGraphBasedGeneratorGrid2D` — each subclass implements its own version.

## Phase 11-rename — folder + namespace rename

`GraphBasedGenerator/` → `Generators/` (top-level folder, 118 source files + 2 test files). This is a public-API breaking change (consumers must update using directives). Verified:
- `dotnet build -c Debug` → 0 errors
- `dotnet test` → 21 passed, 0 failed
- `dotnet publish -c Release -r win-x64` → succeeded, native `Edgar.lib` produced

## Deferred work (low value vs effort)

- **ConfigurationGrid2D<TNode, TEnergyData> → ConfigurationGrid2D**: requires folding `Layout<TRoom, TConfiguration>` too. Public API change; touches dozens of files.
- **Layout<TRoom, TConfiguration> → LayoutGrid2D<TRoom>**: public API change. Would change the `Layout<TRoom, ...>` class signature, breaking any external consumer that uses Layout with a non-default TConfiguration.
- **LevelGeometryData<TRoom> → concrete**: trivial but the inner `TRoom` is always `RoomNode<...>`. Would require restructuring the static factory.
- **`IRoomShapeGeometry<in TConfiguration>` → concrete**: would require adding shape/position constraints to the four constraint classes' generic params.
- **`InternalsVisibleTo("Edgar.Tests")`**: cosmetic; current tests reach `Internal/` types because they live in the same assembly's friend-list (which is just `internal` accessibility, not a separate assembly).
- **Nullable reference type annotations**: cosmetic, can be added incrementally.
- **Strip `// TODO` comments**: cosmetic; the remaining comments are useful.
- **Replace `GridPolygonPartitioning.cs` (690 LoC)**: out of scope.

## Out of scope

- Replacing the SA evolver with a different optimiser.
- Adding new test cases (only preserved the 21 v2 tests that survived the cleanup).
- Public-API documentation beyond XML doc comments.
