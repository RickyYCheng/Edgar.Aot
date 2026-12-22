// SPDX-FileCopyrightText: 2026 RickyYCheng
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Edgar.Geometry;
using Edgar.Algorithms.Algorithms.Polygons;
using Edgar.Graphs;
using Edgar.Generators.Common;
using Edgar.Generators.Grid2D;
using Edgar.Generators.RecursiveGrid2D;
using NUnit.Framework;

namespace Edgar.Tests.Generators.Grid2D;

[TestFixture]
public class GenerationStepTests
{
    // In-memory equivalents of the upstream Acatato/Theo cases. No developer-local JSON files.
    private sealed record Room(int Id, string Name);

    private static LevelDescriptionGrid2D<T> Chain<T>(Func<int, T> id, int count = 10, bool halls = true)
    {
        var level = new LevelDescriptionGrid2D<T> { RoomTemplateRepeatModeDefault = RoomTemplateRepeatMode.AllowRepeat };
        var room = new RoomTemplateGrid2D(PolygonGrid2D.GetSquare(5), new SimpleDoorModeGrid2D(1, 0), "cell");
        var doorMode = new ManualDoorModeGrid2D(new List<DoorGrid2D>
        {
            new(new(0, 0), new(0, 1)), new(new(2, 0), new(2, 1))
        });
        var hall = new RoomTemplateGrid2D(PolygonGrid2D.GetRectangle(2, 1), doorMode, "hall",
            allowedTransformations: [TransformationGrid2D.Identity, TransformationGrid2D.Rotate90]);

        for (var i = 0; i < count; ++i)
        {
            level.AddRoom(id(i), new RoomDescriptionGrid2D(false, [room]));
            if (i == 0)
                continue;
            if (halls)
            {
                level.AddRoom(id(100 + i), new RoomDescriptionGrid2D(true, [hall]));
                level.AddConnection(id(i - 1), id(100 + i));
                level.AddConnection(id(100 + i), id(i));
            }
            else
                level.AddConnection(id(i - 1), id(i));
        }
        return level;
    }

    private static string Signature<T>(LayoutGrid2D<T> layout) =>
        string.Join(";", layout.Rooms.Select(r =>
            $"{r.Room}/{r.Position}/{r.RoomTemplate.Name}/{r.Transformation}/" +
            string.Join(",", r.Doors.Select(d => $"{d.ToRoom}:{d.DoorLine}"))));

    private static GraphBasedGeneratorGrid2D<int> Generator(int seed = 71, GraphBasedGeneratorConfiguration<int> settings = null)
    {
        var generator = new GraphBasedGeneratorGrid2D<int>(Chain(i => i), settings);
        generator.InjectRandomGenerator(new Random(seed));
        return generator;
    }

    private static GenerationStep<LayoutGrid2D<T>> Drain<T>(GraphBasedGeneratorGrid2DBase<LayoutGrid2D<T>> g, int budget)
    {
        var count = 0;
        while (true)
        {
            var previous = g.IterationsCount;
            var step = g.Step(budget, 0);
            Assert.That(step.Iterations - previous, Is.InRange(0, budget));
            Assert.That(step.Iterations, Is.EqualTo(g.IterationsCount));
            Assert.That(step.ElapsedMilliseconds, Is.EqualTo(g.TimeTotal));
            if (step.Done)
            {
                Assert.That(step.Status, Is.EqualTo(GenerationStatus.Success));
                Assert.That(g.IsGenerating, Is.False);
                return step;
            }
            Assert.That(step.Layout, Is.Null);
            Assert.That(step.Status, Is.EqualTo(GenerationStatus.Running));
            Assert.That(++count, Is.LessThan(12000));
        }
    }

