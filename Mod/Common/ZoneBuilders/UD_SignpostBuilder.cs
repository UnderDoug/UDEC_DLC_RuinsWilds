using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using Genkit;

using HistoryKit;

using XRL.Collections;
using XRL.Language;
using XRL.Rules;
using XRL.World.Parts;

namespace XRL.World.ZoneBuilders
{
    public class UD_SignpostBuilder
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_SignpostBuilder).Assembly);

        private static readonly Dictionary<string, Location2D> FocalPointByDirection = new()
        {
            { "N", Location2D.Get(39, 3) },
            { "E", Location2D.Get(76, 12) },
            { "S", Location2D.Get(39, 21) },
            { "W", Location2D.Get(3, 12) },
            { ".", Location2D.Get(39, 12) },
        };

        public string Direction;
        public HistoricEntity Village;
        public int Distance;
        public int TotalDistance;
        public bool IsCrossRoad;

        public UD_SignpostBuilder()
            : base()
        { }

        public UD_SignpostBuilder(
            string Direction,
            HistoricEntity Village,
            int Distance,
            int TotalDistance,
            bool IsCrossRoad
            )
            : this()
        {
            this.Direction = Direction;
            this.Village = Village;
            this.Distance = Distance;
            this.TotalDistance = TotalDistance;
            this.IsCrossRoad = IsCrossRoad;
        }

        public static bool IsOuterCell(
            Cell C,
            Predicate<Cell> Basis
            )
            => C != null
            && C.GetAdjacentCells().Where(c => Basis.Invoke(c)).Count() < 8;

        public static bool IsInnerCell(
            Cell C,
            Predicate<Cell> Basis,
            bool Strict = true
            )
        {
            if (C == null)
                return false;

            var adjacentCells = C.GetAdjacentCells();
            if (adjacentCells.All(c => Basis.Invoke(c)))
                return true;

            if (Strict)
                return false;

            int notCount = 0;
            foreach (var adjacentCell in adjacentCells)
            {
                if (!Basis.Invoke(adjacentCell))
                    continue;

                if (notCount++ > 1
                    || adjacentCell.GetDirectionFrom(C.Location).Length > 1)
                    return false;
            }
            return true;
        }

        private static bool IsRoad(Cell C)
            => (C?.HasObject("DirtRoad") is true)
            || (C?.HasObject("Bridge") is true)
            ;

        private static bool IsNotRoad(Cell C)
            => !IsRoad(C)
            ;

        private static bool IsCellOutterRoad(Cell C)
            => IsRoad(C)
            && IsOuterCell(C, c => IsRoad(c))
            ;

        public void AddCellToBag(
            Dictionary<Cell, int> Bag,
            Cell Cell,
            Cell FocalPoint
            )
        {
            if (!Bag.Keys.Contains(Cell))
                Bag[Cell] = 0;

            int distance = Math.Abs(Cell.DistanceTo(FocalPoint));
            int weight = Math.Max(1, (int)Math.Ceiling(Math.Round(Math.Pow(distance + 1, -0.5) * 1000.0, 2)));
            Log($"{nameof(Cell)}: {Cell.Location}, {nameof(distance)}: {distance}, {nameof(weight)}: {weight}", Indent: 3);
            Bag[Cell] = Math.Max(Bag[Cell], weight);
        }

        public bool BuildZone(Zone Z)
        {
            Log($"{nameof(UD_SignpostBuilder)}: {Z.ZoneID} head {Direction}, {nameof(Distance)}: {Distance}");
            using var roadEdges = ScopeDisposedList<Cell>.GetFromPoolFilledWith(Z.GetCells(IsCellOutterRoad));

            Log($"{nameof(roadEdges)}: {roadEdges.Count}", Indent: 1);
            var ballBag = new Dictionary<Cell, int>();
            var focalPoint = FocalPointByDirection.GetValue(IsCrossRoad || true ? "." : Direction, Location2D.Get(39, 12));
            var focalPointCell = Z.GetCell(focalPoint);
            Log($"{nameof(focalPoint)}: {focalPoint}", Indent: 1);
            Log($"cells:", Indent: 1);
            foreach (var cell in roadEdges)
            {
                Log($"{nameof(cell)}: {cell.Location}", Indent: 2);
                foreach (var adjacentCell in cell.GetAdjacentCells().Where(c => !IsRoad(c) && !c.HasOpenLiquidVolume()))
                {
                    adjacentCell.RemoveObjects(go => go.IsHostileTowards(The.Player) && !go.IsImportant());

                    if (cell.GetDirectionFrom(adjacentCell.Location).Length != 1
                        || !adjacentCell.IsEmpty())
                    {
                        Log($"{nameof(adjacentCell)}: {adjacentCell.Location}, not cardinal", Indent: 3);
                        continue;
                    }

                    AddCellToBag(ballBag, adjacentCell, focalPointCell);
                }
            }

            if (ballBag.IsNullOrEmpty())
            {
                Log($"{nameof(ballBag)} empty, filling from reachable; cells:", Indent: 2);
                foreach (var cell in Z.GetCells(c => c.IsReachable()))
                    AddCellToBag(ballBag, cell, focalPointCell);
            }

            if (ballBag.IsNullOrEmpty())
            {
                Log($"{nameof(ballBag)} empty, filling from entire zone; cells:", Indent: 2);
                foreach (var cell in Z.GetCells(c => c.IsEmpty()))
                    AddCellToBag(ballBag, cell, focalPointCell);
            }

            GameObject signPost = null;
            while (!ballBag.IsNullOrEmpty()
                && ballBag.GetRandomElement() is Cell signPostCell)
            {
                ballBag.Remove(signPostCell);

                int dilapidatedChance = (int)(100.0 * (Distance / (TotalDistance + 1.0)));
                string dilapidated = null;

                bool isDilapidated = Distance == TotalDistance
                    || dilapidatedChance.ChanceIn(100);

                if (isDilapidated)
                    dilapidated = " Dilapidated";

                if (Distance == 1)
                    dilapidated = null;

                UnityEngine.Debug.Log($"{nameof(signPostCell)}: {Distance}/{TotalDistance}@[{signPostCell.Location}], {nameof(dilapidatedChance)}: {dilapidatedChance}, {nameof(dilapidated)}: {dilapidated ?? "null"}"/*, Indent: 1*/);

                string signPostBlueprint = $"UDEC NearbyVillageSign {Direction}{dilapidated}";
                signPost = GameObjectFactory.Factory.HasBlueprint(signPostBlueprint)
                    ? GameObject.Create(signPostBlueprint)
                    : null
                    ;

                signPostCell
                    ?.GetAdjacentCells()
                    ?.GetRandomElement(IsNotRoad)
                    ?.AddObject(signPost);

                if (signPost == null
                    || !GameObject.Validate(ref signPost))
                {
                    if (DoMarking)
                    {
                        if (signPostCell.AddObject("RandomFlower") is GameObject marker)
                        {
                            marker.Render.RenderLayer = 11;
                            marker.Render.SetBackgroundColor('r');
                        }
                    }
                    continue;
                }

                if (DoMarking)
                {
                    if (signPostCell.AddObject("RandomFlower") is GameObject marker)
                    {
                        marker.Render.RenderLayer = 11;
                        marker.Render.SetBackgroundColor('g');
                    }
                }
                if (signPost.CurrentCell != signPostCell)
                {
                    signPost.DirectMoveTo(signPostCell, Forced: true, IgnoreCombat: true, IgnoreGravity: true);
                    ThisMod.Warn($"Had to move {nameof(signPost)} into {nameof(signPostCell)}; unsure why...");
                }
                if (signPost.TryGetPart(out Chat chat))
                {
                    string says = chat.Says.StartReplace()
                        .AddArgument("village.name", Village.Name)
                        .AddArgument("direction", Directions.GetExpandedDirection(Direction))
                        .AddArgument("arrow", Directions.GetArrowForDirection(Direction))
                        .ToString();
                    Log($"{nameof(says)}: {says}", Indent: 2);
                    chat.Says = isDilapidated
                        ? Grammar.Obfuscate(says, 5 + (int)Math.Floor(Distance / 2.0), 75)
                        : says
                        ;
                }
                break;
            }

            if (DoMarking)
            {
                foreach ((var signPostCell, _) in ballBag)
                {
                    if (signPostCell.AddObject("RandomFlower") is GameObject marker)
                    {
                        marker.Render.RenderLayer = 11;
                        marker.Render.SetBackgroundColor('b');
                    }
                }
            }

            if (signPost == null
                || !GameObject.Validate(ref signPost))
            {
                ThisMod.Warn($"Failed to find cell eligeble for NearbyVillageSign");
                return false;
            }
            return true;
        }

        private static bool DoLogging = false;
        private static bool DoMarking = false;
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
