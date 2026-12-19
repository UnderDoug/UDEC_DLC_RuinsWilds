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
        private static bool DoLogging = false;
        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_SignpostBuilder).Assembly);

        private static readonly Dictionary<string, Location2D> FocalPointByDirection = new()
        {
            { "N", Location2D.Get(39, 3) },
            { "E", Location2D.Get(76, 12) },
            { "S", Location2D.Get(39, 21) },
            { "W", Location2D.Get(3, 12) },
        };

        public string Direction;
        public HistoricEntity Village;
        public int Distance;
        public int TotalDistance;
        public UD_SignpostBuilder()
            : base()
        { }

        public UD_SignpostBuilder(string Direction)
            : this()
        {
            this.Direction = Direction;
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

        private static bool IsCellOutterRoad(Cell C)
            => IsRoad(C) && C.GetAdjacentCells().Any(c2 => !IsRoad(c2))
            ;

        public bool BuildZone(Zone Z)
        {
            string message = $"{nameof(UD_SignpostBuilder)}: {Z.ZoneID} head {Direction}, {nameof(Distance)}: {Distance}";
            Log(message);
            // The.Player.EmitMessage(message);

            using var roadEdges = ScopeDisposedList<Cell>.GetFromPoolFilledWith(Z.GetCells(IsCellOutterRoad));

            Log($"{nameof(roadEdges)}: {roadEdges.Count}", Indent: 1);
            var ballBag = new Dictionary<Cell, int>();
            var focalPoint = FocalPointByDirection.GetValue(Direction, Location2D.Get(39, 12));
            var focalPointCell = Z.GetCell(focalPoint);
            Log($"{nameof(focalPoint)}: {focalPoint}", Indent: 1);
            Log($"cells:", Indent: 1);
            foreach (var cell in roadEdges)
            {
                Log($"{nameof(cell)}: {cell.Location}", Indent: 2);
                foreach (var adjacentCell in cell.GetAdjacentCells().Where(c => !IsRoad(c)))
                {
                    adjacentCell.RemoveObjects(go => go.IsHostileTowards(The.Player) && !go.IsImportant());

                    if (cell.GetDirectionFrom(adjacentCell.Location).Length != 1
                        || !adjacentCell.IsEmpty())
                    {
                        Log($"{nameof(adjacentCell)}: {adjacentCell.Location}, not cardinal", Indent: 3);
                        continue;
                    }

                    if (!ballBag.Keys.Contains(adjacentCell))
                        ballBag[adjacentCell] = 0;

                    int distance = Math.Abs(cell.DistanceTo(focalPointCell));
                    int weight = Math.Max(1, distance == 0 ? 100 : (1/distance) * 100);
                    Log($"{nameof(adjacentCell)}: {adjacentCell.Location}, {nameof(distance)}: {distance}, {nameof(weight)}: {weight}", Indent: 3);
                    ballBag[adjacentCell] = Math.Max(ballBag[adjacentCell], weight);
                }
            }
            if (ballBag.IsNullOrEmpty())
            {
                Log($"{nameof(ballBag)} empty, filling from entire zone; cells:", Indent: 2);
                foreach (var cell in Z.GetCells(c => c.IsEmpty()))
                {
                    if (!ballBag.Keys.Contains(cell))
                        ballBag[cell] = 0;

                    int distance = Math.Abs(cell.DistanceTo(focalPointCell));
                    int weight = Math.Max(1, distance == 0 ? 100 : (1 / distance) * 100);
                    Log($"{nameof(cell)}: {cell.Location}, {nameof(distance)}: {distance}, {nameof(weight)}: {weight}", Indent: 3);
                    ballBag[cell] = Math.Max(ballBag[cell], weight);
                }
            }
            if (ballBag.GetRandomElement() is Cell signPostCell)
            {
                Log($"{nameof(signPostCell)}: {signPostCell.Location}", Indent: 1);
                var signPost = signPostCell.GetAdjacentCells()
                    .GetRandomElement(c => !IsRoad(c))
                    .AddObject($"UDEC NearbyVillageSign {Direction}{(Distance > (TotalDistance / 1.67) ? " Dilapidated" : null)}");

                if (signPost.TryGetPart(out Chat chat))
                {
                    string says = chat.Says.StartReplace()
                        .AddArgument("village.name", Village.Name)
                        .AddArgument("direction", Directions.GetExpandedDirection(Direction))
                        .ToString();
                    Log($"{nameof(says)}: {says}", Indent: 2);
                    chat.Says = Grammar.Obfuscate(says, (int)Math.Floor(Distance / 2.0), 75);
                }
            }
            else
            {
                ThisMod.Warn($"Failed to find cell eligeble for NearbyVillageSign");
                return false;
            }
            return true;
        }

        private void Log(string Message, int Indent = 0)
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