    [TestCase(1)]
    [TestCase(3)]
    [TestCase(64)]
    public void SlicedRunsMatchSynchronousDoorChoicesAndIterationCounts(int budget)
    {
        var direct = Generator();
        var stepped = Generator();
        for (var i = 0; i < 10; ++i)
        {
            var expected = direct.GenerateLayout();
            Assert.That(stepped.BeginGeneration());
            var result = Drain(stepped, budget);
            Assert.That(Signature(result.Layout), Is.EqualTo(Signature(expected)));
            Assert.That(result.Iterations, Is.EqualTo(direct.IterationsCount));
            Assert.That(stepped.Step().Status, Is.EqualTo(GenerationStatus.Idle));
        }
    }

    [Test]
    public void RepeatedGenerationWithValueObjectRoomIds()
    {
        var level = Chain(i => new Room(i, "room " + i));
        var generator = new GraphBasedGeneratorGrid2D<Room>(level, new() { EarlyStopIfIterationsExceeded = 12000 });
        generator.InjectRandomGenerator(new Random(0));
        for (var run = 0; run < 100; ++run)
        {
            Assert.That(generator.BeginGeneration());
            var rooms = Drain(generator, 7).Layout.Rooms;
            Assert.That(rooms.Select(x => x.Room).Distinct().Count(), Is.EqualTo(19));
            Assert.That(rooms.Count(x => x.IsCorridor), Is.EqualTo(9));
            Assert.That(rooms.Sum(x => x.Doors.Count), Is.EqualTo(36));
            Assert.That(rooms.All(x => x.Doors.All(d => d.FromRoom == x.Room)));
        }
    }

    [Test]
    public void InvalidBudgetsAndReentryDoNotConsumeTheSearch()
    {
        var g = Generator();
        Assert.That(g.Step().Status, Is.EqualTo(GenerationStatus.Idle));
        Assert.That(g.BeginGeneration());
        Assert.That(g.BeginGeneration(), Is.False);
        Assert.Throws<InvalidOperationException>(() => g.GenerateLayout());
        Assert.Throws<InvalidOperationException>(() => g.InjectRandomGenerator(new Random(0)));
        Assert.Throws<InvalidOperationException>(() => g.SetCancellationToken(null));
        foreach (var result in new[] { g.Step(-1), g.Step(0), g.Step(10, -1) })
        {
            Assert.That(result.Status, Is.EqualTo(GenerationStatus.InvalidBudget));
            Assert.That(result.Done, Is.False);
            Assert.That(result.Iterations, Is.Zero);
        }
        Assert.That(Signature(Drain(g, 1).Layout), Is.EqualTo(Signature(Generator().GenerateLayout())));
    }

    [Test]
    public void CancelIsIdempotentAndCanBeConsumedOrSuperseded()
    {
        var g = Generator();
        g.BeginGeneration();
        var first = g.Step(1, 0);
        Assert.That(first.Status, Is.EqualTo(GenerationStatus.Running));
        g.CancelGeneration();
        g.CancelGeneration();
        Assert.That(g.IsGenerating, Is.False);
        var cancelled = g.Step();
        Assert.That(cancelled.Status, Is.EqualTo(GenerationStatus.Cancelled));
        Assert.That(cancelled.Iterations, Is.EqualTo(first.Iterations));
        Assert.That(g.Step().Status, Is.EqualTo(GenerationStatus.Idle));
        g.BeginGeneration();
        g.CancelGeneration();
        g.InjectRandomGenerator(new Random(71));
        Assert.That(Signature(g.GenerateLayout()), Is.EqualTo(Signature(Generator().GenerateLayout())));
    }

    [Test]
    public void ExternalCancellationAndObserverExceptionsDoNotLeakIntoTheNextRun()
    {
        var g = Generator();
        using var source = new CancellationTokenSource();
        g.SetCancellationToken(source.Token);
        g.BeginGeneration();
        source.Cancel();
        Assert.That(g.Step().Status, Is.EqualTo(GenerationStatus.Cancelled));
        Assert.That(g.IterationsCount, Is.Zero);
        g.OnPerturbed += Fault;
        Assert.Throws<ApplicationException>(() => g.GenerateLayout());
        Assert.That(g.IsGenerating, Is.False);
        g.OnPerturbed -= Fault;
        g.OnPerturbed += Cancel;
        g.BeginGeneration();
        Assert.That(g.Step(64, 0).Status, Is.EqualTo(GenerationStatus.Cancelled));
        Assert.That(g.IterationsCount, Is.EqualTo(1));
        g.OnPerturbed -= Cancel;
        g.InjectRandomGenerator(new Random(71));
        Assert.That(Signature(g.GenerateLayout()), Is.EqualTo(Signature(Generator().GenerateLayout())));

        void Fault(LayoutGrid2D<int> _) => throw new ApplicationException("observer");
        void Cancel(LayoutGrid2D<int> _)
        {
            Assert.Throws<InvalidOperationException>(() => g.Step());
            g.CancelGeneration();
        }
    }

