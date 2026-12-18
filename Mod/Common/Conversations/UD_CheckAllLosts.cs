using XRL.Language;
using XRL.UI;
using XRL.World.Effects;

namespace XRL.World.Conversations.Parts
{
    public class UD_CheckAllLosts : IConversationPart
    {
        public string NoLongerLost = "=listener.name= =listener.verb:ask= about =listener.possessive= location and =listener.verb:are= no longer lost.";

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
            bool AwardXP = false
            )
        {
            if (!Listener.HasEffectDescendedFrom<Lost>())
                return false;

            if (!CanGiveDirectionsEvent.Check(Listener, Speaker, Transmitter, Receiver, Conversation, CanTrade, Physical, Mental))
                return false;

            int cleared = 0;
            while (Listener.GetEffectDescendedFrom<Lost>() is Lost lostEffect)
            {
                lostEffect.Duration = int.MinValue;
                if (Listener.RemoveEffect(lostEffect))
                    cleared++;
            }
            if (Listener.IsPlayer())
            {
                string message = Strings._T("UD_CheckAllLosts You ask about your location and are no longer lost.", ID: NoLongerLost)
                    .AddArgument("listener", Listener)
                    .AddArgument("speaker", Speaker)
                    .ToString();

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
