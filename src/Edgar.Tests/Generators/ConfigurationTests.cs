// SPDX-FileCopyrightText: 2026 RickyYCheng
// SPDX-License-Identifier: MIT

using Edgar.Generators.Common;
using Edgar.Generators.Common.ChainDecomposition;
using NUnit.Framework;

namespace Edgar.Tests.Generators;

public class ConfigurationTests
{
    [Test]
    public void ClonePreservesExplicitRepeatModeAndChainStrategy()
    {
        var original = new GraphBasedGeneratorConfiguration<int>
        {
            RepeatModeOverride = RoomTemplateRepeatMode.AllowRepeat,
            Chains = [new Chain<int>([1, 2, 3], 0, true)]
        };
        var copy = original.SmartClone();
        Assert.That(copy.RepeatModeOverride, Is.EqualTo(original.RepeatModeOverride));
        Assert.That(copy.Chains[0].IsFromFace, Is.True);
        copy.Chains[0].Nodes.Clear();
        Assert.That(original.Chains[0].Nodes, Is.EqualTo(new[] { 1, 2, 3 }));
    }
}
