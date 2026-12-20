using System;
using System.Collections.Generic;

using Genkit;

namespace XRL.World.Effects
{
    [Serializable]
    public class UD_VeryLost : Lost
    {
        public int ChanceDirectionsClears = 100;

        [NonSerialized]
        public readonly HashSet<int> FailedDirections = new();

        public Location2D Destination;
        public string DestinationZone;

        public UD_VeryLost()
            : base()
        {
            DisplayName = "very lost";
            DisableUnlost = true;
        }

        public UD_VeryLost(
            int Duration = 9999,
            string InitialZone = null,
            string World = null,
            int MaxOrientZ = 10
            )
            : base(
                  Duration: Duration,
                  InitialZone: InitialZone,
                  World: World,
                  MaxOrientZ: MaxOrientZ,
                  DisableUnlost: true)
        { }

        public override void Write(GameObject Basis, SerializationWriter Writer)
        {
            base.Write(Basis, Writer);
            Writer.WriteOptimized(FailedDirections.Count);
            foreach (var item in FailedDirections)
                Writer.WriteOptimized(item);
        }

        public override void Read(GameObject Basis, SerializationReader Reader)
        {
            base.Read(Basis, Reader);
            var failedDirectionsCount = Reader.ReadOptimizedInt32();
            for (int i = 0; i < failedDirectionsCount; i++)
                FailedDirections.Add(Reader.ReadOptimizedInt32());
        }

        public new void Initialize(int Tier)
            => ChanceDirectionsClears = Tier switch
            {
                8 => 2,
                7 => 5,
                6 => 17,
                5 => 33,
                4 => 50,
                3 => 67,
                2 => 75,
                _ => 100
            }
            ;

        public override void Applied(GameObject Object)
        {
            base.Applied(Object);
            TrySetWorldAndDestination();
        }

        public override string GetDetails()
            => $"{base.GetDetails()} Must ask for directions."
            ;

        public override bool Apply(GameObject Object)
        {
            if (Object.HasEffectDescendedFrom<Lost>())
                Object.RemoveEffectDescendedFrom<Lost>();

            return base.Apply(Object);
        }

        public void TrySetWorldAndDestination()
        {
            if (World == null
                && Object.CurrentZone is Zone currentZone)
                World = ZoneID.GetWorldID(currentZone.ZoneID);

            if (Destination != null
                && !World.IsNullOrEmpty())
                DestinationZone = ZoneID.Assemble(World, Destination);
        }

        public override bool WantEvent(int ID, int cascade)
            => base.WantEvent(ID, cascade)
            || ID == EnteredCellEvent.ID
            || ID == CanApplyEffectEvent.ID
            ;

        public override bool HandleEvent(GetDisplayNameEvent E)
        {
            if (E.Object != Object
                || Object.IsPlayer()
                || E.Reference)
                return base.HandleEvent(E);

            E.AddAdjective(DisplayName);
            return true;
        }

        public override bool HandleEvent(EnteredCellEvent E)
        {
            TrySetWorldAndDestination();
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(CanApplyEffectEvent E)
            => E.Type?.IsAssignableFrom(GetType()) is not true
            && base.HandleEvent(E)
            ;
    }
}
