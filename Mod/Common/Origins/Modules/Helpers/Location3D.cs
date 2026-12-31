using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Genkit;

using HarmonyLib;

using HistoryKit;

using UDEC_DLC_RuinsWilds.Mod;

using XRL;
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

namespace UDEC_DLC_RuinsWilds.Mod.Origins.Modules.Helpers
{
    public class Location3D
    {
        public static readonly string[] XYZDirections = new string[6]
        {
            Directions.N,
            Directions.E,
            Directions.S,
            Directions.W,
            Directions.U,
            Directions.D,
        };

        private Location2D Location;
        public int X
        {
            get => Location?.X ?? 0;
            set
            {
                if (Location?.X == value)
                    Location = Location2D.Get(value, Y);
            }
        }
        public int Y
        {
            get => Location?.Y ?? 0;
            set
            {
                if (Location?.Y == value)
                    Location = Location2D.Get(X, value);
            }
        }
        public int Z = 10;

        public Location3D()
            : base()
        { }

        public Location3D(
            Location2D Location,
            int Z = 10
            )
            : this()
        {
            this.Location = Location;
            this.Z = Z;
        }

        public Location3D(
            int X,
            int Y,
            int Z = 10
            )
            : this(
                  Location: Location2D.Get(X, Y),
                  Z: Z)
        { }

        public Location3D(string ZoneID)
            : this()
        {
            XRL.World.ZoneID.Parse(ZoneID, out _, out int wX, out int wY, out int x, out int y, out Z);
            Location = Location2D.Get(wX * 3 + x, wY * 3 + y);
        }

        public Location3D(
            Location3D Step,
            string Direction
            )
            : this()
        {
            if (Step == null)
                return;

            Location = Step.Location;
            Z = Step.Z;

            if (Direction.Contains(Directions.HERE)
                || Direction.IsNullOrEmpty())
                return;

            if (Direction.EndsWith(Directions.D)
                || Direction.EndsWith(Directions.U))
            {
                if (Direction.EndsWith(Directions.D))
                {
                    if (Z < int.MaxValue)
                        Z++;
                }
                else
                {
                    if (Z > 0)
                        Z--;
                }
                Direction = Direction[..^1];
            }

            if (Direction.IsNullOrEmpty())
                return;

            Location = Location.FromDirection(Direction);
        }

        public static string GetRandomDirection(string Exclude, bool Restrict2D = true)
        {
            using var bag = ScopeDisposedList<string>.GetFromPoolFilledWith(Restrict2D ? XYZDirections[..3] : XYZDirections);
            if (!Exclude.IsNullOrEmpty())
                bag.Remove(Exclude);

            return bag.GetRandomElement();
        }

        public static string GetRandomDirection(bool Restrict2D = true)
            => GetRandomDirection(null, Restrict2D)
            ;

        public override string ToString()
            => $"{X},{Y},{Z}"
            ;

        public int GetDepth()
            => Z - 10
            ;

        public bool SameAs(Location3D Other)
            => Other != null
            && Location == Other.Location
            && Z == Other.Z
            ;

        public Location3D Clone()
            => new()
            {
                Location = Location,
                Z = Z,
            }
            ;

        public string ZoneID(JoppaWorldBuilder Builder, string WorldID)
            => Builder?.ZoneIDFromXYz(WorldID, X, Y, Z)
            ;

        public static Location3D GetFromZoneID(string ZoneID)
            => !ZoneID.IsNullOrEmpty()
            ? new(ZoneID)
            : null
            ;

        public static Location3D GetFromGlobalLocation(GlobalLocation GlobalLocation)
            => GlobalLocation != null
            ? new(
                X: GlobalLocation.ParasangX + GlobalLocation.ZoneX,
                Y: GlobalLocation.ParasangY + GlobalLocation.ZoneY,
                Z: GlobalLocation.ZoneZ)
            : null
            ;

        public static Location3D FromDirection(Location3D Step, string Direction)
            => Step != null
            ? new Location3D(Step, Direction)
            : null
            ;

