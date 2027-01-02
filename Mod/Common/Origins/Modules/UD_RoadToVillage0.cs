using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Genkit;

using HarmonyLib;

using HistoryKit;

using UDEC_DLC_RuinsWilds.Mod;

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

using UDEC_DLC_RuinsWilds.Mod.Origins.Modules.Helpers;

namespace XRL.Modules.Origins
{
    public class UD_RoadToVillage0 : OriginModule
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_RoadToVillage0).Assembly);

        public Location3D VillageLocation;

        private HistoricEntity _Village;
        public HistoricEntity Village => _Village ??= GetRandomWildsModule()?.Village ?? GetRandomSubterraneanWildsModule()?.Village;

        private Location3D _Start;
        public Location3D Start => _Start ??= GetStart();

        private JoppaWorldBuilder Builder;
        private ScopeDisposedList<Location3D> Path;
        private uint[,] RoadSystem => Builder?.RoadSystem;
        private string WorldID => Builder?.WorldZone?.ZoneID ?? "JoppaWorld";

        public bool Restrict2D = true;
        public int? MinimumLength;
        public int? MaximumLength;
        public bool GuaranteeFirstSignpost;
        public int? SignpostChance;
        public int? CrossroadSignpostChance;

        public int MinPathZ = 10;

        public static int DefaultDescriptionPriority = 1000;

        public StringMap<int> Description = new()
        {
            { "There is a road between your starting zone and the nearby village.", DefaultDescriptionPriority }
        };

        public int MaxPathingStepAttemps = 20000;

        private RandomWilds GetRandomWildsModule()
            => Embark.GetOriginModules().FirstOrDefault(om => om is RandomWilds) as RandomWilds
            ;

        private UD_RandomSubterraneanWilds GetRandomSubterraneanWildsModule()
            => Embark.GetOriginModules().FirstOrDefault(om => om is UD_RandomSubterraneanWilds) as UD_RandomSubterraneanWilds
            ;

        public Location3D GetStart()
        {
            if (GetRandomWildsModule() is not RandomWilds randomWilds)
                return null;

            if (randomWilds is not UD_RandomSubterraneanWilds randomSubterraneanWilds)
                return Location3D.Get(randomWilds.Start.ToWorldLocation());

            return randomSubterraneanWilds.Start.ToWorldLocation();
        }

        public static string GetStartingDirection(
            Location3D Start,
            Location3D End,
            bool Restrict2D = true,
            string Direction = null
            )
        {
            Direction ??= Location3D.GetRandomDirection(Restrict2D: Restrict2D);
            if (Math.Abs(Start.Distance(End)) <= 9
                && Direction == Start.DirectionTo(End))
                Direction = Location3D.GetRandomDirection(Exclude: Direction, Restrict2D: Restrict2D);

            return Direction;
        }

        private static ScopeDisposedList<Location3D> BuildRoadAsLoopErasedWalkToNetwork(
            Location3D Start,
            Location3D End,
            bool Restrict2D,
            int MinPathZ,
            int MaxPathingStepAttemps,
            int? MinRoadLength = null,
            int? MaxRoadLength = null
            )
        {
            var steps = ScopeDisposedList<Location3D>.GetFromPool();
            steps.Add(Start);
            var distanceByStep = new Dictionary<Location3D, int> { { Start, 0 } };
            string direction = GetStartingDirection(Start, End, Restrict2D);

            bool restrained = MinRoadLength.HasValue;
            MetricsManager.LogModInfo(ThisMod, $"{nameof(BuildRoadAsLoopErasedWalkToNetwork)}, {nameof(restrained)}: {restrained}, {nameof(Start)}: [{Start}], {nameof(End)}: [{End}], distance: {Start.Distance(End)}, {nameof(Restrict2D)}: {Restrict2D}");

            int currentStep = 0;
            Location3D step = null;
            Log($"Generating Path...", Indent: 1);
            for (int i = 0; i < MaxPathingStepAttemps; i++)
            {
                var originalDir = direction;
                step = steps[^1].StepFrom(ref direction, End, Restrict2D, Math.Max(10, MinPathZ));
                Log($"[{i,5}:{(restrained ? "r" : "u")}] current: [{steps[^1]}], direction: {originalDir}, next: [{step}], fromEnd: {Math.Round(step.Distance(End), 2):0.00}, steps: {currentStep}", Indent: 2);
                if (step == End)
                {
                    steps.Add(step);
                    if (MinRoadLength is int minRoadLength
                        && steps.Count - 1 >= minRoadLength) // last item in list is destination, not a "step".
                    {
                        Log($"Finished with {steps.Count()} {nameof(steps)}", Indent: 1);
                        return steps;
                    }
                    Log($"Too short at {steps.Count()} {nameof(steps)}, want {MinRoadLength}", Indent: 1);
                    StartOver();
                    continue;
                }
                if (distanceByStep.TryGetValue(step, out var distance))
                {
                    Log($"loop detected between step {currentStep} back to step {distance}!", Indent: 1);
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
                if (MaxRoadLength.HasValue
                    && steps.Count > MaxRoadLength)
                {
                    Log($"Too long at {steps.Count()} {nameof(steps)}, want {MaxRoadLength}", Indent: 1);
                    StartOver();
                    continue;
                }
                currentStep++;
            }
            return MinRoadLength != null
                ? BuildRoadAsLoopErasedWalkToNetwork(Start, End, Restrict2D, MinPathZ, MaxPathingStepAttemps, null, null)
                : null
                ;

            void StartOver()
            {
                distanceByStep.Clear();
                steps.Clear();
                step = Start;
                steps.Add(Start);
                distanceByStep.Add(step, 0);
                currentStep = 0;
                direction = GetStartingDirection(Start, End, Restrict2D);
            }
        }

        private static void RequireRoadBuilderForSteps(
            ZoneManager ZoneManager,
            JoppaWorldBuilder Builder,
            string WorldID,
            Location3D Step,
            Location3D NextStep
            )
        {
            ZoneManager.AddZonePostBuilderIfNotAlreadyPresent(
                ZoneID: Step.ZoneID(Builder, WorldID),
                Builder: Step.Z == 10 ? nameof(RoadBuilder) : nameof(UD_CaveRoadBuilder),
                priority: 6001);
            ZoneManager.AddZonePostBuilderIfNotAlreadyPresent(
                ZoneID: NextStep.ZoneID(Builder, WorldID),
                Builder: NextStep.Z == 10 ? nameof(RoadBuilder) : nameof(UD_CaveRoadBuilder),
                priority: 6001);
        }

        public void LayRoad(uint RoadSize)
        {
            var zoneMan = The.ZoneManager;
            if (Path == null)
            {
                ThisMod.Error($"{nameof(UD_RoadToVillage0)} failed to {nameof(LayRoad)}; {nameof(Path)} is null");
                return;
            }
            for (int i = 0; i < Path.Count - 1; i++)
            {
                var step = Path[i];
                var nextStep = Path[i + 1];
                if (i == 0)
                {
                    zoneMan.AddZoneMidBuilder(
                        ZoneID: step.ZoneID(Builder, WorldID),
                        Builder: step.Z == 10 ? nameof(RoadStartMouth) : nameof(UD_CaveStartMouth));
                    zoneMan.AddZonePostBuilderIfNotAlreadyPresent(
                        ZoneID: step.ZoneID(Builder, WorldID),
                        Builder: nameof(RoadBuilder),
                        priority: 6001);

                    if (step.Z == 10)
                    {
                        RoadSystem[step.X, step.Y] |= RoadSystem[step.X, step.Y] == 0
                        ? JoppaWorldBuilder.ROAD_START
                        : JoppaWorldBuilder.ROAD_CROSSROAD
                        ;

                        RoadSystem[step.X, step.Y] |= RoadSize;
                    }
                }
                if (i == Path.Count - 2)
                {
                    zoneMan.AddZoneMidBuilder(
                        ZoneID: nextStep.ZoneID(Builder, WorldID),
                        Builder: nextStep.Z == 10 ? nameof(RoadStartMouth) : nameof(UD_CaveStartMouth));
                    zoneMan.AddZonePostBuilderIfNotAlreadyPresent(
                        ZoneID: nextStep.ZoneID(Builder, WorldID),
                        Builder: nameof(RoadBuilder),
                        priority: 6001);
                    
                    if (nextStep.Z == 10)
                    {
                        RoadSystem[nextStep.X, nextStep.Y] |= RoadSystem[nextStep.X, nextStep.Y] == 0
                            ? JoppaWorldBuilder.ROAD_START
                            : JoppaWorldBuilder.ROAD_CROSSROAD
                            ;

                        RoadSystem[nextStep.X, nextStep.Y] |= RoadSize;
                    }
                }
                else
                {
                    if (nextStep.Z == 10)
                    {
                        if (RoadSystem[nextStep.X, nextStep.Y] != 0)
                            RoadSystem[nextStep.X, nextStep.Y] |= JoppaWorldBuilder.ROAD_CROSSROAD;

                        RoadSystem[nextStep.X, nextStep.Y] |= RoadSize;
                    }
                }
                string stepDirection = step.DirectionTo(nextStep);
                using var stepBuilders = ScopeDisposedList<string>.GetFromPool();
                using var nextStepBuilders = ScopeDisposedList<string>.GetFromPool();
                uint stepRoad = 0u;
                uint nextStepRoad = 0u;
                switch (stepDirection)
                {
                    case "N":
                        stepBuilders.Add(step.Z == 10 || true ? nameof(RoadNorthMouth) : nameof(CaveNorthMouth));
                        nextStepBuilders.Add(nextStep.Z == 10 || true ? nameof(RoadSouthMouth) : nameof(CaveSouthMouth));
                        stepRoad = JoppaWorldBuilder.ROAD_NORTH;
                        nextStepRoad = JoppaWorldBuilder.ROAD_SOUTH;
                        break;
                    case "S":
                        stepBuilders.Add(step.Z == 10 || true ? nameof(RoadSouthMouth) : nameof(CaveSouthMouth));
                        nextStepBuilders.Add(nextStep.Z == 10 || true ? nameof(RoadNorthMouth) : nameof(CaveNorthMouth));
                        stepRoad = JoppaWorldBuilder.ROAD_SOUTH;
                        nextStepRoad = JoppaWorldBuilder.ROAD_NORTH;
                        break;
                    case "E":
                        stepBuilders.Add(step.Z == 10 || true ? nameof(RoadEastMouth) : nameof(CaveEastMouth));
                        nextStepBuilders.Add(nextStep.Z == 10 || true ? nameof(RoadWestMouth) : nameof(CaveWestMouth));
                        stepRoad = JoppaWorldBuilder.ROAD_EAST;
                        nextStepRoad = JoppaWorldBuilder.ROAD_WEST;
                        break;
                    case "W":
                        stepBuilders.Add(step.Z == 10 || true ? nameof(RoadWestMouth) : nameof(CaveWestMouth));
                        nextStepBuilders.Add(nextStep.Z == 10 || true ? nameof(RoadEastMouth) : nameof(CaveEastMouth));
                        stepRoad = JoppaWorldBuilder.ROAD_WEST;
                        nextStepRoad = JoppaWorldBuilder.ROAD_EAST;
                        break;
                    case "U":
                        stepBuilders.Add(nameof(UD_CaveAscendingMouth));
                        stepBuilders.Add(nameof(StairsUp));
                        stepBuilders.Add(nameof(StairConnector));
                        nextStepBuilders.Add(nameof(UD_CaveDescendingMouth));
                        nextStepBuilders.Add(nameof(StairsDown));
                        nextStepBuilders.Add(nameof(StairConnector));
                        break;
                    case "D":
                        stepBuilders.Add(nameof(UD_CaveDescendingMouth));
                        stepBuilders.Add(nameof(StairsDown));
                        stepBuilders.Add(nameof(StairConnector));
                        nextStepBuilders.Add(nameof(UD_CaveAscendingMouth));
                        nextStepBuilders.Add(nameof(StairsUp));
                        nextStepBuilders.Add(nameof(StairConnector));
                        break;
                }
                if (!stepBuilders.IsNullOrEmpty()
                    && !nextStepBuilders.IsNullOrEmpty())
                {
                    foreach (var stepBuilder in stepBuilders)
                        zoneMan.AddZoneMidBuilder(step.ZoneID(Builder, WorldID), stepBuilder);
                    foreach (var nextStepBuilder in nextStepBuilders)
                        zoneMan.AddZoneMidBuilder(nextStep.ZoneID(Builder, WorldID), nextStepBuilder);
                    RequireRoadBuilderForSteps(The.ZoneManager, Builder, WorldID, step, nextStep);
                    if (stepRoad > 0u
                        && nextStepRoad > 0u)
                    {
                        RoadSystem[step.X, step.Y] |= stepRoad;
                        RoadSystem[nextStep.X, nextStep.Y] |= nextStepRoad;
                    }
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
            if (!this.Description.IsNullOrEmpty()
                && Origin.Modules.Any(m => typeof(RandomWilds).IsAssignableFrom(m.Class)))
            {
                foreach ((var line, var priority) in this.Description.IteratorSafe())
                {
                    var rB = Strings._T($"{nameof(UD_RoadToVillage0)} Origin {line}", line)
                        .AddArgument(
                            Alias: nameof(GuaranteeFirstSignpost).InitLower(),
                            Argument: GuaranteeFirstSignpost);

                    if (MinimumLength.HasValue)
                        rB.AddArgument(
                            Alias: nameof(MinimumLength).InitLower(),
                            Argument: MinimumLength.GetValueOrDefault());

                    if (MaximumLength.HasValue)
                        rB.AddArgument(
                            Alias: nameof(MaximumLength).InitLower(),
                            Argument: MaximumLength.GetValueOrDefault());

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
                    var zoneID = step.ZoneID(Builder, WorldID);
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

            /*if (VillageLocation == null)
            {
                ThisMod.Error($"{thisMethod}: no {nameof(VillageLocation)}.");
                return base.HandleEvent(E);
            }*/

            if (E.Builder is not JoppaWorldBuilder joppaWorldBuilder)
            {
                ThisMod.Error($"{thisMethod}: {nameof(E)}.{nameof(E.Builder)} was not {nameof(AfterGenerateVillageEvent)}.");
                return base.HandleEvent(E);
            }

            VillageLocation = Location3D.GetFromZoneID(E.Info?.targetZone);
            Builder = joppaWorldBuilder;

            UnityEngine.Debug.Log($"{nameof(UD_SignpostBuilder)}: {nameof(Start)} [{Start}], {nameof(Village)} [{VillageLocation}]");

            if (VillageLocation == null)
                ThisMod.Warn($"Failed to determine {nameof(VillageLocation)}.");
            else
                Path = BuildRoadAsLoopErasedWalkToNetwork(
                    Start: Start,
                    End: VillageLocation,
                    Restrict2D: Restrict2D,
                    MinPathZ: MinPathZ,
                    MaxPathingStepAttemps: MaxPathingStepAttemps,
                    MinRoadLength: MinimumLength,
                    MaxRoadLength: MaximumLength);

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
