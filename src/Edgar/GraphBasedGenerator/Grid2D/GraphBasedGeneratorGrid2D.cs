using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Edgar.Geometry;
using Edgar.GraphBasedGenerator.Common;
using Edgar.GraphBasedGenerator.Common.Configurations;
using Edgar.GraphBasedGenerator.Common.Constraints.FixedConfigurationConstraint;
using Edgar.GraphBasedGenerator.Common.Doors;
using Edgar.GraphBasedGenerator.Common.GeneratorPlanners;
using Edgar.GraphBasedGenerator.Common.LayoutControllers;
using Edgar.GraphBasedGenerator.Common.LayoutEvolvers.SimulatedAnnealing;
using Edgar.GraphBasedGenerator.Common.LayoutGenerators;
using Edgar.GraphBasedGenerator.Grid2D.Internal;
using Edgar.Algorithms.Algorithms.Common;
using Edgar.Algorithms.Algorithms.Polygons;
using Edgar.Common.Interfaces;

using ConfigurationSpacesGenerator = Edgar.GraphBasedGenerator.Grid2D.Internal.ConfigurationSpacesGenerator;

namespace Edgar.GraphBasedGenerator.Grid2D
{
    /// <summary>
    /// Implements a graph-based layout generator that works on the 2D (integer) grid.
    /// </summary>
    public class GraphBasedGeneratorGrid2D<TRoom> : GraphBasedGeneratorGrid2DBase<LayoutGrid2D<TRoom>>
    {
        private readonly LevelDescriptionMapping<TRoom> levelDescriptionMapped;
        private readonly LevelDescriptionGrid2D<TRoom> levelDescription;
        private readonly GraphBasedGeneratorConfiguration<TRoom> configuration;

        private ChainBasedGenerator<Layout<TRoom, ConfigurationGrid2D<TRoom, EnergyData>>, LayoutGrid2D<TRoom>,
            RoomNode<TRoom>> generator;
        private GeneratorPlanner<Layout<TRoom, ConfigurationGrid2D<TRoom, EnergyData>>, RoomNode<TRoom>>
            generatorPlanner;
        private SimulatedAnnealingEvolver<Layout<TRoom, ConfigurationGrid2D<TRoom, EnergyData>>, RoomNode<TRoom>,
            ConfigurationGrid2D<TRoom, EnergyData>> layoutEvolver;
        private BasicLayoutConverterGrid2D<TRoom, ConfigurationGrid2D<TRoom, EnergyData>> layoutConverter;
        private LayoutController<Layout<TRoom, ConfigurationGrid2D<TRoom, EnergyData>>, RoomNode<TRoom>,
            ConfigurationGrid2D<TRoom, EnergyData>, RoomTemplateInstanceGrid2D> layoutOperations;
        private ConfigurationSpacesGrid2D<ConfigurationGrid2D<TRoom, EnergyData>, RoomNode<TRoom>>
            configurationSpaces;
        private RoomShapesHandlerGrid2D<RoomNode<TRoom>, ConfigurationGrid2D<TRoom, EnergyData>> roomShapesHandler;

        public GraphBasedGeneratorGrid2D(LevelDescriptionGrid2D<TRoom> levelDescription,
            GraphBasedGeneratorConfiguration<TRoom> configuration = null)
        {
            this.levelDescription = levelDescription;
            this.levelDescriptionMapped = new LevelDescriptionMapping<TRoom>(levelDescription);
            this.configuration = configuration ?? new GraphBasedGeneratorConfiguration<TRoom>();
            SetupGenerator();
        }

        public override long TimeTotal => generator.TimeTotal;

        public override int IterationsCount => generator.IterationsCount;

        public override void InjectRandomGenerator(Random random)
        {
            generator.InjectRandomGenerator(random);
        }

        protected override void DoSetCancellationToken(CancellationToken? cancellationToken)
        {
            generator.SetCancellationToken(cancellationToken);
        }

        protected override LayoutGrid2D<TRoom> DoGenerateLayout()
        {
            return generator.GenerateLayout();
        }

