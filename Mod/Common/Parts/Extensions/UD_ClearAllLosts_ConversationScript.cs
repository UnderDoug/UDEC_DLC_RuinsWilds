using System;

using XRL.World.Effects;

namespace XRL.World.Parts
{
    [Serializable]
    public class UD_ClearAllLosts_ConversationScript : IScribedPartExtension<ConversationScript>
    {
        public bool ClearLost => ParentPart?.ClearLost is true;

        public override bool WantEvent(int ID, int Cascade)
            => base.WantEvent(ID, Cascade)
            || ID == CanGiveDirectionsEvent.ID
            ;

        public override bool HandleEvent(CanGiveDirectionsEvent E)
        {
            if (E.SpeakingWith == ParentObject
                && ClearLost
                && !E.PlayerCompanion
                && !E.SpeakingWith.HasEffectDescendedFrom<Lost>())
                E.CanGiveDirections = true;

            return base.HandleEvent(E);
        }
    }
}
