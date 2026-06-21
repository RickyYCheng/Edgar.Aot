using System;
using System.Collections.Generic;
using Edgar.Geometry;
using Edgar.GraphBasedGenerator.Common.Doors;

namespace Edgar.GraphBasedGenerator.Grid2D.Internal
{
    public class ConfigurationSpace
    {
        public List<OrthogonalLineGrid2D> Lines;

        public List<Tuple<OrthogonalLineGrid2D, DoorLine>> ReverseDoors;
    }
}
