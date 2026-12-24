using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Genkit;

using HarmonyLib;

using HistoryKit;

using XRL.Blueprints;
using XRL.CharacterBuilds.Qud;
using XRL.CharacterCreation;
using XRL.Collections;
using XRL.Language;
using XRL.Rules;
using XRL.World;
using XRL.World.WorldBuilders;
using XRL.World.ZoneBuilders;

using Strings = XRL.Language.Strings;

namespace XRL.Modules.Origins
{
    public class UD_RoadToVillage0 : OriginModule
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_StartWithEffect).Assembly);

        private Location2D _VillageLocation;
        public Location2D VillageLocation => _VillageLocation ??= GetRandomWildsModule()?.Info?.zoneLocation;

        private HistoricEntity _Village;
        public HistoricEntity Village => _Village ??= GetRandomWildsModule()?.Village;

        private Location2D _Start;
        public Location2D Start => _Start ??= GetStart();

        private JoppaWorldBuilder Builder;
        private ScopeDisposedList<Location2D> Path;
        private uint[,] RoadSystem => Builder?.RoadSystem;
        private string WorldID => Builder?.WorldZone?.ZoneID ?? "JoppaWorld";

        public int? MinimumLength;
        public bool GuaranteeFirstSignpost;
        public int? SignpostChance;
        public int? CrossroadSignpostChance;

        public int DefaultDescriptionPriority = 1000;

        private readonly StringMap<int> _Description = new()
        {
            { "There is a road between your starting zone and the nearby village.", 1000 }
        };

        protected string Description
        {
            set
            {
                _Description.Clear();
                if (value.IsNullOrEmpty())
                    return;

                if (value.Split('\n') is string[] entries)
                {
                    foreach (var entry in entries)
                    {
                        if (entry.Split(";;") is string[] parts
                            && parts.Length == 2
                            && parts[0] is string line
                            && int.TryParse(parts[1], out int priority))
                            _Description[line] = priority;
                        else
                            _Description[entry] = DefaultDescriptionPriority;
                    }
                }
                else
                {
                    if (value.Split(";;") is string[] parts
                            && parts.Length == 2
                            && parts[0] is string line
                            && int.TryParse(parts[1], out int priority))
                        _Description[line] = priority;
                    else
                        _Description[value] = DefaultDescriptionPriority;
                }
                return;
            }
        }

        private RandomWilds GetRandomWildsModule()
            => Embark.GetOriginModules().FirstOrDefault(om => om is RandomWilds) as RandomWilds
            ;

        public Location2D GetStart()
            => GetRandomWildsModule()?.Start is Location2D start
            ? Location2D.Get((start.X * 3) + 1, (start.Y * 3) + 1)
            : null
            ;

        private static bool IsWrongWay(Location2D Step, string Direction, Location2D Destination)
            => Direction == Directions.Reverse(Step.DirectionTo(Destination))
            ;

        private static Location2D StepFrom(Location2D Step, ref string Direction, Location2D Destination)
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

        public static string GetStartingDirection(
            Location2D Start,
            Location2D End,
            string Direction = null
            )
        {
            Direction ??= Directions.GetRandomCardinalDirection();
            if (Math.Abs(Start.Distance(End)) <= 9
                && Direction == Start.DirectionTo(End))
                Direction = Directions.CardinalDirectionList.Where(d => d != Direction).GetRandomElement();

            return Direction;
        }

        private static ScopeDisposedList<Location2D> BuildRoadAsLoopErasedWalkToNetwork(
            Location2D Start,
            Location2D End,
            int? MinRoadLength = null
            )
        {
            var steps = ScopeDisposedList<Location2D>.GetFromPool();
            steps.Add(Start);
            var distanceByStep = new Dictionary<Location2D, int> { { Start, 0 } };
            string direction = GetStartingDirection(Start, End);

            int currentStep = 0;
            for (int i = 0; i < 20000; i++)
            {
                var step = StepFrom(steps[^1], ref direction, End);
                if (step == End)
                {
                    steps.Add(step);
                    if (MinRoadLength is int minRoadLength
                        && steps.Count - 1 >= minRoadLength) // last item in list is destination, not a "step".
                        return steps;

                    distanceByStep.Clear();
                    steps.Clear();
                    step = Start;
                    steps.Add(Start);
                    distanceByStep.Add(step, 0);
                    currentStep = 0;

                    direction = GetStartingDirection(Start, End, direction);

                    continue;
                }
                if (distanceByStep.TryGetValue(step, out var distance))
                {
                    for (int j = steps.Count - 1; j > distance; j--)
                    {
                        distanceByStep.Remove(steps[j]);
                        steps.RemoveAt(j);
                    }
                    currentStep = distance;
                }
                else
                {
                    distanceByStep[step] = currentStep;
                    steps.Add(step);
                }
                currentStep++;
            }
            return MinRoadLength != null
                ? BuildRoadAsLoopErasedWalkToNetwork(Start, End, null)
                : null
                ;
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

        public void LayRoad(uint RoadSize)
        {
            var zoneMan = The.ZoneManager;
            for (int i = 0; i < Path.Count - 1; i++)
            {
                var step = Path[i];
                var nextStep = Path[i + 1];
                if (i == 0)
                {
                    zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadStartMouth));
                    zoneMan.AddZonePostBuilderIfNotAlreadyPresent(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadBuilder), 6001);

                    RoadSystem[step.X, step.Y] |= RoadSystem[step.X, step.Y] == 0
                        ? JoppaWorldBuilder.ROAD_START
                        : JoppaWorldBuilder.ROAD_CROSSROAD
                        ;

                    RoadSystem[step.X, step.Y] |= RoadSize;
                }
                if (i == Path.Count - 2)
                {
                    zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadStartMouth));
                    zoneMan.AddZonePostBuilderIfNotAlreadyPresent(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadBuilder), 6001);

                    RoadSystem[nextStep.X, nextStep.Y] |= RoadSystem[nextStep.X, nextStep.Y] == 0
                        ? JoppaWorldBuilder.ROAD_START
                        : JoppaWorldBuilder.ROAD_CROSSROAD
                        ;

                    RoadSystem[nextStep.X, nextStep.Y] |= RoadSize;
                }
                else
                {
                    if (RoadSystem[nextStep.X, nextStep.Y] != 0)
                        RoadSystem[nextStep.X, nextStep.Y] |= JoppaWorldBuilder.ROAD_CROSSROAD;

                    RoadSystem[nextStep.X, nextStep.Y] |= RoadSize;
                }
                switch (step.DirectionTo(nextStep))
                {
                    case "N":
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadNorthMouth));
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadSouthMouth));
                        RequireRoadBuilderForSteps(The.ZoneManager, Builder, WorldID, step, nextStep);
                        RoadSystem[step.X, step.Y] |= JoppaWorldBuilder.ROAD_NORTH;
                        RoadSystem[nextStep.X, nextStep.Y] |= JoppaWorldBuilder.ROAD_SOUTH;
                        break;
                    case "S":
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadSouthMouth));
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadNorthMouth));
                        RequireRoadBuilderForSteps(The.ZoneManager, Builder, WorldID, step, nextStep);
                        RoadSystem[step.X, step.Y] |= JoppaWorldBuilder.ROAD_SOUTH;
                        RoadSystem[nextStep.X, nextStep.Y] |= JoppaWorldBuilder.ROAD_NORTH;
                        break;
                    case "E":
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadEastMouth));
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadWestMouth));
                        RequireRoadBuilderForSteps(The.ZoneManager, Builder, WorldID, step, nextStep);
                        RoadSystem[step.X, step.Y] |= JoppaWorldBuilder.ROAD_EAST;
                        RoadSystem[nextStep.X, nextStep.Y] |= JoppaWorldBuilder.ROAD_WEST;
                        break;
                    case "W":
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, step.X, step.Y), nameof(RoadWestMouth));
                        zoneMan.AddZoneMidBuilder(Builder.ZoneIDFromXY(WorldID, nextStep.X, nextStep.Y), nameof(RoadEastMouth));
                        RequireRoadBuilderForSteps(The.ZoneManager, Builder, WorldID, step, nextStep);
                        RoadSystem[step.X, step.Y] |= JoppaWorldBuilder.ROAD_WEST;
                        RoadSystem[nextStep.X, nextStep.Y] |= JoppaWorldBuilder.ROAD_EAST;
                        break;
                }
            }
        }

        public bool IsCrossRoad(Location2D Step)
            => (Builder?.RoadSystem[Step.X, Step.Y])
                ?.HasBit(JoppaWorldBuilder.ROAD_CROSSROAD) is true
            ;

        public static bool ShouldPutSignpost(
            int Step,
            bool GuaranteeFirstSignpost,
            bool IsCrossRoad,
            int? CrossroadSignpostChance,
            int? SignpostChance
            )
        {
            if (GuaranteeFirstSignpost
                && Step == 0)
                return true;

            if (IsCrossRoad
                && CrossroadSignpostChance is int crossroadSignpostChance)
                return If.Chance(crossroadSignpostChance);

            if (SignpostChance is int signpostChance)
                return If.Chance(signpostChance);

            return false;
        }

        public override bool ModifyDescription(Rack<SortedLine> Description)
        {
            if (!_Description.IsNullOrEmpty()
                && Origin.Modules.Any(m => typeof(RandomWilds).IsAssignableFrom(m.Class)))
            {
                foreach ((var line, var priority) in _Description)
                {
                    var rB = Strings._T($"{nameof(UD_RoadToVillage0)} Origin {line}", line)
                        .AddArgument(
                            Alias: nameof(GuaranteeFirstSignpost).InitLower(),
                            Argument: GuaranteeFirstSignpost);

                    if (MinimumLength.HasValue)
                        rB.AddArgument(
                            Alias: nameof(MinimumLength).InitLower(),
                            Argument: MinimumLength.GetValueOrDefault());

                    if (SignpostChance.HasValue)
                        rB.AddArgument(
                            Alias: nameof(SignpostChance).InitLower(),
                            Argument: SignpostChance.GetValueOrDefault());

                    if (CrossroadSignpostChance.HasValue)
                        rB.AddArgument(
                            Alias: nameof(CrossroadSignpostChance).InitLower(),
                            Argument: CrossroadSignpostChance.GetValueOrDefault());

                    Description.Add(new SortedLine(rB.ToString(), priority));
                }
            }
            return base.ModifyDescription(Description);
        }

        public override bool HandleActiveEvent(EmbarkEvent E)
        {
            if (E.EventID == QudGameBootModule.BOOTEVENT_AFTERBOOTPLAYEROBJECT
                && E.Element is GameObject player)
            {
            }
            if (E.EventID == QudGameBootModule.BOOTEVENT_BOOTSTARTINGLOCATION
                && Builder != null)
            {
                LayRoad(JoppaWorldBuilder.ROAD_SIZE_2);

                if (Path == null)
                {
                    ThisMod.Warn($"{nameof(UD_RoadToVillage0)}.{nameof(HandleActiveEvent)}({nameof(EmbarkEvent)}) - {nameof(Path)} was null");
                    return base.HandleActiveEvent(E);
                }
                int totalSteps = Path.Count - 1;
                string stepsString = Path != null
                    ? "=number.things:step:steps="
                            .StartReplace()
                            .AddArgument("number", totalSteps)
                            .ToString()
                    : "null"
                    ;
                MetricsManager.LogModInfo(ThisMod, $"{nameof(UD_SignpostBuilder)}, Path: {stepsString}");
                int paddingAmount = Path.Count.ToString().Length;
                for (int i = 0; i < Path.Count; i++)
                {
                    var step = Path[i];
                    bool isCrossRoad = IsCrossRoad(step);
                    var zoneID = Builder.ZoneIDFromXY(WorldID, step.X, step.Y);
                    bool gotBuilder = false;
                    string infix = " finish ";
                    bool isFinal = i >= Path.Count - 1;
                    if (!isFinal)
                    {
                        var directionToFollow = Path[i].DirectionTo(Path[i + 1]);
                        if (ShouldPutSignpost(i, GuaranteeFirstSignpost, isCrossRoad, CrossroadSignpostChance, SignpostChance))
                        {
                            var zoneBuilder = ZoneBuilderBlueprint.Get(
                                Class: nameof(UD_SignpostBuilder),
                                Key1: nameof(UD_SignpostBuilder.Direction), Value1: directionToFollow,
                                Key2: nameof(Village), Value2: Village,
                                Key3: nameof(UD_SignpostBuilder.Distance), Value3: Path.Count - 1 - i,
                                Key4: nameof(UD_SignpostBuilder.TotalDistance), Value4: totalSteps,
                                Key5: nameof(UD_SignpostBuilder.IsCrossRoad), Value5: isCrossRoad);

                            The.ZoneManager.RequireBuilderCollection(zoneID).Add(zoneBuilder, 7000);
                            gotBuilder = true;
                        }
                        infix = $" head {directionToFollow} ";
                    }
                    string builderString = gotBuilder ? "[P]" : "[-]";
                    if (isFinal)
                        builderString = "[V]";

                    string crossroad = isCrossRoad ? "[X]" : null;
                    Log($"[{i.ToString().PadLeft(paddingAmount, ' ')}] {zoneID}{infix}{builderString}{crossroad}", 1);
                }
                Builder = null;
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

            string thisMethod = $"{nameof(UD_RoadToVillage0)}.{nameof(HandleEvent)}({nameof(AfterGenerateVillageEvent)})";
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

            Builder = joppaWorldBuilder;
            Path = BuildRoadAsLoopErasedWalkToNetwork(Start, VillageLocation, MinimumLength);

            return base.HandleEvent(E);
        }

        private static bool DoLogging = true;
        private static void Log(string Message, int Indent = 0)
        {
            if (!DoLogging)
                return;

            string indent = "";
            for (int i = 0; i < Indent * 2; i++)
                indent += " ";
            UnityEngine.Debug.Log($"{indent}{Message}"); ;
        }
    }
}
