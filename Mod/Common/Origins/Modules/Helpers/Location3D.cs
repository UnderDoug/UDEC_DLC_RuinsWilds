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
        : IEquatable<Location3D>
        , IEquatable<Location2D>
        , IEquatable<Cell>
    {
        public static readonly Location3D[,,] Cube;
        public static readonly int MaxZ = 50;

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
                if (Location?.X != value
                    || Location == null)
                    Location = Location2D.Get(value, Y);
            }
        }
        public int Y
        {
            get => Location?.Y ?? 0;
            set
            {
                if (Location?.Y != value
                    || Location == null)
                    Location = Location2D.Get(X, value);
            }
        }
        public int Z = 10;

        static Location3D()
        {
            Cube = new Location3D[Location2D.MaxX, Location2D.MaxY, MaxZ];
            for (int i = 0; i < Location2D.MaxX; i++)
                for (int j = 0; j < Location2D.MaxY; j++)
                    for (int k = 0; k < MaxZ; k++)
                        Cube[i, j, k] = new Location3D(Location2D.Get(i, j), k);
        }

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

        public static Location3D Get(
            int X,
            int Y,
            int Z = 10
            )
            => Location2D.Get(X, Y) != null
                && Z >= 0
                && Z < MaxZ
            ? Cube[X, Y, Z]
            : null
            ;

        public static Location3D Get(
            Location2D Location,
            int Z = 10
            )
            => Get(Location.X, Location.Y, Z)
            ;

        public static string GetRandomDirection(
            string Exclude,
            bool Restrict2D = true
            )
        {
            using var directions = ScopeDisposedList<string>.GetFromPoolFilledWith(Restrict2D ? XYZDirections[..3] : XYZDirections);
            if (!Exclude.IsNullOrEmpty())
                foreach (char exclude in Exclude)
                    directions.Remove(exclude.ToString());

            directions.ShuffleInPlace();
            return directions.FirstOrDefault();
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

        public Location3D ToWorldLocation(int ZoneX = 1, int ZoneY = 1)
            => Get(
                X: (X * 3) + ZoneX,
                Y: (Y * 3) + ZoneY,
                Z: Z)
            ;

        public string ZoneID(JoppaWorldBuilder Builder, string WorldID)
            => Builder?.ZoneIDFromXYz(WorldID, X, Y, Z)
            ;

        public string ZoneID(JoppaWorldBuilder Builder, string WorldID, int ZoneX, int ZoneY)
            => Builder?.ZoneIDFromXYz(WorldID, (X * 3) + ZoneX, (Y * 3) + ZoneY, Z)
            ;

        public static Location3D GetFromZoneID(string ZoneID)
        {
            if (ZoneID.IsNullOrEmpty())
                return null;

            XRL.World.ZoneID.Parse(ZoneID, out _, out int wX, out int wY, out int x, out int y, out int z);
            return Get(wX * 3 + x, wY * 3 + y, z);
        }

        public static Location3D GetFromGlobalLocation(GlobalLocation GlobalLocation)
            => GlobalLocation != null
            ? Get(
                X: GlobalLocation.ParasangX + GlobalLocation.ZoneX,
                Y: GlobalLocation.ParasangY + GlobalLocation.ZoneY,
                Z: GlobalLocation.ZoneZ)
            : null
            ;

        public static Location3D FromDirection(
            Location3D Step,
            string Direction,
            int MinZ = 10
            )
        {
            if (Step == null)
                return null;

            var location = Location2D.Get(Step.X, Step.Y);
            var z = Step.Z;

            if (Direction.IsNullOrEmpty()
                || Direction.Contains(Directions.HERE))
                return Get(location, z);

            GetDirections(Direction, out string xyDir, out string zDir);
            if (!zDir.IsNullOrEmpty())
            {
                if (zDir == Directions.D)
                {
                    if (z < MaxZ - 1)
                        z++;
                }
                else
                {
                    if (z > MinZ + 1)
                        z--;
                }
            }

            if (!xyDir.IsNullOrEmpty()
                && location.FromDirection(xyDir) is Location2D newLocation)
                location = newLocation;

            return Get(location, z);
        }

        public Location3D FromDirection(
            string Direction,
            int MinZ = 10
            )
            => FromDirection(this, Direction, MinZ)
            ;

        public string DirectionTo(Location3D Other)
        {
            if (Other == null)
                return null;

            if (this == Other)
                return Directions.HERE;

            string direction = Location?.DirectionTo(Other.Location);
            if (direction == Directions.HERE)
                direction = null;
            if (Z != Other.Z)
            {
                if (Z > Other.Z)
                    direction += Directions.U;
                else
                if (Z < Other.Z)
                    direction += Directions.D;
            }
            else
                direction ??= Directions.HERE;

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

        private static string ReverseOrDefault(string Direction)
            => Directions.IsActualDirection(Direction)
                && !IsZDirection(Direction)
            ? Directions.Reverse(Direction)
            : default
            ;

        private static string ReverseDirection(string Direction)
        {
            GetDirections(Direction, out string dirXY, out string dirZ);

            return $"{ReverseOrDefault(dirXY)}{DirectionsReverseZ(dirZ)}";
        }

        private static bool IsWrongWay(Location3D Step, string Direction, Location3D Destination)
            => Direction == ReverseDirection(Step.DirectionTo(Destination))
            ;

        public Location3D StepFrom(
            ref string Direction,
            Location3D Destination,
            bool Restrict2D = true,
            int MinZ = 10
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

            if (FromDirection(Direction, MinZ) is not Location3D nextStep
                || nextStep.X < 0
                || nextStep.Y < 0
                || nextStep.Z < MinZ
                || nextStep.X >= Location2D.MaxX
                || nextStep.Y >= Location2D.MaxY
                || nextStep.Z >= MaxZ
                )
            {
                Direction = ReverseDirection(Direction);
                return this;
            }
            if (nextStep.Distance(Destination) >= 9)
            {
                using var altSteps = ScopeDisposedList<Location3D>.GetFromPool();
                foreach (var direction in XYZDirections)
                    if (direction != Direction)
                        altSteps.Add(FromDirection(direction, MinZ));

                altSteps.ShuffleInPlace();
                altSteps.StableSortInPlace(Comparer<Location3D>.Create((x, y) => x.Distance(Destination).CompareTo(y.Distance(Destination))));

                nextStep = altSteps.First();
                Direction = DirectionTo(nextStep);
            }

            return nextStep;
            string GetRandomTurn(string Direction)
                => GetRandomDirection($"{Direction}{ReverseDirection(Direction)}", Restrict2D)
                ;
        }

        public override int GetHashCode()
            => (Location ?? Location2D.Get(0, 0)).GetHashCode()
            ^ Z.GetHashCode()
            ;

        public bool Equals(Location3D L)
            => L != null
            && X == L.X
            && Y == L.Y
            && Z == L.Z
            ;

        public bool Equals(Cell C)
            => C != null
            && X == C.X
            && Y == C.Y
            && (C?.ParentZone?.Z is not int cZ
                || Z == cZ)
            ;

        public override bool Equals(object obj)
        {
            if (obj is Location3D location3DObj)
                return Equals(location3DObj);
            
            if (obj is Location2D location2DObj)
                return Equals(location2DObj);
            
            if (obj is Cell cellObj)
                return Equals(cellObj);

            return base.Equals(obj);
        }

        public bool Equals(Location2D other)
            => this == other
            ;

        public static bool operator ==(Location3D c1, Location3D c2)
            => c1 is null
                || c2 is null
            ? (c1 is null) == (c2 is null)
            : c1.Equals(c2)
            ;

        public static bool operator !=(Location3D c1, Location3D c2)
            => !(c1 == c2)
            ;

        public static Location3D operator +(Location3D a, Location3D b)
            => Get(a.X + b.X, a.Y + b.Y, a.Z + b.Z)
            ;

        public static Location3D operator -(Location3D a, Location3D b)
            => Get(a.X - b.X, a.Y - b.Y, a.Z - b.Z)
            ;

        public static Location3D operator *(Location3D c1, int m)
            => Get(c1.X * m, c1.Y * m, c1.Z * m)
            ;

        public static Location3D operator *(int m, Location3D c1)
            => c1 * m
            ;

        public static implicit operator Location2D(Location3D Step)
            => Step?.Location
            ;
    }
}