    [Test]
    public void TimeBetweenStepsIsExcludedAndLimitsAreReportedSeparately()
    {
        var g = Generator(settings: new() { EarlyStopIfTimeExceeded = TimeSpan.FromMilliseconds(200) });
        Assert.Throws<InvalidOperationException>(() => g.SetCancellationToken(CancellationToken.None));
        g.BeginGeneration();
        var step = g.Step(1, 0);
        Thread.Sleep(220);
        Assert.That(g.TimeTotal, Is.EqualTo(step.ElapsedMilliseconds));
        Drain(g, 2);
        var time = Generator(settings: new() { EarlyStopIfTimeExceeded = TimeSpan.Zero });
        time.BeginGeneration();
        Assert.That(time.Step().Status, Is.EqualTo(GenerationStatus.TimeLimit));
        Assert.That(time.IterationsCount, Is.Zero);
        var iterations = Generator(settings: new() { EarlyStopIfIterationsExceeded = 1 });
        iterations.BeginGeneration();
        Assert.That(iterations.Step(1, 0).Status, Is.EqualTo(GenerationStatus.Running));
        Assert.That(iterations.Step(1, 0).Status, Is.EqualTo(GenerationStatus.IterationLimit));
        Assert.That(iterations.IterationsCount, Is.EqualTo(2));
    }

