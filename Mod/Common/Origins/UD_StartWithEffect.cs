using System;

using XRL.CharacterBuilds.Qud;
using XRL.CharacterCreation;
using XRL.Collections;
using XRL.Language;
using XRL.World;

namespace XRL.Modules.Origins
{
    public class UD_StartWithEffect : OriginModule
    {
        public string Effect;

        public string Description;

        private Effect _EffectInstance;
        public Effect EffectInstance => _EffectInstance ??= GetEffect(Effect);

        public bool PlayerOwnsEffect;

        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_StartWithEffect).Assembly);

        public static bool TryGetEffect(string Name, out Effect Effect)
        {
            Effect = null;
            if (Name.IsNullOrEmpty())
                return false;

            if (ModManager.ResolveType("XRL.World.Effects", Name) is not Type effectType)
                return false;

            if (Activator.CreateInstance(effectType) is not Effect effect)
                return false;

            Effect = effect;
            return true;
        }

        public static Effect GetEffect(string Name)
            => TryGetEffect(Name, out var effect)
            ? effect
            : null
            ;

        public override bool ModifyDescription(Rack<SortedLine> Description)
        {
            if (EffectInstance != null)
            {
                Description.Add(new SortedLine(
                    Text: Strings._T("UD_StartWithEffect Origin", this.Description ?? "You start with the =effect.name= effect.")
                        .AddArgument("effect", EffectInstance)
                        .ToString(),
                    Priority: 300));
            }
            return base.ModifyDescription(Description);
        }

        public override bool HandleActiveEvent(EmbarkEvent E)
        {
            if (E.EventID == QudGameBootModule.BOOTEVENT_AFTERBOOTPLAYEROBJECT
                && E.Element is GameObject player
                && !Effect.IsNullOrEmpty()
                && !player.HasEffect(Effect))
            {
                if (EffectInstance == null)
                    ThisMod.Warn($"{nameof(UD_StartWithEffect)} failed to instantiate effect: {Effect}");
                else
                if (!player.ForceApplyEffect(EffectInstance, PlayerOwnsEffect ? player : null))
                    ThisMod.Warn($"{nameof(UD_StartWithEffect)} failed to force apply effect: {EffectInstance.DisplayName.Strip()}");
            }
            return base.HandleActiveEvent(E);
        }

        public override void RegisterActive(IEventRegistrar Registrar)
        {
            base.RegisterActive(Registrar);
            Registrar.Register(AfterZoneBuiltEvent.ID, EventOrder.EXTREMELY_EARLY);
        }

        public override bool HandleEvent(AfterZoneBuiltEvent E)
        {
            if (!Effect.IsNullOrEmpty()
                && The.Player?.HasEffect(Effect) is false)
            {
                if (EffectInstance == null)
                    ThisMod.Warn($"{nameof(UD_StartWithEffect)} failed to instantiate effect: {Effect}");
                else
                if (!The.Player.ForceApplyEffect(EffectInstance, PlayerOwnsEffect ? The.Player : null))
                    ThisMod.Warn($"{nameof(UD_StartWithEffect)} failed to force apply effect: {EffectInstance.DisplayName.Strip()}");
            }
            return base.HandleEvent(E);
        }
    }
}
