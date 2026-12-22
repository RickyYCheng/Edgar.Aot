// SPDX-FileCopyrightText: 2026 RickyYCheng
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using Edgar.Algorithms.Algorithms.Common;
using Edgar.Algorithms.Algorithms.Polygons;
using Edgar.Generators.Common;
using Edgar.Generators.Common.Doors;
using Edgar.Generators.Grid2D;
using Edgar.Generators.Grid2D.Internal;
using Edgar.Geometry;
using NUnit.Framework;
using Configuration = Edgar.Generators.Grid2D.Internal.ConfigurationGrid2D<int, Edgar.Generators.Common.Configurations.EnergyData>;

namespace Edgar.Tests.Core.ConfigurationSpaces;

[TestFixture]
public class SharedSpaceTests
{
    [Test]
    public void EquivalentCorridorVariantsReuseSweepsButOrientationAndTemplateOrderMatter()
    {
        var level = new LevelDescriptionGrid2D<int>();
        var room = new RoomTemplateGrid2D(PolygonGrid2D.GetSquare(6), new SimpleDoorModeGrid2D(1, 1));
        var hall = new RoomTemplateGrid2D(PolygonGrid2D.GetRectangle(3, 1), new SimpleDoorModeGrid2D(1, 0),
            allowedTransformations: [TransformationGrid2D.Identity, TransformationGrid2D.Rotate90]);
        for (var i = 0; i < 9; ++i)
        {
            var corridor = i % 2 != 0;
            level.AddRoom(i, new RoomDescriptionGrid2D(corridor, [corridor ? hall : room]));
            if (i > 0)
                level.AddConnection(i - 1, i);
        }
        var map = new LevelDescriptionMapping<int>(level);
        var factory = new ConfigurationSpacesGenerator(new PolygonOverlap(), DoorHandler.DefaultHandler,
            new OrthogonalLineIntersection(), new GridPolygonUtils());
        var geometry = LevelGeometryData<RoomNode<int>>.Create(map, factory.GetRoomTemplateInstances);
        var shapes = GraphBasedGeneratorGrid2DUtils.GetShapesForNodes(map, geometry);
        var ids = map.GetMapping();
        shapes[ids[5]].Reverse();
        shapes[ids[7]] = [shapes[ids[7]][0]];

        var spaces = new ConfigurationSpacesGrid2D<Configuration, RoomNode<int>>(map, shapes: shapes);
        Configuration At(int i) => new() { Room = ids[i], RoomShape = shapes[ids[i]][0] };
        var sweep = spaces.GetConfigurationSpace(At(0), At(2));
        Assert.That(sweep.Lines.Length, Is.Positive);
        Assert.That(spaces.GetConfigurationSpace(At(2), At(4)), Is.SameAs(sweep));
        Assert.That(spaces.GetConfigurationSpace(At(4), At(6)), Is.Not.SameAs(sweep));
        Assert.That(spaces.GetConfigurationSpace(At(6), At(8)), Is.Not.SameAs(sweep));
    }

    [Test]
    public void MergingPreservesDisjointRangesAndOneWayDoors()
    {
        DoorLineGrid2D At(int x, int y, DoorType type = DoorType.Exit) =>
            new(new(new(x, y), new(x, y), OrthogonalLineGrid2D.Direction.Right), 1, null, type);
        var first = At(0, 0);
        var next = At(1, 0, DoorType.Entrance);
        var parallel = At(2, 2);
        var tail = At(3, 0);
        var result = DoorUtils.MergeDoorLines(new List<DoorLineGrid2D> { first, parallel, next, tail });
        Assert.That(result, Is.EqualTo(new[] { first, parallel, next, tail }));
        var merged = DoorUtils.MergeDoorLines(new List<DoorLineGrid2D> { first, parallel, At(1, 0) });
        Assert.That(merged, Has.Count.EqualTo(2));
        Assert.That(merged[0], Is.EqualTo(parallel));
        Assert.That(merged[1].Line.Length, Is.EqualTo(1));
    }
}