    [Test]
    public void RecursiveSearchYieldsInsideEachCluster()
    {
        var level = Chain(i => i, 4, false);
        level.Clusters = [[0, 1], [2, 3]];
        var g = new RecursiveGraphBasedGeneratorGrid2D<int>(level, new() { EarlyStopIfIterationsExceeded = 100 });
        g.InjectRandomGenerator(new Random(1));
        g.BeginGeneration();
        Assert.That(g.Step(1, 0).Iterations, Is.EqualTo(1));
        Assert.That(g.Step(1, 0).Iterations, Is.EqualTo(1), "Inner work does not increment the outer cluster count");
        g.CancelGeneration();
        g.InjectRandomGenerator(new Random(1));
        g.BeginGeneration();
        var result = Drain(g, 1);
        Assert.That(result.Layout.Rooms.Count, Is.EqualTo(4));
        g.InjectRandomGenerator(new Random(1));
        Assert.That(Signature(g.GenerateLayout()), Is.EqualTo(Signature(result.Layout)));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ObservingAndEditingSnapshotsDoesNotChangeTheSearchOrReturnedDoors(bool cycle)
    {
        GraphBasedGeneratorGrid2D<int> Create()
        {
            if (!cycle)
                return Generator();
            var level = Chain(i => i, 4, false);
            level.AddConnection(3, 0);
            var g = new GraphBasedGeneratorGrid2D<int>(level, new() { EarlyStopIfIterationsExceeded = 12000 });
            g.InjectRandomGenerator(new Random(71));
            return g;
        }
        var reference = Create();
        var watched = Create();
        var partial = 0;
        var perturbed = 0;
        var completed = new List<string>();
        watched.OnPerturbed += frame => { ++perturbed; frame.Rooms.Clear(); };
        watched.OnPartialValid += frame => { ++partial; frame.Rooms.Clear(); };
        watched.OnValid += frame =>
        {
            completed.Add(Signature(frame));
            frame.Rooms[0].Doors.Clear();
            frame.Rooms.Clear();
        };

        for (var i = 0; i < 3; i++)
        {
            var expected = reference.GenerateLayout();
            Assert.That(watched.BeginGeneration());
            var result = Drain(watched, 1);
            Assert.That(completed, Has.Count.EqualTo(i + 1));
            Assert.That(completed[i], Is.EqualTo(Signature(expected)));
            Assert.That(Signature(result.Layout), Is.EqualTo(Signature(expected)));
            Assert.That(result.Iterations, Is.EqualTo(reference.IterationsCount));
        }
        if (cycle)
            Assert.That(partial, Is.Positive);
        Assert.That(perturbed, Is.Positive);
    }

    [Test]
    public void IncompatibleDoorsAreRejectedBeforeAnnealing()
    {
        var level = new LevelDescriptionGrid2D<int>();
        var west = new RoomTemplateGrid2D(PolygonGrid2D.GetSquare(4),
            new ManualDoorModeGrid2D([new DoorGrid2D(new(0, 1), new(0, 2))]));
        level.AddRoom(10, new RoomDescriptionGrid2D(false, [west]));
        level.AddRoom(5, new RoomDescriptionGrid2D(false, [west]));
        level.AddConnection(5, 10);
        var g = new GraphBasedGeneratorGrid2D<int>(level, new() { EarlyStopIfIterationsExceeded = 2 });
        for (var run = 0; run < 2; ++run)
        {
            Assert.That(g.BeginGeneration());
            var result = g.Step(1, 0);
            Assert.That(result.Status, Is.EqualTo(GenerationStatus.NoSolution));
            Assert.That(result.Iterations, Is.Zero);
            Assert.That(result.Layout, Is.Null);
            Assert.That(g.IsGenerating, Is.False);
        }
    }

    [TestCase(0, 0)]
    [TestCase(9, 0)]
    public void FixedRoomsMustNotOverlapAndMustShareLegalDoors(int x, int y)
    {
        var level = Chain(i => i, 2, false);
        var room = level.GetRoomDescription(0).RoomTemplates[0];
        level.Constraints =
        [
            new() { Room = 0, RoomTemplate = room, Position = new(0, 0) },
            new() { Room = 1, RoomTemplate = room, Position = new(x, y) },
        ];
        var g = new GraphBasedGeneratorGrid2D<int>(level);
        g.BeginGeneration();
        Assert.That(g.Step(1, 0).Status, Is.EqualTo(GenerationStatus.NoSolution));
    }

    [Test]
    public void InvalidChainsAreRejectedBeforeSearching()
    {
        var level = Chain(i => i, 2);
        Assert.Throws<InvalidOperationException>(() => new GraphBasedGeneratorGrid2D<int>(level,
            new() { Chains = [new([0, 101], 0, false), new([1], 1, false)] }));
        Assert.Throws<InvalidOperationException>(() => new GraphBasedGeneratorGrid2D<int>(level,
            new() { Chains = [new([0, 1], 0, false)] }));
        Assert.Throws<InvalidOperationException>(() => new GraphBasedGeneratorGrid2D<int>(level,
            new() { Chains = [new([0, 1, 101, 1], 0, false)] }));
    }

    [Test]
    public void DuplicateFixedOrUnrelatedTemplatesAreRejected()
    {
        var level = Chain(i => i, 2);
        var room = level.GetRoomDescription(0).RoomTemplates[0];
        var hall = level.GetRoomDescription(101).RoomTemplates[0];
        level.Constraints = [new() { Room = 0, RoomTemplate = hall }];
        Assert.Throws<InvalidOperationException>(() => new GraphBasedGeneratorGrid2D<int>(level));
        level.Constraints = [new() { Room = 0, RoomTemplate = room }, new() { Room = 0, RoomTemplate = room }];
        Assert.Throws<InvalidOperationException>(() => new GraphBasedGeneratorGrid2D<int>(level));
    }

    [Test]
    public void EdgeOrderAndEndpointsSurviveMapping()
    {
        var graph = new UndirectedAdjacencyListGraph<int>();
        foreach (var vertex in new[] { 0, 4, 8 })
            graph.AddVertex(vertex);
        graph.AddEdge(8, 4);
        graph.AddEdge(4, 0);
        graph.AddEdge(0, 8);
        Assert.That(graph.Edges.Select(x => (x.From, x.To)), Is.EqualTo(new[] { (8, 4), (4, 0), (0, 8) }));
        Assert.That(graph.HasEdge(4, 8));
    }

    [Test]
    public void LargeIntersectionsUse64BitArea()
    {
        var square = PolygonGrid2D.GetSquare(65536);
        var overlap = new PolygonOverlap();
        Assert.That(overlap.OverlapArea(square, default, square, default), Is.EqualTo(4294967296L));
    }

    [Test]
    public void InvalidInputCannotStartALayout()
    {
        var level = Chain(i => i, 2, false);
        Assert.Throws<ArgumentException>(() => level.AddConnection(0, 0));
        Assert.Throws<ArgumentException>(() => level.AddConnection(1, 0));
        Assert.That(level.GetGraph().Edges.Count(), Is.EqualTo(1));
        var graph = new UndirectedAdjacencyListGraph<int>();
        graph.AddVertex(1);
        Assert.Throws<ArgumentException>(() => graph.AddEdge(1, 1));
        Assert.That(graph.Edges, Is.Empty);

        level.MinimumRoomDistance = -1;
        Assert.Throws<ArgumentOutOfRangeException>(() => new GraphBasedGeneratorGrid2D<int>(level));
        level.MinimumRoomDistance = 0;
        level.RoomTemplateRepeatModeOverride = (RoomTemplateRepeatMode)77;
        Assert.Throws<ArgumentException>(() => new GraphBasedGeneratorGrid2D<int>(level));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimpleDoorModeGrid2D(-1, 0));
        Assert.Throws<ArgumentException>(() => new RoomDescriptionGrid2D(false, [null]));
        Assert.Throws<ArgumentException>(() => new RoomTemplateGrid2D(PolygonGrid2D.GetSquare(6),
            new SimpleDoorModeGrid2D(1, 0), allowedTransformations: []));
    }

