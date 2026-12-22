// SPDX-FileCopyrightText: 2026 RickyYCheng
// SPDX-License-Identifier: MIT

using System;
using System.Linq;
using Edgar.Algorithms.Algorithms.Polygons;
using Edgar.Geometry;
using NUnit.Framework;

namespace Edgar.Tests.DataStructures.Polygons;

public class BoundaryTests
{
    // Shared with the C++ and GDScript geometry suites.
    [TestCase(0, 0, 0, 2, 2, 2, 2, 0, 0, 0)]
    [TestCase(0, 0, 0, 4, 4, 4, 4, 1, -1, 1, -1, 0)]
    [TestCase(0, 0, 0, 4, 4, 4, 4, 1, 0, 1, 0, 2, 2, 2, 2, 0)]
    [TestCase(0, 0, 0, 2, 2, 2, 2, 0, 0, 0, 0, -2, -2, -2, -2, 0)]
    [TestCase(0, 0, 0, 3, 4, 3, 4, 0, 0, 0, -1, 0, -1, -1, 0, -1)]
    [TestCase(0, 0, 1, 0, 1, 1, 0, 1, 0, 0, -1, 0, -1, 6, 5, 6, 5, 5, 4, 5, 4, 4, 5, 4, 5, 5, 6, 5, 6, -1, 0, -1)]
    public void RejectsCrossingsAndInvalidContacts(params int[] coordinates)
    {
        var points = Enumerable.Range(0, coordinates.Length / 2)
            .Select(i => new Vector2Int(coordinates[2 * i], coordinates[2 * i + 1]));
        Assert.Throws<ArgumentException>(() => new PolygonGrid2D(points));
    }

    [Test]
    public void TranslatingAcrossHalfTheCoordinateRangeDoesNotChangeWinding()
    {
        var polygon = PolygonGrid2D.GetSquare(8);
        var offset = new Vector2Int(5, (1 << 30) - 4);
        Assert.That((polygon + offset).BoundingRectangle.A, Is.EqualTo(offset));
    }

    [Test]
    public void LimitRoomKeepsItsVoidAcrossAllStartVerticesAndTransforms()
    {
        Vector2Int[] points =
        [
            new(0, 0), new(70, 0), new(70, 60), new(0, 60), new(0, 0),
            new(-1, 0), new(-1, 61), new(71, 61), new(71, -1), new(0, -1),
        ];
        var partitioner = new GridPolygonPartitioning();
        var offset = new Vector2Int(35, -41);
        for (var start = 0; start < points.Length; start++)
        {
            var polygon = new PolygonGrid2D(points.Skip(start).Concat(points.Take(start)));
            foreach (var transform in TransformationGrid2DHelper.GetAll())
            {
                var parts = partitioner.GetPartitions(polygon.Transform(transform) + offset);
                Assert.That(parts.Sum(rect => rect.Area), Is.EqualTo(263));
                for (var x = -1; x <= 70; x++)
                for (var y = -1; y <= 60; y++)
                {
                    var a = new Vector2Int(x, y).Transform(transform) + offset;
                    var b = new Vector2Int(x + 1, y + 1).Transform(transform) + offset;
                    var px = Math.Min(a.X, b.X);
                    var py = Math.Min(a.Y, b.Y);
                    var expected = (x is -1 or 70 || y is -1 or 60) && (x != -1 || y != -1);
                    var count = parts.Count(r => r.A.X <= px && px < r.B.X && r.A.Y <= py && py < r.B.Y);
                    if (count != (expected ? 1 : 0))
                        Assert.Fail($"Start {start}, {transform}, cell ({x}, {y}) covered {count} times");
                }
            }
        }
    }
}
