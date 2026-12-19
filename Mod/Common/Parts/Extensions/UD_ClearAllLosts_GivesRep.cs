using System;

using XRL.World.Effects;

namespace XRL.World.Parts
{
    [Serializable]
    public class UD_ClearAllLosts_GivesRep : IScribedPartExtension<GivesRep>
    {
        public override bool WantEvent(int ID, int Cascade)
            => base.WantEvent(ID, Cascade)
            || ID == CanGiveDirectionsEvent.ID
            ;

        public override bool HandleEvent(CanGiveDirectionsEvent E)
        {
            if (E.SpeakingWith == ParentObject
                && !E.PlayerCompanion
                && !E.SpeakingWith.HasEffectDescendedFrom<Lost>()
                && !E.SpeakingWith.HasEffect<Confused>()
                && !E.SpeakingWith.HasEffect<FuriouslyConfused>())
                E.CanGiveDirections = true;

            return base.HandleEvent(E);
        }
    }
}
