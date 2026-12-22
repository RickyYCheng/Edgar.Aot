# Edgar.Aot

A .NET 10 port of the [Edgar-DotNet](https://github.com/OndrejNepozitek/Edgar-DotNet) grid generator for applications that use Native AOT. Reference [Edgar.csproj](src/Edgar/Edgar.csproj) from your application.

## Generate a layout

```csharp
using Edgar.Geometry;
using Edgar.Generators.Grid2D;

var template = new RoomTemplateGrid2D(PolygonGrid2D.GetSquare(6), new SimpleDoorModeGrid2D(1, 1), "Cell");
var room = new RoomDescriptionGrid2D(false, [template]);
var level = new LevelDescriptionGrid2D<string>();
level.AddRoom("Entry", room);
level.AddRoom("Vault", room);
level.AddConnection("Entry", "Vault");

var generator = new GraphBasedGeneratorGrid2D<string>(level);
generator.InjectRandomGenerator(new Random(42));
var layout = generator.GenerateLayout();
```

For a frame loop, call `BeginGeneration()` once and `Step(64, 2)` on each update. The arguments limit iterations and active milliseconds per call. Time is checked between operations. Pass zero milliseconds to use only the iteration limit. When `Done` is true, inspect `Status` before reading `Layout`. Call `CancelGeneration()` to release a suspended search.

The default random source is `System.Random`. Supply a compatible implementation to share a random stream with another engine. See [the generation tests](src/Edgar.Tests/Generators/Grid2D/GenerationStepTests.cs) for corridors, clusters, fixed rooms and cancellation.

## Tests

```sh
dotnet test EdgarDotNet.sln -c Release
```

[MIT license](LICENSE) · [GraphPlanarityTesting](src/Edgar/Vendor/GraphPlanarityTesting/LICENSE) · [RangeTree](src/Edgar/Vendor/RangeTree/LICENSE)
