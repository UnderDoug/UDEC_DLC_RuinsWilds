using System;
using System.Linq;

using XRL.Collections;
using XRL.Language;
using XRL.UI;
using XRL.World.Effects;

namespace XRL.World.Conversations.Parts
{
    public class UD_CheckAllLosts : IConversationPart
    {
        public static string CanClearEventID => $"{nameof(UD_CheckAllLosts)}.CanClear";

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

            var canLostClearEvent = Event.New(CanClearEventID)
                .SetParameter(nameof(NoLongerLost), NoLongerLost)
                .SetParameter(nameof(StillSomewhatLost), StillSomewhatLost)
                .SetParameter(nameof(AwardXP), AwardXP);

            Log($"{nameof(UD_CheckAllLosts)}.{nameof(TryClearLost)}:");
            using var lostEffects = ScopeDisposedList<Lost>.GetFromPoolFilledWith(Listener.Effects.Where(fx => fx is Lost).Select(fx => fx as Lost));
            var lostsCount = lostEffects.Count;
            int cleared = 0;
            while (!lostEffects.IsNullOrEmpty()
                && lostEffects.TakeAt(0) is Lost lostEffect)
            {
                Log($"{nameof(lostEffect)}: {lostEffect.GetType().Name}", Indent: 1);
                canLostClearEvent
                    .SetParameter(nameof(Listener), Listener)
                    .SetParameter(nameof(Speaker), Speaker)
                    .SetParameter(nameof(Transmitter), Transmitter)
                    .SetParameter(nameof(Receiver), Receiver)
                    .SetParameter(nameof(Conversation), Conversation)
                    .SetParameter(nameof(CanTrade), CanTrade)
                    .SetParameter(nameof(Physical), Physical)
                    .SetParameter(nameof(Mental), Mental)
                    .SetParameter(nameof(Lost), lostEffect);

                bool skip = (Listener.HasRegisteredEvent(canLostClearEvent.ID)
                        && !Listener.FireEvent(canLostClearEvent))
                    || (Speaker.HasRegisteredEvent(canLostClearEvent.ID)
                        && !Speaker.FireEvent(canLostClearEvent))
                    ;

                Log($"{nameof(skip)}: {skip}", Indent: 2);

                if (canLostClearEvent.GetParameter(nameof(NoLongerLost), NoLongerLost) is string noLongerLost)
                    NoLongerLost = noLongerLost;

                if (canLostClearEvent.GetParameter(nameof(StillSomewhatLost), StillSomewhatLost) is string stillSomewhatLost)
                    StillSomewhatLost = stillSomewhatLost;

                if (skip)
                    continue;

                lostEffect.Duration = int.MinValue;
                if (Listener.RemoveEffect(lostEffect))
                {
                    if (canLostClearEvent.GetParameter(nameof(AwardXP), AwardXP))
                        Listener.AwardXP(100);
                    cleared++;
                }
            }

            if (!canLostClearEvent.IsSilent())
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

                if (Listener.IsPlayer())
                    Popup.Show(message);
                else
                {
                    Listener.EmitMessage(message);
                }
            }
            
            canLostClearEvent.Clear();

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
