using System;
using System.Collections.Generic;

using Genkit;

using XRL.Formatting;
using XRL.World.Conversations.Parts;

namespace XRL.World.Effects
{
    [Serializable]
    public class UD_VeryLost : Lost, ITierInitialized
    {
        public int ChanceDirectionsClears = 100;

        [NonSerialized]
        public readonly HashSet<int> FailedDirections = new();

        [NonSerialized]
        public readonly HashSet<int> NoComprende = new();

        [Copy(CopyType.Value)]
        public Location2D Destination;
        public string DestinationZone;

        public string StartLocation;

        public bool AnySettlementCountsAsDestination;
        public bool RequireHeroOrMerchantOutsideSettlements;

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

            Writer.WriteOptimized(NoComprende.Count);
            foreach (var item in NoComprende)
                Writer.WriteOptimized(item);
        }

        public override void Read(GameObject Basis, SerializationReader Reader)
        {
            base.Read(Basis, Reader);

            var failedDirectionsCount = Reader.ReadOptimizedInt32();
            for (int i = 0; i < failedDirectionsCount; i++)
                FailedDirections.Add(Reader.ReadOptimizedInt32());

            var noComprende = Reader.ReadOptimizedInt32();
            for (int i = 0; i < noComprende; i++)
                NoComprende.Add(Reader.ReadOptimizedInt32());
        }

        void ITierInitialized.Initialize(int Tier)
            => Initialize(Tier)
            ;

        public new void Initialize(int Tier)
        {
            base.Initialize(Tier);
            const double A = 1.67;
            const double MIN = 0.01;
            const int TIER_MAX = Capabilities.Tier.MAXIMUM;
            const int TIER_MIN = Capabilities.Tier.MINIMUM;
            // f(x)=((8-x)^A)/(7^A)+0.01
            ChanceDirectionsClears = (int)Math.Ceiling(100.0 * (Tier == TIER_MIN ? 1 : Math.Round(Math.Pow(TIER_MAX - Tier, A) / Math.Pow(TIER_MAX - 1, A), 2) + MIN));
        }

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

        public bool ZoneIsAnySettlement(Zone Zone)
            => Zone.HasZoneProperty("villageEntityId")
            || (Zone.IsCheckpoint()
                && StartLocation != Zone.ZoneID)
            ;

        public bool CheckChanceOverride(
            GameObject Listener,
            GameObject Speaker,
            out int ChanceOverride // just in case we want to alter the chance instead of bypass it.
            )
        {
            ChanceOverride = ChanceDirectionsClears;
            if (Listener?.CurrentZone is not Zone zone)
                return false;

            if (DestinationZone == zone.ZoneID)
                return true;

            if (!AnySettlementCountsAsDestination)
                return false;

            if (!ZoneIsAnySettlement(zone))
            {
                if (RequireHeroOrMerchantOutsideSettlements
                    && !Speaker.IsHero()
                    && !Speaker.IsMerchant())
                    ChanceOverride = 0;

                return false;
            }

            return true;
        }

        public override void Register(GameObject Object, IEventRegistrar Registrar)
        {
            base.Register(Object, Registrar);
            Registrar.Register(UD_CheckAllLosts.CanClearEventID);
        }

        public override bool WantEvent(int ID, int cascade)
            => base.WantEvent(ID, cascade)
            || ID == EnteredCellEvent.ID
            || ID == CanApplyEffectEvent.ID
            || ID == GetDebugInternalsEvent.ID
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

        public override bool FireEvent(Event E)
        {
            if (E.ID == UD_CheckAllLosts.CanClearEventID)
            {
                Log($"{nameof(UD_VeryLost)}.{nameof(FireEvent)}({nameof(E.ID)}: {UD_CheckAllLosts.CanClearEventID})", Indent: 3);
                Log($"Listener: {E.GetGameObjectParameter("Listener")?.DebugName ?? "MISSING_LISTENER"}", Indent: 4);
                Log($"Speaker: {E.GetGameObjectParameter("Speaker")?.DebugName ?? "MISSING_SPEAKER"}", Indent: 4);
                Log($"{nameof(DestinationZone)}: {DestinationZone ?? "NO_DESTINATION"}", Indent: 4);
                Log($"{nameof(ChanceDirectionsClears)}: {ChanceDirectionsClears}", Indent: 4);
                if (E.GetParameter<UD_VeryLost>(nameof(Lost)) == this
                    && E.TryGetGameObjectParameter("Speaker", out var speaker)
                    && E.TryGetGameObjectParameter("Listener", out var listener)
                    && listener == Object
                    && !CheckChanceOverride(listener, speaker, out var chanceDirectionsClears))
                {
                    if (chanceDirectionsClears <= 0)
                    {
                        E.SetSilent(true);
                        return false;
                    }

                    if (FailedDirections.Contains(speaker.BaseID))
                    {
                        E.SetParameter(
                            Name: nameof(UD_CheckAllLosts.StillSomewhatLost),
                            Value: "=listener.name= still can't make sense of the directions =speaker.t= gave =listener.subjective=.");

                        if (!NoComprende.Add(speaker.BaseID))
                            E.SetSilent(true);

                        return false;
                    }
                    if (!chanceDirectionsClears.ChanceIn(100))
                    {
                        FailedDirections.Add(speaker.BaseID);
                        return false;
                    }
                }
            }
            return base.FireEvent(E);
        }

        public override bool HandleEvent(GetDebugInternalsEvent E)
        {
            E.AddEntry(this, nameof(ChanceDirectionsClears), ChanceDirectionsClears);
            E.AddEntry(this, nameof(DestinationZone), DestinationZone);
            E.AddEntry(this, nameof(FailedDirections), (FailedDirections?.Count)?.ToString() ?? "null");
            E.AddEntry(this, nameof(NoComprende), (NoComprende?.Count)?.ToString() ?? "null");
            return base.HandleEvent(E);
        }

        private static bool DoLogging = false;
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
