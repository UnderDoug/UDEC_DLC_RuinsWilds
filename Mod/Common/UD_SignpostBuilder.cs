using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using Genkit;

using XRL.Collections;
using XRL.Rules;
using XRL.World.Parts;

namespace XRL.World.ZoneBuilders
{
    public class UD_SignpostBuilder
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_SignpostBuilder).Assembly);

        public string Direction;
        public string Village;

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

        private static bool IsCellOutterRoad(Cell C)
            => C.HasObject("DirtRoad") & C.GetAdjacentCells().Any(c2 => !c2.HasObject("DirtRoad"))
            ;

        public bool BuildZone(Zone Z)
        {
            string message = $"{nameof(UD_SignpostBuilder)}: {Z.ZoneID} head {Direction}";
            UnityEngine.Debug.Log(message);
            The.Player.EmitMessage(message);

            using var roadEdges = ScopeDisposedList<Cell>.GetFromPoolFilledWith(Z.GetCells(IsCellOutterRoad));

            UnityEngine.Debug.Log($"{nameof(roadEdges)}: {roadEdges.Count}");
            var ballBag = new Dictionary<Cell, int>();
            foreach (var cell in roadEdges)
            {
                foreach (var adjacentCell in cell.GetAdjacentCells().Where(c => !c.HasObject("DirtRoad")))
                {
                    if (!ballBag.Keys.Contains(adjacentCell))
                        ballBag[adjacentCell] = 0;

                    ballBag[adjacentCell] = Math.Max(ballBag[adjacentCell], 100 - cell.DistanceTo(Z.GetCell(Location2D.Get(39, 12))));
                }
            }
            if (ballBag.GetRandomElement() is Cell signPostCell)
            {
                var signPost = signPostCell.GetAdjacentCells()
                    .GetRandomElement(c => c?.HasObject("DirtRoad") is false)
                    .AddObject("UDEC NearbyVillageSign");

                if (signPost.TryGetPart(out Description description))
                {
                    description.Short = description._Short.StartReplace()
                        .AddArgument("village.name", Village)
                        .AddArgument("direction", Directions.GetExpandedDirection(Direction))
                        .ToString()
                        ;
                }
            }
            else
            {
                ThisMod.Warn($"Failed to find cell eligeble for ");
                return false;
            }
            return true;
        }
    }
}
