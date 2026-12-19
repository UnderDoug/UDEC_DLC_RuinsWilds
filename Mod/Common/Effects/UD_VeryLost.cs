using System;

namespace XRL.World.Effects
{
    [Serializable]
    public class UD_VeryLost : Lost
    {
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

        public override void Applied(GameObject Object)
        {
            base.Applied(Object);
            if (Object.CurrentZone is Zone currentZone)
                World ??= ZoneID.GetWorldID(currentZone.ZoneID);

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
            if (World == null
                && Object.CurrentZone is Zone currentZone)
                World = ZoneID.GetWorldID(currentZone.ZoneID);

            return base.HandleEvent(E);
        }

        public override bool HandleEvent(CanApplyEffectEvent E)
            => E.Type?.IsAssignableFrom(GetType()) is not true
            && base.HandleEvent(E)
            ;
    }
}