        private void SetupGenerator()
        {
            var roomToAliasMapping = levelDescriptionMapped.GetMapping();

            var configurationSpacesGenerator = new ConfigurationSpacesGenerator(
                new PolygonOverlap(),
                DoorHandler.DefaultHandler,
                new OrthogonalLineIntersection(),
                new GridPolygonUtils());

            var geometryData = LevelGeometryData<RoomNode<TRoom>>.CreateBackwardsCompatible(
                levelDescriptionMapped,
                configurationSpacesGenerator.GetRoomTemplateInstances
            );

            var fixedConfigurationConstraint =
                GetFixedConfigurationConstraint(levelDescription.Constraints, geometryData.RoomTemplateInstances);

            var chainDecomposition = GraphBasedGeneratorGrid2DUtils.GetChainDecomposition(levelDescriptionMapped,
                fixedConfigurationConstraint, configuration.ChainDecompositionConfiguration);

            if (levelDescription.GetGraph().VerticesCount == 0)
            {
                throw new InvalidOperationException(
                    "There must be at least a single room in a given level description.");
            }

            var chains = GraphBasedGeneratorUtils.GetChains(
                chainDecomposition,
                levelDescriptionMapped.GetGraph(),
                roomToAliasMapping,
                configuration.Chains
            );

            var chainsSet = chains.SelectMany(x => x.Nodes).ToHashSet();
            var roomsWithoutChain = levelDescriptionMapped
                .GetGraph()
                .Vertices
                .Where(x => !chainsSet.Contains(x))
                .ToList();
            var initialLayout =
                new Layout<TRoom, ConfigurationGrid2D<TRoom, EnergyData>>(levelDescriptionMapped.GetGraph());
            foreach (var room in roomsWithoutChain)
            {
                initialLayout.SetConfiguration(room, new ConfigurationGrid2D<TRoom, EnergyData>()
                {
                    Position = fixedConfigurationConstraint.GetFixedPosition(room),
                    RoomShape = fixedConfigurationConstraint.GetFixeShape(room),
                    Room = room,
                    EnergyData = new EnergyData(),
                });
            }

            generatorPlanner =
                new GeneratorPlanner<Layout<TRoom, ConfigurationGrid2D<TRoom, EnergyData>>, RoomNode<TRoom>>(
                    configuration.SimulatedAnnealingMaxBranching);

            var isGraphDirected = geometryData.RoomTemplateInstances
                .Values
                .SelectMany(x => x)
                .SelectMany(x => x.DoorLines)
                .Any(x => x.Type != DoorType.Undirected);

            var shapesForNodes =
                GraphBasedGeneratorGrid2DUtils.GetLegacyShapesForNodes(levelDescriptionMapped, geometryData);

            var averageRoomSize =
                GraphBasedGeneratorGrid2DUtils.GetLegacyAverageSize(levelDescriptionMapped, shapesForNodes);

            configurationSpaces =
                new ConfigurationSpacesGrid2D<ConfigurationGrid2D<TRoom, EnergyData>, RoomNode<TRoom>>(
                    levelDescriptionMapped, null, isGraphDirected);

            var roomShapeGeometry =
                new FastGridPolygonGeometry<ConfigurationGrid2D<TRoom, EnergyData>, RoomNode<TRoom>>();

            var constraintsEvaluator = GraphBasedGeneratorGrid2DUtils.GetConstraintsEvaluator(levelDescriptionMapped,
                roomShapeGeometry, configurationSpaces, averageRoomSize, levelDescription.MinimumRoomDistance,
                configuration.OptimizeCorridorConstraints);

            roomShapesHandler =
                new RoomShapesHandlerGrid2D<RoomNode<TRoom>, ConfigurationGrid2D<TRoom, EnergyData>>(
                    geometryData.RoomTemplateInstanceToPolygonMapping,
                    levelDescriptionMapped,
                    shapesForNodes,
                    levelDescription.RoomTemplateRepeatModeOverride,
                    levelDescription.RoomTemplateRepeatModeDefault
                );

            layoutOperations =
                new LayoutController<Layout<TRoom, ConfigurationGrid2D<TRoom, EnergyData>>, RoomNode<TRoom>,
                    ConfigurationGrid2D<TRoom, EnergyData>, RoomTemplateInstanceGrid2D>(averageRoomSize,
                    levelDescriptionMapped, constraintsEvaluator, roomShapesHandler,
                    configuration.ThrowIfRepeatModeNotSatisfied, configurationSpaces, roomShapeGeometry,
                    fixedConfigurationConstraint);

            layoutConverter =
                new BasicLayoutConverterGrid2D<TRoom,
                    ConfigurationGrid2D<TRoom, EnergyData>>(levelDescription, configurationSpaces,
                    geometryData.RoomTemplateInstanceToPolygonMapping);

            layoutEvolver =
                new Common.SimulatedAnnealingEvolver<Layout<TRoom, ConfigurationGrid2D<TRoom, EnergyData>>,
                    RoomNode<TRoom>,
                    ConfigurationGrid2D<TRoom, EnergyData>>(layoutOperations,
                    configuration.SimulatedAnnealingConfiguration, true);

            generator =
                new ChainBasedGenerator<Layout<TRoom, ConfigurationGrid2D<TRoom, EnergyData>>, LayoutGrid2D<TRoom>,
                    RoomNode<TRoom>>(initialLayout, generatorPlanner, chains, layoutEvolver, layoutConverter);

            generator.OnRandomInjected += InjectIntoComponents;
            generator.OnCancellationTokenInjected += PropagateCancellation;

            layoutEvolver.OnEvent += RaiseOnSimulatedAnnealingEvent;
            layoutEvolver.OnPerturbed += (sender, layout) => NotifyPerturbed();
            layoutEvolver.OnPerturbed +=
                (sender, layout) => RaiseOnPerturbed(layoutConverter.Convert(layout, false));
            layoutEvolver.OnValid += (sender, layout) => RaiseOnPartialValid(layoutConverter.Convert(layout, true));
            generatorPlanner.OnLayoutGenerated += layout => RaiseOnValid(layoutConverter.Convert(layout, true));
        }

