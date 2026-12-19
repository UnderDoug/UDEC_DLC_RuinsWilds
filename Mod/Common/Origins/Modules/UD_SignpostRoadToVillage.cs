using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Genkit;

using HarmonyLib;

using HistoryKit;

using XRL.CharacterBuilds.Qud;
using XRL.CharacterCreation;
using XRL.Collections;
using XRL.Language;
using XRL.Rules;
using XRL.World;
using XRL.World.WorldBuilders;
using XRL.World.ZoneBuilders;

namespace XRL.Modules.Origins
{
    public class UD_SignpostRoadToVillage : OriginModule
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_StartWithEffect).Assembly);

        private Location2D _VillageLocation;
        public Location2D VillageLocation => _VillageLocation ??= GetRandomWildsModule()?.Info?.zoneLocation;

        private HistoricEntity _Village;
        public HistoricEntity Village => _Village ??= GetRandomWildsModule()?.Village;

        private Location2D _Start;
        public Location2D Start => _Start ??= GetStart();

        private RandomWilds GetRandomWildsModule()
            => Embark.GetOriginModules().FirstOrDefault(om => om is RandomWilds) as RandomWilds
            ;

        public Location2D GetStart()
            => GetRandomWildsModule()?.Start is Location2D start
            ? Location2D.Get((start.X * 3) + 1, (start.Y * 3) + 1)
            : null
            ;

        private bool IsWrongWay(Location2D Step, string Direction, Location2D Destination)
            => Direction == Directions.Reverse(Step.DirectionTo(Destination))
            ;

        private Location2D StepFrom(Location2D Step, ref string Direction, Location2D Destination)
        {
            string originalDirection = Direction;
            if (Stat.Random(1, 100) <= 20)
            {
                Direction = Directions.TurnCardinal(Direction, If.CoinFlip());
                if (IsWrongWay(Step, Direction, Destination))
                    Direction = Directions.Reverse(Direction);
            }
            else
            if (IsWrongWay(Step, Direction, Destination)
                && If.CoinFlip())
            {
                Direction = Directions.TurnCardinal(Direction, If.CoinFlip());
            }

            if (Step.FromDirection(Direction) is not Location2D nextStep
                || nextStep.X > 239
                || nextStep.Y > 74)
            {
                Direction = Directions.Reverse(Direction);
                return Step;
            }
            if (nextStep.Distance(Destination) >= 9)
            {
                using var altSteps = ScopeDisposedList<Location2D>.GetFromPool();
                altSteps.Add(Step.FromDirection(Directions.TurnCardinal(Direction, true)));
                altSteps.Add(Step.FromDirection(Directions.Reverse(Direction)));
                altSteps.Add(Step.FromDirection(Directions.TurnCardinal(Direction, false)));

                altSteps.ShuffleInPlace();
                altSteps.StableSortInPlace(Comparer<Location2D>.Create((x, y) => x.Distance(Destination).CompareTo(y.Distance(Destination))));

                nextStep = altSteps.First();
                Direction = Step.DirectionTo(nextStep);
            }

            return nextStep;
        }

        private ScopeDisposedList<Location2D> BuildRoadAsLoopErasedWalkToNetwork(
            Location2D Start,
            Location2D End
            )
        {
            var steps = ScopeDisposedList<Location2D>.GetFromPool();
            steps.Add(Start);
            var stepsByDistance = new Dictionary<Location2D, int> { { Start, 0 } };
            string direction = Directions.GetRandomCardinalDirection();
            int currentStep = 0;
            for (int i = 0; i < 20000; i++)
            {
                var step = StepFrom(steps[^1], ref direction, End);
                if (step == End)
                {
                    steps.Add(step);
                    return steps;
                }
                if (stepsByDistance.TryGetValue(step, out var distance))
                {
                    for (int j = steps.Count - 1; j > distance; j--)
                    {
                        stepsByDistance.Remove(steps[j]);
                        steps.RemoveAt(j);
                    }
                    currentStep = 0;
                }
                else
                {
                    stepsByDistance[step] = steps.Count;
                    steps.Add(step);
                }
                currentStep++;
            }
            return null;
        }

        private static void RequireRoadBuilderForSteps(
            ZoneManager ZoneManager,
            JoppaWorldBuilder Builder,
            string WorldID,
            Location2D Step,
            Location2D NextStep
            )
        {
            ZoneManager.AddZonePostBuilderIfNotAlreadyPresent(Builder.ZoneIDFromXY(WorldID, Step.X, Step.Y), nameof(RoadBuilder), 6001);
            ZoneManager.AddZonePostBuilderIfNotAlreadyPresent(Builder.ZoneIDFromXY(WorldID, NextStep.X, NextStep.Y), nameof(RoadBuilder), 6001);
        }

        public void LayRoad(
            JoppaWorldBuilder Builder,
            string WorldID,
            ScopeDisposedList<Location2D> path,
            uint RoadSize
            )
        {
            var roadSystem = Builder.RoadSystem;
            var zoneMan = The.ZoneManager;
            for (int i = 0; i < path.Count - 1; i++)
            {
                var step = path[i];
                var nextStep = path[i + 1];
                if (i == 0)
                {
                    zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadStartMouth));
                    zoneMan.AddZonePostBuilderIfNotAlreadyPresent(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadBuilder), 6001);

                    roadSystem[step.X, step.Y] |= roadSystem[step.X, step.Y] == 0
                        ? JoppaWorldBuilder.ROAD_START
                        : JoppaWorldBuilder.ROAD_CROSSROAD
                        ;

                    roadSystem[step.X, step.Y] |= RoadSize;
                }
                if (i == path.Count - 2)
                {
                    zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadStartMouth));
                    zoneMan.AddZonePostBuilderIfNotAlreadyPresent(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadBuilder), 6001);

                    roadSystem[nextStep.X, nextStep.Y] |= roadSystem[nextStep.X, nextStep.Y] == 0
                        ? JoppaWorldBuilder.ROAD_START
                        : JoppaWorldBuilder.ROAD_CROSSROAD
                        ;

                    roadSystem[nextStep.X, nextStep.Y] |= RoadSize;
                }
                else
                {
                    if (roadSystem[nextStep.X, nextStep.Y] != 0)
                        roadSystem[nextStep.X, nextStep.Y] |= JoppaWorldBuilder.ROAD_CROSSROAD;

                    roadSystem[nextStep.X, nextStep.Y] |= RoadSize;
                }
                switch (step.DirectionTo(nextStep))
                {
                    case "N":
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadNorthMouth));
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadSouthMouth));
                        RequireRoadBuilderForSteps(The.ZoneManager, Builder, WorldID, step, nextStep);
                        roadSystem[step.X, step.Y] |= JoppaWorldBuilder.ROAD_NORTH;
                        roadSystem[nextStep.X, nextStep.Y] |= JoppaWorldBuilder.ROAD_SOUTH;
                        break;
                    case "S":
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadSouthMouth));
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadNorthMouth));
                        RequireRoadBuilderForSteps(The.ZoneManager, Builder, WorldID, step, nextStep);
                        roadSystem[step.X, step.Y] |= JoppaWorldBuilder.ROAD_SOUTH;
                        roadSystem[nextStep.X, nextStep.Y] |= JoppaWorldBuilder.ROAD_NORTH;
                        break;
                    case "E":
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadEastMouth));
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadWestMouth));
                        RequireRoadBuilderForSteps(The.ZoneManager, Builder, WorldID, step, nextStep);
                        roadSystem[step.X, step.Y] |= JoppaWorldBuilder.ROAD_EAST;
                        roadSystem[nextStep.X, nextStep.Y] |= JoppaWorldBuilder.ROAD_WEST;
                        break;
                    case "W":
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadWestMouth));
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadEastMouth));
                        RequireRoadBuilderForSteps(The.ZoneManager, Builder, WorldID, step, nextStep);
                        roadSystem[step.X, step.Y] |= JoppaWorldBuilder.ROAD_WEST;
                        roadSystem[nextStep.X, nextStep.Y] |= JoppaWorldBuilder.ROAD_EAST;
                        break;
                }
            }
        }

        public override bool HandleActiveEvent(EmbarkEvent E)
        {
            if (E.EventID == QudGameBootModule.BOOTEVENT_AFTERBOOTPLAYEROBJECT
                && E.Element is GameObject player)
            {
            }
            return base.HandleActiveEvent(E);
        }

        public override void RegisterActive(IEventRegistrar Registrar)
        {
            base.RegisterActive(Registrar);
            Registrar.Register(AfterGenerateVillageEvent.ID, EventOrder.EXTREMELY_LATE);
        }

        public override bool HandleEvent(AfterGenerateVillageEvent E)
        {
            if (Village != E.Village)
                return base.HandleEvent(E);

            string thisMethod = $"{nameof(UD_SignpostRoadToVillage)}.{nameof(HandleEvent)}({nameof(AfterGenerateVillageEvent)})";
            if (Start == null)
            {
                ThisMod.Error($"{thisMethod}: no {nameof(Start)} location.");
                return base.HandleEvent(E);
            }

            if (VillageLocation == null)
            {
                ThisMod.Error($"{thisMethod}: no {nameof(VillageLocation)}.");
                return base.HandleEvent(E);
            }

            if (E.Builder is not JoppaWorldBuilder joppaWorldBuilder)
            {
                ThisMod.Error($"{thisMethod}: {nameof(E)}.{nameof(E.Builder)} was not {nameof(AfterGenerateVillageEvent)}.");
                return base.HandleEvent(E);
            }

            UnityEngine.Debug.Log($"{nameof(UD_SignpostBuilder)}: {nameof(Start)} [{Start}], {nameof(Village)} [{VillageLocation}]");
            using var path = BuildRoadAsLoopErasedWalkToNetwork(Start, VillageLocation);

            string worldID = joppaWorldBuilder?.WorldZone?.ZoneID ?? "JoppaWorld";
            LayRoad(joppaWorldBuilder, worldID, path, JoppaWorldBuilder.ROAD_SIZE_2);

            for (int i = 0; i < path.Count - 1; i++)
            {
                var step = path[i];
                var directionToFollow = path[i].DirectionTo(path[i + 1]);
                var zoneID = joppaWorldBuilder.ZoneIDFromXY(worldID, step.X, step.Y);

                if (i == 0
                    || joppaWorldBuilder.RoadSystem[step.X, step.Y].HasBit(JoppaWorldBuilder.ROAD_CROSSROAD)
                    || If.Chance("45"))
                {
                    var zoneBuilder = ZoneBuilderBlueprint.Get(
                        Class: nameof(UD_SignpostBuilder),
                        Key1: nameof(UD_SignpostBuilder.Direction), Value1: directionToFollow,
                        Key2: nameof(Village), Value2: Village,
                        Key3: nameof(UD_SignpostBuilder.Distance), Value3: path.Count - i,
                        Key4: nameof(UD_SignpostBuilder.TotalDistance), Value4: path.Count);

                    The.ZoneManager.RequireBuilderCollection(zoneID).Add(zoneBuilder, 7000);
                }

                UnityEngine.Debug.Log($"{nameof(UD_SignpostBuilder)}: {zoneID} head {directionToFollow}");
            }

            return base.HandleEvent(E);
        }
    }
}
