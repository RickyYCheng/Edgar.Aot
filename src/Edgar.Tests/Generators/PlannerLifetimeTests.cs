// SPDX-FileCopyrightText: 2026 RickyYCheng
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Threading;
using Edgar.Common.Interfaces;
using Edgar.Generators.Common.ChainDecomposition;
using Edgar.Generators.Common.GeneratorPlanners;
using Edgar.Generators.Common.LayoutEvolvers;
using NUnit.Framework;

namespace Edgar.Tests.Generators;

[TestFixture]
public class PlannerLifetimeTests
{
    private sealed class Layout : ISmartCloneable<Layout>
    {
        public Layout SmartClone() => new();
    }

    // Force a restart after every second chain. An exhausted iterator must be
    // disposed before the planner can make another attempt at the root.
    private sealed class Backtracking : ILayoutEvolver<Layout, int>
    {
        public event EventHandler<Layout> OnPerturbed;
        public event EventHandler<Layout> OnValid;

        public int Live;
        public int Peak;
        public int Attempts;

        public IEnumerable<Layout> Evolve(Layout initialLayout, Chain<int> chain, int count)
        {
            Peak = Math.Max(Peak, ++Live);
            try
            {
                if (chain.Number == 1)
                    Attempts++;
                OnPerturbed?.Invoke(this, initialLayout);
                if (chain.Number == 0 || Attempts == 10000)
                {
                    OnValid?.Invoke(this, initialLayout);
                    yield return initialLayout;
                }
            }
            finally
            {
                --Live;
            }
        }
    }

    [TestCase("success")]
    [TestCase("cancel")]
    [TestCase("fault")]
    public void OnlyCurrentDepthIsRetainedAcrossRestarts(string exit)
    {
        var planner = new GeneratorPlanner<Layout, int>();
        using var source = new CancellationTokenSource();
        planner.SetCancellationToken(source.Token);
        var evolver = new Backtracking();
        var chains = new List<Chain<int>> { new([0], 0, false), new([1], 1, false) };
        evolver.OnPerturbed += (_, _) =>
        {
            if (evolver.Attempts != 9000)
                return;
            if (exit == "fault")
                throw new ApplicationException("failed to extend a leaf");
            if (exit == "cancel")
                source.Cancel();
        };

        if (exit == "fault")
            Assert.Throws<ApplicationException>(() => planner.Generate(new Layout(), chains, evolver));
        else
            Assert.That(planner.Generate(new Layout(), chains, evolver) != null, Is.EqualTo(exit == "success"));

        Assert.That(evolver.Peak, Is.EqualTo(2));
        Assert.That(evolver.Live, Is.Zero);
        Assert.That(evolver.Attempts, Is.EqualTo(exit == "success" ? 10000 : 9000));
    }
}
