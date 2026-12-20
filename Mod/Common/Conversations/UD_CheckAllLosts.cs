using System.Linq;

using XRL.Collections;
using XRL.Language;
using XRL.UI;
using XRL.World.Effects;

namespace XRL.World.Conversations.Parts
{
    public class UD_CheckAllLosts : IConversationPart
    {
        public string NoLongerLost = "=listener.name= =listener.verb:ask= about =listener.possessive= location and =listener.verb:are= no longer lost.";
        public string StillSomewhatLost = "=listener.name= =listener.verb:ask= about =listener.possessive= location but couldn't make sense of the directions.";

        public static bool TryClearLost(
            GameObject Listener,
            GameObject Speaker,
            GameObject Transmitter,
            GameObject Receiver,
            Conversation Conversation,
            bool CanTrade,
            bool Physical,
            bool Mental,
            string NoLongerLost = null,
            string StillSomewhatLost = null,
            bool AwardXP = false
            )
        {
            if (!Listener.HasEffectDescendedFrom<Lost>())
                return false;

            if (!CanGiveDirectionsEvent.Check(Listener, Speaker, Transmitter, Receiver, Conversation, CanTrade, Physical, Mental))
                return false;

            using var lostEffects = ScopeDisposedList<Lost>.GetFromPoolFilledWith(Listener.Effects.Where(fx => fx is Lost).Select(fx => fx as Lost));
            var lostsCount = lostEffects.Count;
            int cleared = 0;
            while (!lostEffects.IsNullOrEmpty()
                && lostEffects.TakeAt(0) is Lost lostEffect)
            {
                if (lostEffect is UD_VeryLost veryLostEffect
                    && veryLostEffect.DestinationZone != Speaker.CurrentZone.ZoneID)
                {
                    if (veryLostEffect.FailedDirections.Contains(Speaker.BaseID)
                        || !veryLostEffect.ChanceDirectionsClears.ChanceIn(100))
                    {
                        veryLostEffect.FailedDirections.Add(Speaker.BaseID);
                        continue;
                    }
                }
                lostEffect.Duration = int.MinValue;
                if (Listener.RemoveEffect(lostEffect))
                    cleared++;
            }
            if (Listener.IsPlayer())
            {
                string message = lostsCount == cleared
                    ? Strings._T("UD_CheckAllLosts You ask about your location and are no longer lost.", ID: NoLongerLost)
                        .AddArgument("listener", Listener)
                        .AddArgument("speaker", Speaker)
                        .ToString()
                    : Strings._T("UD_CheckAllLosts You ask about your location but still couldn't make sense of the directions.", ID: StillSomewhatLost)
                        .AddArgument("listener", Listener)
                        .AddArgument("speaker", Speaker)
                        .ToString()
                    ;

                Popup.Show(message);
            }

            if (AwardXP)
                Listener.AwardXP(cleared * 100);

            GaveDirectionsEvent.Send(Listener, Speaker, Transmitter, Receiver, Conversation, CanTrade, Physical, Mental);
            return true;
        }

        public bool TryClearLost(
            GameObject Listener,
            GameObject Speaker,
            GameObject Transmitter,
            GameObject Receiver,
            bool AwardXP = false
            )
            => TryClearLost(
                Listener: Listener,
                Speaker: Speaker,
                Transmitter: Transmitter,
                Receiver: Receiver,
                Conversation: Conversation.Current,
                CanTrade: Trade.Visible,
                Physical: ConversationUI.Physical,
                Mental: ConversationUI.Mental,
                NoLongerLost: NoLongerLost,
                StillSomewhatLost: StillSomewhatLost,
                AwardXP: AwardXP)
            ;

        public override void Initialize()
        {
            base.Initialize();
            TryClearLost(The.Listener, The.Speaker, ConversationUI.Transmitter, ConversationUI.Receiver);
            TryClearLost(The.Speaker, The.Listener, ConversationUI.Receiver, ConversationUI.Transmitter, AwardXP: true);
        }
    }
}
