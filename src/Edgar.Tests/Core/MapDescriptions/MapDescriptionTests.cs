using System;
using System.Collections.Generic;
using System.Linq;
using Edgar.Geometry;
using Edgar.Generators.Common.Doors.SimpleMode;
using Edgar.Generators.Grid2D;
using NUnit.Framework;

namespace Edgar.Tests.Core.MapDescriptions
{
    [TestFixture]
    public class MapDescriptionTests
    {
        [Test]
        public void AddRoom_DuplicateRoom_Throws()
        {
            var mapDescription = new LevelDescriptionGrid2D<int>();
            var roomDescription = new RoomDescriptionGrid2D(isCorridor: false, roomTemplates: GetRoomTemplates());

            mapDescription.AddRoom(0, roomDescription);

            Assert.Throws<ArgumentException>(() => mapDescription.AddRoom(0, roomDescription));
        }

        [Test]
        public void AddRoom_DuplicatePassage_Throws()
        {
            var mapDescription = new LevelDescriptionGrid2D<int>();
            var roomDescription = new RoomDescriptionGrid2D(isCorridor: false, roomTemplates: GetRoomTemplates());

            mapDescription.AddRoom(0, roomDescription);
            mapDescription.AddRoom(1, roomDescription);

            mapDescription.AddConnection(0, 1);

            Assert.Throws<ArgumentException>(() => mapDescription.AddConnection(0, 1));
        }

        [Test]
        public void GetGraph_WhenTwoNeighboringCorridors_Throws()
        {
            var mapDescription = new LevelDescriptionGrid2D<int>();

            var basicRoomDescription = new RoomDescriptionGrid2D(isCorridor: false, roomTemplates: GetRoomTemplates());
            var corridorRoomDescription = new RoomDescriptionGrid2D(isCorridor: true, roomTemplates: GetRoomTemplates());

            mapDescription.AddRoom(0, basicRoomDescription);
            mapDescription.AddRoom(1, corridorRoomDescription);
            mapDescription.AddRoom(2, corridorRoomDescription);
            mapDescription.AddRoom(3, basicRoomDescription);

            mapDescription.AddConnection(0, 1);
            mapDescription.AddConnection(1, 2);
            mapDescription.AddConnection(2, 3);

            Assert.Throws<ArgumentException>(() => mapDescription.GetGraph());
            Assert.Throws<ArgumentException>(() => mapDescription.GetGraphWithoutCorridors());
        }

        [Test]
        public void GetGraph_WhenCorridorTooManyNeighbors_Throws()
        {
            var mapDescription = new LevelDescriptionGrid2D<int>();

            var basicRoomDescription = new RoomDescriptionGrid2D(isCorridor: false, roomTemplates: GetRoomTemplates());
            var corridorRoomDescription = new RoomDescriptionGrid2D(isCorridor: true, roomTemplates: GetRoomTemplates());

            mapDescription.AddRoom(0, corridorRoomDescription);
            mapDescription.AddRoom(1, basicRoomDescription);
            mapDescription.AddRoom(2, basicRoomDescription);
            mapDescription.AddRoom(3, basicRoomDescription);

            mapDescription.AddConnection(0, 1);
            mapDescription.AddConnection(0, 2);
            mapDescription.AddConnection(0, 3);

            Assert.Throws<ArgumentException>(() => mapDescription.GetGraph());
            Assert.Throws<ArgumentException>(() => mapDescription.GetGraphWithoutCorridors());
        }

        [Test]
        public void GetGraph_WhenOnlyBasicRooms_ReturnsGraph()
        {
            var mapDescription = new LevelDescriptionGrid2D<int>();
            var basicRoomDescription = new RoomDescriptionGrid2D(isCorridor: false, roomTemplates: GetRoomTemplates());

            mapDescription.AddRoom(0, basicRoomDescription);
            mapDescription.AddRoom(1, basicRoomDescription);
            mapDescription.AddRoom(2, basicRoomDescription);
            mapDescription.AddRoom(3, basicRoomDescription);

            mapDescription.AddConnection(0, 1);
            mapDescription.AddConnection(0, 2);
            mapDescription.AddConnection(0, 3);

            var graph = mapDescription.GetGraph();
            var stageOneGraph = mapDescription.GetGraphWithoutCorridors();

            Assert.That(graph.VerticesCount, Is.EqualTo(4));
            Assert.That(graph.Edges.Count(), Is.EqualTo(3));

            Assert.That(stageOneGraph.VerticesCount, Is.EqualTo(4));
            Assert.That(stageOneGraph.Edges.Count(), Is.EqualTo(3));
        }

        [Test]
        public void GetRoomDescription_ReturnsRoomDescription()
        {
            var mapDescription = new LevelDescriptionGrid2D<int>();

            var basicRoomDescription1 = new RoomDescriptionGrid2D(isCorridor: false, roomTemplates: GetRoomTemplates());
            var basicRoomDescription2 = new RoomDescriptionGrid2D(isCorridor: false, roomTemplates: GetRoomTemplates());

            mapDescription.AddRoom(0, basicRoomDescription1);
            mapDescription.AddRoom(1, basicRoomDescription2);

            Assert.That(mapDescription.GetRoomDescription(0), Is.SameAs(basicRoomDescription1));
            Assert.That(mapDescription.GetRoomDescription(1), Is.SameAs(basicRoomDescription2));
        }

        private static List<RoomTemplateGrid2D> GetRoomTemplates()
        {
            return new List<RoomTemplateGrid2D>()
            {
                new RoomTemplateGrid2D(PolygonGrid2D.GetSquare(10), new SimpleDoorModeGrid2D(1, 1)),
            };
        }
    }
}
