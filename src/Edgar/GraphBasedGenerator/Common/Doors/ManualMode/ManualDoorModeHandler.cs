using System;
using System.Collections.Generic;
using System.Linq;
using Edgar.Geometry;
using Edgar.GraphBasedGenerator.Common.Doors;
using Edgar.Legacy.GeneralAlgorithms.DataStructures.Common;

namespace Edgar.GraphBasedGenerator.Common.Doors.ManualMode
{
    public class ManualDoorModeHandler : IDoorHandler<DoorLine>
    {
        public List<DoorLine> GetDoorPositions(PolygonGrid2D polygon, IDoorMode<DoorLine, PolygonGrid2D> doorMode)
        {
            if (!(doorMode is ManualDoorMode manualDoorMode))
                throw new InvalidOperationException("Invalid door mode supplied");

            return manualDoorMode.GetDoors(polygon);
        }
    }
}