        private void InjectIntoComponents(Random random)
        {
            ((IRandomInjectable) layoutOperations).InjectRandomGenerator(random);
            ((IRandomInjectable) layoutEvolver).InjectRandomGenerator(random);
            ((IRandomInjectable) layoutConverter).InjectRandomGenerator(random);
            ((IRandomInjectable) configurationSpaces).InjectRandomGenerator(random);
            ((IRandomInjectable) roomShapesHandler).InjectRandomGenerator(random);
        }

        private void PropagateCancellation(CancellationToken token)
        {
            ((ICancellable) generatorPlanner).SetCancellationToken(token);
            ((ICancellable) layoutEvolver).SetCancellationToken(token);
        }

        private FixedConfigurationConstraint<RoomTemplateInstanceGrid2D, Vector2Int, RoomNode<TRoom>>
            GetFixedConfigurationConstraint(List<FixedConfigurationConstraint<TRoom>> constraints,
                Dictionary<RoomTemplateGrid2D, List<RoomTemplateInstanceGrid2D>> roomTemplateInstancesMapping)
        {
            var fixedPositions = new Dictionary<RoomNode<TRoom>, Vector2Int>();
            var fixedShapes = new Dictionary<RoomNode<TRoom>, RoomTemplateInstanceGrid2D>();
            var mapping = levelDescriptionMapped.GetMapping();

            if (constraints != null)
            {
                foreach (var constraintData in constraints)
                {
                    if (!mapping.TryGetValue(constraintData.Room, out var roomNode))
                    {
                        throw new InvalidOperationException(
                            $"FixedConfigurationConstraint contained a room that is not present in the level description. The room was: {constraintData.Room}");
                    }

                    if (constraintData.RoomTemplate != null)
                    {
                        var roomTemplateInstance =
                            roomTemplateInstancesMapping[constraintData.RoomTemplate].Single(x =>
                                x.Transformations.Contains(constraintData.Transformation));

                        fixedShapes[roomNode] = roomTemplateInstance;

                        if (constraintData.Position.HasValue)
                        {
                            var transformedShape =
                                roomTemplateInstance.RoomTemplate.Outline.Transform(constraintData.Transformation);
                            var offset = roomTemplateInstance.RoomShape.BoundingRectangle.A -
                                         transformedShape.BoundingRectangle.A;
                            fixedPositions[roomNode] = constraintData.Position.Value - offset;
                        }
                    }
                    else
                    {
                        throw new InvalidOperationException("RoomTemplate must not be null");
                    }
                }
            }

            var constraint = new FixedConfigurationConstraint<RoomTemplateInstanceGrid2D, Vector2Int, RoomNode<TRoom>>(
                mapping.Count, fixedShapes, fixedPositions);

            var graph = levelDescriptionMapped.GetGraph();
            foreach (var room in graph.Vertices)
            {
                if (levelDescriptionMapped.GetRoomDescription(room).IsCorridor &&
                    (constraint.IsFixedPosition(room) || constraint.IsFixedShape(room)))
                {
                    var neighbors = graph.GetNeighbors(room);

                    if (neighbors.Any(x => !constraint.IsFixedPosition(x) || !constraint.IsFixedShape(x)))
                    {
                        throw new InvalidOperationException(
                            "When a corridor room has a fixed configuration, all the neighboring rooms must have both fixed positions and shapes.");
                    }
                }
            }

            return constraint;
        }

        protected override bool IsEarlyStoppingEnabled() =>
            configuration.EarlyStopIfIterationsExceeded.HasValue ||
            configuration.EarlyStopIfTimeExceeded.HasValue;

        protected override bool IsIterationsExceeded(int iterations) =>
            configuration.EarlyStopIfIterationsExceeded.HasValue &&
            iterations > configuration.EarlyStopIfIterationsExceeded;

        protected override bool IsTimeExceeded(int iterations, TimeSpan elapsed) =>
            configuration.EarlyStopIfTimeExceeded.HasValue &&
            iterations % 100 == 0 &&
            elapsed > configuration.EarlyStopIfTimeExceeded;
    }
}
