using System;
using System.Collections.Generic;
using System.Linq;
using Edgar.Geometry;
using Edgar.GraphBasedGenerator.Common;
using Edgar.GraphBasedGenerator.Common.Configurations;
using Edgar.Graphs;
using Edgar.GraphBasedGenerator.Common.LayoutOperations;
using Edgar.GraphBasedGenerator.Common.Layouts;
using Edgar.Algorithms.Algorithms.Common;
using Edgar.Algorithms.DataStructures.Common;
using Edgar.Common.Interfaces;

namespace Edgar.GraphBasedGenerator.Grid2D.Internal
{
    /// <summary>
    /// Class responsible for returning available shapes for a node based on used repeat mode.
    /// </summary>
    /// <typeparam name="TRoom">The user-level room type (the layout's "outer" generic param).</typeparam>
    public class RoomShapesHandlerGrid2D<TRoom> :
        IRoomShapesHandler<ILayout<RoomNode<TRoom>, ConfigurationGrid2D<TRoom, EnergyData>>, RoomNode<TRoom>,
            RoomTemplateInstanceGrid2D>, IRandomInjectable
    {
        private readonly TwoWayDictionary<RoomTemplateInstanceGrid2D, IntAlias<PolygonGrid2D>> intAliasMapping;
        private readonly ILevelDescription<RoomNode<TRoom>> mapDescription;
        private readonly IGraph<RoomNode<TRoom>> graphWithoutCorridors;
        private readonly RoomTemplateRepeatMode? repeatModeOverride;
        private readonly RoomTemplateRepeatMode? repeatModeDefault;
        private RoomTemplateInfo[] roomTemplateInstanceInfo;
        private readonly Dictionary<RoomNode<TRoom>, List<WeightedShape>> shapesForNodes;
        private Random random;

        public RoomShapesHandlerGrid2D(
            TwoWayDictionary<RoomTemplateInstanceGrid2D, IntAlias<PolygonGrid2D>> intAliasMapping,
            ILevelDescription<RoomNode<TRoom>> mapDescription,
            Dictionary<RoomNode<TRoom>, List<WeightedShape>> shapesForNodes,
            RoomTemplateRepeatMode? repeatModeOverride = null, RoomTemplateRepeatMode? repeatModeDefault = null)
        {
            this.intAliasMapping = intAliasMapping;
            this.mapDescription = mapDescription;
            this.shapesForNodes = shapesForNodes;
            this.repeatModeDefault = repeatModeDefault;
            this.repeatModeOverride = repeatModeOverride;
            graphWithoutCorridors = mapDescription.GetGraphWithoutCorridors();

            Initialize();
        }

        private void Initialize()
        {
            roomTemplateInstanceInfo = new RoomTemplateInfo[intAliasMapping.Count];

            foreach (var roomTemplate in intAliasMapping.Keys.Select(x => x.RoomTemplate).Distinct())
            {
                var aliases = intAliasMapping
                    .Where(x => x.Key.RoomTemplate == roomTemplate)
                    .Select(x => x.Value)
                    .ToList();

                var roomTemplateInfo = new RoomTemplateInfo(aliases, roomTemplate);

                foreach (var intAlias in aliases)
                {
                    roomTemplateInstanceInfo[intAlias.Alias] = roomTemplateInfo;
                }
            }
        }

        public List<RoomTemplateInstanceGrid2D> GetPossibleShapesForNode(
            ILayout<RoomNode<TRoom>, ConfigurationGrid2D<TRoom, EnergyData>> layout, RoomNode<TRoom> node,
            bool tryToFixEmpty = false)
        {
            if (mapDescription.GetRoomDescription(node).IsCorridor)
            {
                return shapesForNodes[node].Select(x => intAliasMapping.GetByValue(x.Shape)).ToList();
            }

            var shapes = GetPossibleShapesForNode(layout, node, repeatModeOverride);

            if (shapes.Count == 0 && tryToFixEmpty)
            {
                if (repeatModeOverride == null || repeatModeOverride == RoomTemplateRepeatMode.NoRepeat)
                {
                    shapes = GetPossibleShapesForNode(layout, node, RoomTemplateRepeatMode.NoImmediate);
                }

                if (shapes.Count == 0 && repeatModeOverride != RoomTemplateRepeatMode.AllowRepeat)
                {
                    shapes = GetPossibleShapesForNode(layout, node, RoomTemplateRepeatMode.AllowRepeat);
                }
            }

            return shapes;
        }

        public RoomTemplateInstanceGrid2D GetRandomShapeWithoutConstraintsDoNotUse(RoomNode<TRoom> node)
        {
            return intAliasMapping.GetByValue(shapesForNodes[node].GetWeightedRandom(x => x.Weight, random).Shape);
        }

        public bool CanPerturbShapeDoNotUse(RoomNode<TRoom> node)
        {
            return shapesForNodes[node].Count > 2;
        }

        private List<RoomTemplateInstanceGrid2D> GetPossibleShapesForNode(
            ILayout<RoomNode<TRoom>, ConfigurationGrid2D<TRoom, EnergyData>> layout, RoomNode<TRoom> node,
            RoomTemplateRepeatMode? modeOverride)
        {
            var shapesForNode = new HashSet<IntAlias<PolygonGrid2D>>(shapesForNodes[node].Select(x => x.Shape));

            foreach (var configuration in layout.GetAllConfigurations())
            {
                if (configuration.Room.Equals(node))
                {
                    continue;
                }

                var polygon = intAliasMapping[configuration.RoomShape];
                var roomTemplateInfo = roomTemplateInstanceInfo[polygon.Alias];
                var repeatMode = modeOverride ?? roomTemplateInfo.RoomTemplate.RepeatMode ?? repeatModeDefault;

                if (repeatMode == RoomTemplateRepeatMode.NoRepeat ||
                    (repeatMode == RoomTemplateRepeatMode.NoImmediate &&
                     graphWithoutCorridors.HasEdge(node, configuration.Room)))
                {
                    foreach (var alias in roomTemplateInfo.Aliases)
                    {
                        shapesForNode.Remove(alias);
                    }
                }
            }

            return shapesForNode.Select(x => intAliasMapping.GetByValue(x)).ToList();
        }

        private class RoomTemplateInfo
        {
            public List<IntAlias<PolygonGrid2D>> Aliases { get; }

            public RoomTemplateGrid2D RoomTemplate { get; }

            public RoomTemplateInfo(List<IntAlias<PolygonGrid2D>> aliases, RoomTemplateGrid2D roomTemplate)
            {
                Aliases = aliases;
                RoomTemplate = roomTemplate;
            }
        }

        public void InjectRandomGenerator(Random random)
        {
            this.random = random;
        }
    }
}
