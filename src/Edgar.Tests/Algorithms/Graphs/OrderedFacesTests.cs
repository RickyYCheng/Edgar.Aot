// SPDX-FileCopyrightText: 2026 RickyYCheng
// SPDX-License-Identifier: MIT

using System;
using System.Linq;
using Edgar.Algorithms.Algorithms.Graphs;
using Edgar.Generators.Common.ChainDecomposition;
using Edgar.Graphs;
using NUnit.Framework;

namespace Edgar.Tests.Algorithms.Graphs;

[TestFixture]
public class OrderedFacesTests
{
    [TestCase(false, "5,4,7,8/3,6/1,0/2")]
    [TestCase(true, "0,3,4,1/5,2/6,7/8")]
    public void GridChainOrderIsSharedWithTheOtherKernels(bool reverse, string expected)
    {
        (int, int)[] pairs = reverse
            ? [(8,7), (7,6), (8,5), (7,4), (6,3), (4,5), (3,4), (2,5), (1,4), (0,3), (1,2), (0,1)]
            : [(0,1), (1,2), (0,3), (1,4), (2,5), (3,4), (4,5), (3,6), (4,7), (5,8), (6,7), (7,8)];
        var graph = new UndirectedAdjacencyListGraph<int>();
        for (var i = 0; i < 9; ++i)
            graph.AddVertex(i);
        foreach (var (a, b) in pairs)
            graph.AddEdge(a, b);

        var chains = new BreadthFirstChainDecomposition<int>(new ChainDecompositionConfiguration()).GetChains(graph);
        Assert.That(string.Join("/", chains.Select(x => string.Join(",", x.Nodes))), Is.EqualTo(expected));
    }

    [Test]
    public void EmbeddingAgreesWithBoyerMyrvoldAndEulerOnConnectedGraphs()
    {
        var utils = new GraphUtils();
        var random = new Random(37);
        for (var sample = 0; sample < 640; ++sample)
        {
            var graph = new UndirectedAdjacencyListGraph<int>();
            var n = random.Next(3, 13);
            for (var i = 0; i < n; ++i)
            {
                graph.AddVertex(i);
                if (i > 0)
                    graph.AddEdge(i, random.Next(i));
            }
            var extra = random.Next(2 * n);
            for (var i = 0; i < extra; ++i)
            {
                var a = random.Next(n);
                var b = random.Next(n);
                if (a != b && !graph.HasEdge(a, b))
                    graph.AddEdge(a, b);
            }
            if (utils.IsPlanar(graph))
            {
                var faces = utils.GetPlanarFaces(graph);
                Assert.That(faces, Has.Count.EqualTo(2 - n + graph.Edges.Count()), $"Graph {sample}");
                Assert.That(faces.SelectMany(x => x).Distinct().Count(), Is.EqualTo(n));
                Assert.That(faces[^1].Count, Is.EqualTo(faces.Max(face => face.Count)));
            }
            else
                Assert.Throws<InvalidOperationException>(() => utils.GetPlanarFaces(graph), $"Graph {sample}");
        }
    }

    [Test]
    public void BridgeSearchDoesNotRecurseOnLongPaths()
    {
        var graph = new UndirectedAdjacencyListGraph<int>();
        graph.AddVertex(0);
        for (var i = 1; i <= 20000; ++i)
        {
            graph.AddVertex(i);
            graph.AddEdge(i - 1, i);
        }
        Assert.That(GraphAlgorithms.FindBridges(graph), Has.Count.EqualTo(20000));
    }
}