        public Location3D FromDirection(string Direction)
            => FromDirection(this, Direction)
            ;

        public string DirectionTo(Location3D Other)
        {
            if (Other == null)
                return null;

            if (SameAs(Other))
                return Directions.HERE;

            string direction = Location?.DirectionTo(Other.Location);
            if (Z != Other.Z)
            {
                if (Z > Other.Z)
                    direction += Directions.D;
                else
                    direction += Directions.U;
            }
            return direction;
        }

        public double Distance(Location3D c2)
        {
            if (c2 == null)
                return int.MaxValue;

            int zDist = c2.Z - Z;
            if (Location == null
                || c2.Location == null)
                return zDist;

            return Math.Sqrt((zDist * zDist) + Location.SquareDistance(c2.Location));
        }

        private static bool IsZDirection(string Direction)
            => Direction?.EndsWith(Directions.D) is true
            || Direction?.EndsWith(Directions.U) is true
            ;

        private static void GetDirections(string Direction, out string XY, out string Z)
        {
            XY = null;
            Z = null;
            if (IsZDirection(Direction))
            {
                Z = Direction[^1].ToString();
                Direction = Direction[..^1];
            }
            if (!Direction.IsNullOrEmpty())
                XY = Direction;
        }

        private static string DirectionsReverseZ(string ZDirection)
        {
            if (!IsZDirection(ZDirection))
                return ZDirection;

            if (ZDirection[^1].ToString() == Directions.U)
                return Directions.D;

            return Directions.U;
        }

        private static string ReverseDirection(string Direction)
        {
            GetDirections(Direction, out string dirXY, out string dirZ);

            return $"{Directions.Reverse(dirXY)}{DirectionsReverseZ(dirZ)}";
        }

        private static bool IsWrongWay(Location3D Step, string Direction, Location3D Destination)
            => Direction == ReverseDirection(Step.DirectionTo(Destination))
            ;

        public Location3D StepFrom(
            ref string Direction,
            Location3D Destination,
            bool Restrict2D = true
            )
        {
            if (Stat.Random(1, 100) <= 20)
            {
                Direction = GetRandomTurn(Direction);
                if (IsWrongWay(this, Direction, Destination))
                    Direction = ReverseDirection(Direction);
            }
            else
            if (IsWrongWay(this, Direction, Destination)
                && If.CoinFlip())
                Direction = GetRandomTurn(Direction);

            if (FromDirection(Direction) is not Location3D nextStep
                || nextStep.X < 0 // first zone X
                || nextStep.Y < 0 // first zone Y
                || nextStep.X > 239 // last zone X
                || nextStep.Y > 74 // last zone Y
                )
            {
                Direction = Directions.Reverse(Direction);
                return Clone();
            }
            if (nextStep.Distance(Destination) >= 9)
            {
                using var altSteps = ScopeDisposedList<Location3D>.GetFromPool();
                altSteps.Add(FromDirection(Directions.TurnCardinal(Direction, true)));
                altSteps.Add(FromDirection(Directions.Reverse(Direction)));
                altSteps.Add(FromDirection(Directions.TurnCardinal(Direction, false)));
                altSteps.Add(FromDirection(Directions.U));
                altSteps.Add(FromDirection(Directions.D));

                altSteps.ShuffleInPlace();
                altSteps.StableSortInPlace(Comparer<Location3D>.Create((x, y) => x.Distance(Destination).CompareTo(y.Distance(Destination))));

                nextStep = altSteps.First();
                Direction = DirectionTo(nextStep);
            }

            return nextStep;
            string GetRandomTurn(string Direction)
            {
                Direction = Directions.TurnCardinal(Direction, If.CoinFlip());
                if (!Restrict2D
                    && If.Chance(33))
                    Direction = If.CoinFlip() ? Directions.U : Directions.D;

                return Direction;
            }
        }

        public static implicit operator Location2D(Location3D Step)
            => Step?.Location
            ;
    }
}
