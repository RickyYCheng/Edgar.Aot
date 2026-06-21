using System.Collections.Generic;
using Edgar.Generators.Common.ChainDecomposition;
using Edgar.Generators.Common.ChainDecomposition;
using Edgar.Generators.Common.LayoutEvolvers;

namespace Edgar.Generators.Common.GeneratorPlanners
{
    /// <summary>
    /// Represents types that can generate a complete level from an initial layout and a set of chains.
    /// </summary>
    public interface IGeneratorPlanner<TLayout, TNode>
    {
        TLayout Generate(TLayout initialLayout, List<Chain<TNode>> chains,
            ILayoutEvolver<TLayout, TNode> layoutEvolver);
    }
}