    [Test]
    public void GeneratorRepeatOverrideTakesPrecedenceAndStrictFailureReleasesState()
    {
        var level = Chain(i => i, 2, false);
        var g = new GraphBasedGeneratorGrid2D<int>(level,
            new() { RepeatModeOverride = RoomTemplateRepeatMode.NoRepeat, ThrowIfRepeatModeNotSatisfied = true });
        Assert.Throws<InvalidOperationException>(() => g.GenerateLayout());
        Assert.That(g.IsGenerating, Is.False);
        Assert.That(g.Step().Status, Is.EqualTo(GenerationStatus.Idle));
        Assert.That(g.BeginGeneration());
        g.CancelGeneration();
        Assert.That(g.Step().Status, Is.EqualTo(GenerationStatus.Cancelled));
    }

    [Test]
    public void NonAdjacentRoomsMayBeRequiredToHaveAGap()
    {
        var level = Chain(i => i, 4, false);
        var template = level.GetRoomDescription(0).RoomTemplates[0];
        level.Constraints =
        [
            new() { Room = 0, RoomTemplate = template, Position = new(0, 0) },
            new() { Room = 1, RoomTemplate = template, Position = new(5, 0) },
            new() { Room = 2, RoomTemplate = template, Position = new(5, 5) },
            new() { Room = 3, RoomTemplate = template, Position = new(0, 5) },
        ];
        var allowed = new GraphBasedGeneratorGrid2D<int>(level);
        Assert.That(allowed.GenerateLayout().Rooms, Has.Count.EqualTo(4));
        var forbidden = new GraphBasedGeneratorGrid2D<int>(level, new() { RoomsCanTouch = false });
        forbidden.BeginGeneration();
        Assert.That(forbidden.Step(1, 0).Status, Is.EqualTo(GenerationStatus.NoSolution));
    }
}
