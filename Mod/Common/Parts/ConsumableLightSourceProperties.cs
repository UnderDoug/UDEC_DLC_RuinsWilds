using System;
using System.Collections.Generic;
using System.Linq;

using ConsoleLib.Console;

using XRL.Core;
using XRL.Formatting;
using XRL.Rules;
using XRL.UI;
using XRL.World.Capabilities;
using XRL.World.Effects;

using UDEC_DLC_RuinsWilds.Mod;

namespace XRL.World.Parts
{
    [Serializable]
    public class UDEC_ConsumableLightSourceProperties : IScribedPart
    {
        public int Fuel = 5000;

        public bool InHand;

        [Copy(Exclude = true)]
        public GameObject LastThrower;

        public string LightSound;
        public string ExtinguishSound;

        public int FrameOffset;

        public bool ChangeColorString;
        public bool ChangeDetailColor;

        public bool LiquidExtinguishes = true;

        public string LitTile;
        public string LitDetail;

        public string UnlitTile;
        public string UnlitDetail;

        public string LitAdjective = "lit";

        [NonSerialized]
        [Copy(CopyType.Populate)]
        public Dictionary<int, string> LitTags;

        [NonSerialized]
        [Copy(CopyType.Populate)]
        public Dictionary<int, string> UnlitTags;

        public string BurnoutMessage = "=object.t's= =subject.name= burns out!";

        [NonSerialized]
        [Copy(CopyType.Populate)]
        public List<string> FlickerColors;
        public char FlickerDefault;

        private LightSource _LightSource;
        private LightSource LightSource => _LightSource ??= ParentObject.GetPart<LightSource>();

        public override void Write(GameObject Basis, SerializationWriter Writer)
        {
            GameObject.Validate(ref LastThrower);
            base.Write(Basis, Writer);

            Writer.WriteOptimized(LitTags?.Count ?? -1);
            foreach ((var threshold, var tag) in LitTags.IteratorSafe())
            {
                Writer.WriteOptimized(threshold);
                Writer.WriteOptimized(tag);
            }

            Writer.WriteOptimized(UnlitTags?.Count ?? -1);
            foreach ((var threshold, var tag) in UnlitTags.IteratorSafe())
            {
                Writer.WriteOptimized(threshold);
                Writer.WriteOptimized(tag);
            }

            Writer.WriteOptimized(FlickerColors?.Count ?? -1);
            foreach (var color in FlickerColors.IteratorSafe())
                Writer.WriteOptimized(color);
        }

        public override void Read(GameObject Basis, SerializationReader Reader)
        {
            base.Read(Basis, Reader);

            var litTagsCount = Reader.ReadOptimizedInt32();
            if (litTagsCount >= 0)
            {
                LitTags = new(litTagsCount);
                for (int i = 0; i < litTagsCount; i++)
                    LitTags[Reader.ReadOptimizedInt32()] = Reader.ReadOptimizedString();
            }

            var unlitTagsCount = Reader.ReadOptimizedInt32();
            if (unlitTagsCount >= 0)
            {
                UnlitTags = new(unlitTagsCount);
                for (int i = 0; i < unlitTagsCount; i++)
                    UnlitTags[Reader.ReadOptimizedInt32()] = Reader.ReadOptimizedString();
            }

            var flickerColorsCount = Reader.ReadOptimizedInt32();
            if (flickerColorsCount >= 0)
            {
                FlickerColors = new(flickerColorsCount);
                for (int i = 0; i < flickerColorsCount; i++)
                    FlickerColors.Add(Reader.ReadOptimizedString());
            }
        }

        public override bool SameAs(IPart p)
        {
            if (p is not UDEC_ConsumableLightSourceProperties lightSourceProps)
                return false;

            if (Fuel != lightSourceProps.Fuel)
                return false;

            if (InHand != lightSourceProps.InHand)
                return false;

            if (LastThrower != lightSourceProps.LastThrower)
                return false;

            if (LightSound != lightSourceProps.LightSound)
                return false;

            if (ChangeColorString != lightSourceProps.ChangeColorString)
                return false;

            if (ChangeDetailColor != lightSourceProps.ChangeDetailColor)
                return false;

            if (LiquidExtinguishes != lightSourceProps.LiquidExtinguishes)
                return false;

            if (LitTile != lightSourceProps.LitTile)
                return false;

            if (LitDetail != lightSourceProps.LitDetail)
                return false;

            if (UnlitTile != lightSourceProps.UnlitTile)
                return false;

            if (UnlitDetail != lightSourceProps.UnlitDetail)
                return false;

            if (BurnoutMessage != lightSourceProps.BurnoutMessage)
                return false;

            if (FlickerDefault != lightSourceProps.FlickerDefault)
                return false;

            if (FlickerColors?.Count != lightSourceProps.FlickerColors?.Count)
                return false;

            if (LitTags?.Count != lightSourceProps.LitTags?.Count)
                return false;

            if (UnlitTags?.Count != lightSourceProps.UnlitTags?.Count)
                return false;

            for (int i = 0; i < FlickerColors.Count; i++)
                if (FlickerColors[i] != lightSourceProps.FlickerColors[i])
                    return false;

            foreach (var key in LitTags.Keys)
                if (!lightSourceProps.LitTags.TryGetValue(key, out string otherLitTag)
                    || LitTags[key] != otherLitTag)
                    return false;

            foreach (var key in UnlitTags.Keys)
                if (!lightSourceProps.UnlitTags.TryGetValue(key, out string otherUnlitTag)
                    || UnlitTags[key] != otherUnlitTag)
                    return false;

            return base.SameAs(lightSourceProps);
        }

        public override bool WantEvent(int ID, int cascade)
            => base.WantEvent(ID, cascade)
            || ID == EndTurnEvent.ID
            || ID == AddedToInventoryEvent.ID
            || ID == EquippedEvent.ID
            || ID == UnequippedEvent.ID
            || ID == GetInventoryActionsEvent.ID
            || ID == InventoryActionEvent.ID
            || ID == CanSmartUseEvent.ID
            || ID == CommandSmartUseEvent.ID
            || ID == GetDisplayNameEvent.ID
            || ID == EnteredCellEvent.ID
            || ID == AfterThrownEvent.ID
            || ID == RadiatesHeatEvent.ID
            || ID == SuspendingEvent.ID
            || (LiquidExtinguishes && ID == EffectAppliedEvent.ID)
            || ID == GetDebugInternalsEvent.ID
            ;

        public override bool HandleEvent(AddedToInventoryEvent E)
        {
            Extinguish();
            InHand = false;
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(AfterThrownEvent E)
        {
            LastThrower = E.Actor;
            InHand = false;
            if (!IsUnlightableBecauseOfSubmersion()
                && !IsUnlightableBecauseOfLiquidCovering())
                Light();

            return base.HandleEvent(E);
        }

        public override bool HandleEvent(EnteredCellEvent E)
        {
            if (LiquidExtinguishes
                && LightSource?.Lit is true
                && IsUnlightableBecauseOfSubmersion(E.Cell))
                Extinguish();

            return base.HandleEvent(E);
        }

        public override bool HandleEvent(EffectAppliedEvent E)
        {
            if (LiquidExtinguishes
                && LightSource?.Lit is true
                && E.Effect is LiquidCovered fX
                && IsUnlightableBecauseOfLiquidCovering(fX))
                Extinguish();

            return base.HandleEvent(E);
        }

        public override bool HandleEvent(RadiatesHeatEvent E)
            => !LightSource.Lit
            && base.HandleEvent(E)
            ;

        public override bool HandleEvent(GetDisplayNameEvent E)
        {
            if (!ParentObject.HasPart<Flame>())
            {
                if (LightSource.Lit)
                {
                    if (!LitAdjective.IsNullOrEmpty())
                        E.AddAdjective(_S("UDEC_RuinsWilds ConsumableLightSource Display Name - Adjective", LitAdjective, -40, out int litOrder), litOrder);

                    if (GetLitTag(out int tagOrder) is string litTag)
                        E.AddTag(litTag, tagOrder);
                }
                else
                {
                    if (GetUnlitTag(out int tagOrder) is string unlitTag)
                        E.AddTag(unlitTag, tagOrder);
                }
            }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(SuspendingEvent E)
        {
            LastThrower = null;
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(EquippedEvent E)
        {
            if (E.Part?.Type == "Hand")
            {
                if (!IsUnlightableBecauseOfLiquidCovering())
                    Light();
                InHand = true;
            }
            else
            {
                Extinguish();
                InHand = false;
            }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(UnequippedEvent E)
        {
            InHand = false;
            Extinguish();
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(EndTurnEvent E)
        {
            GameObject.Validate(ref LastThrower);
            var equipped = ParentObject.Equipped;

            if (equipped?.OnWorldMap() is true)
                return true;

            if (Options.AutoTorch
                && InHand
                && equipped?.IsPlayer() is true)
            {
                if (LightSource.Lit)
                {
                    if (equipped.IsUnderSky()
                        && IsDay())
                        Extinguish();
                }
                else
                if (!IsUnlightableBecauseOfLiquidCovering())
                {
                    if ((equipped.IsUnderSky()
                            && IsNight())
                        || equipped?.CurrentZone?.Z > 10)
                        Light();
                }
            }
            if (LightSource.Lit)
            {
                if (Fuel > 0)
                    Fuel--;

                if (Fuel <= 0)
                {
                    Fuel = 0;
                    Extinguish();
                    if (equipped?.IsPlayer() is true
                        && !BurnoutMessage.IsNullOrEmpty())
                    {
                        AddPlayerMessage(_T("UDEC_RuinsWilds Generic Burnout MessageLog", BurnoutMessage)
                            .SetObject(ParentObject.Holder)
                            .SetSubject(ParentObject)
                            .ToString());
                        AutoAct.Interrupt();
                    }
                    ParentObject.Destroy(null, Silent: true);
                }
                else
                {
                    if (ParentObject.CurrentCell is Cell currentCell)
                    {
                        int phase = ParentObject.GetPhase();
                        foreach (var physicalObjects in currentCell.GetObjectsWithPartReadonly("Physics"))
                        {
                            if (physicalObjects == ParentObject)
                                continue;

                            if (physicalObjects.Physics.Temperature < 400
                                && Stat.Random(1, 4) == 1)
                                physicalObjects.TemperatureChange(
                                    Amount: ParentObject.Physics.IsReal ? 400 : 100,
                                    Actor: LastThrower,
                                    Phase: phase);
                        }

                        if (ParentObject.Physics.IsReal
                            && 8.in100())
                            ParentObject.Smoke();
                    }
                }
            }
            return base.HandleEvent(E);
        }

        private bool IsAdjancetToActor(GameObject Actor)
            => ParentObject.CurrentCell != null
            && Actor?.CurrentCell is Cell actorCell
            && ParentObject.CurrentCell.GetAdjacentCells().Contains(actorCell)
            ;

        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if ((InHand
                    && ParentObject.Equipped != null)
                || (!InHand
                    && ParentObject.Holder == null
                    && IsAdjancetToActor(E.Actor)))
            {
                if (LightSource.Lit)
                    E.AddXMLAction("TorchExtinguish");
                else
                    E.AddXMLAction("TorchLight");
            }
            return base.HandleEvent(E);
        }

        public bool AttemptLight(GameObject Actor)
        {
            if (!Actor.CheckFrozen(Telepathic: false, Telekinetic: true))
                return false;

            if (IsUnlightableBecauseOfLiquidCovering())
                return Actor.Fail(_T("UDEC_RuinsWilds ConsumableLightSource Light Fail (covered)", "You cannot light =object.the.name= because of the liquid =object.it.is= covered in.").SetSubject(Actor).SetObject(ParentObject)
                    .ToString());

            if (IsUnlightableBecauseOfSubmersion())
                return Actor.Fail(_T("UDEC_RuinsWilds ConsumableLightSource Light Fail (submerged)", "You cannot light =object.the.name= because of the liquid =object.it.is= submerged in.").SetSubject(Actor).SetObject(ParentObject)
                    .ToString());

            Actor.UseEnergy(1000);
            Light();
            return true;
        }

        public bool AttemptExtinguish(GameObject Actor)
        {
            if (!Actor.CheckFrozen(Telepathic: false, Telekinetic: true))
                return false;

            Actor.UseEnergy(1000);
            Extinguish();
            return true;
        }

        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command == "TorchLight")
            {
                if (AttemptLight(E.Actor))
                    E.RequestInterfaceExit();
            }
            else
            if (E.Command == "TorchExtinguish")
            {
                if (AttemptExtinguish(E.Actor))
                    E.RequestInterfaceExit();
            }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(CanSmartUseEvent E)
        {
            if (!InHand
                && ParentObject.Holder == null
                && IsAdjancetToActor(E.Actor))
                return false; // this is one of those "false means yes" events.

            return base.HandleEvent(E);
        }

        public override bool HandleEvent(CommandSmartUseEvent E)
        {
            if (!LightSource.Lit)
            {
                if (AttemptLight(E.Actor))
                    E.RequestInterfaceExit();
            }
            else
            {
                if (AttemptExtinguish(E.Actor))
                    E.RequestInterfaceExit();
            }

            return base.HandleEvent(E);
        }

        public override bool HandleEvent(GetDebugInternalsEvent E)
        {
            E.AddEntry(this, nameof(Fuel), Fuel);
            E.AddEntry(this, nameof(InHand), InHand);
            E.AddEntry(this, nameof(LastThrower), LastThrower?.DebugName);
            E.AddEntry(this, nameof(LightSound), LightSound);
            E.AddEntry(this, nameof(FrameOffset), FrameOffset);
            E.AddEntry(this, nameof(ChangeColorString), ChangeColorString);
            E.AddEntry(this, nameof(ChangeDetailColor), ChangeDetailColor);
            E.AddEntry(this, nameof(LiquidExtinguishes), LiquidExtinguishes);
            E.AddEntry(this, nameof(LitTile), LitTile);
            E.AddEntry(this, nameof(LitDetail), LitDetail);
            E.AddEntry(this, nameof(UnlitTile), UnlitTile);
            E.AddEntry(this, nameof(UnlitDetail), UnlitDetail);
            E.AddEntry(this, nameof(LitTags), LitTags?.Aggregate((string)null, KeyValuePairNewLineAggregator) ?? "empty");
            E.AddEntry(this, nameof(UnlitTags), UnlitTags?.Aggregate((string)null, KeyValuePairNewLineAggregator) ?? "empty");
            E.AddEntry(this, nameof(BurnoutMessage), BurnoutMessage);
            E.AddEntry(this, nameof(FlickerColors), FlickerColors?.Aggregate((string)null, ListCommaAggregator) ?? "empty");
            E.AddEntry(this, nameof(FlickerDefault), FlickerDefault.ToString());
            return base.HandleEvent(E);
            static string KeyValuePairNewLineAggregator<TKey, TValue>(string Accumulator, KeyValuePair<TKey, TValue> Next)
                => Accumulator + (!Accumulator.IsNullOrEmpty() ? "\n" : null) + $"{Next.Key}: {Next.Value}"
                ;
            static string ListCommaAggregator<T>(string Accumulator, T Next)
                => Accumulator + (!Accumulator.IsNullOrEmpty() ? "," : null) + $"{Next}"
                ;
        }

        public void Light()
        {
            if (Fuel <= 0)
                return;

            if (!LightSound.IsNullOrEmpty())
                PlayWorldSound(LightSound);

            LightSource.Lit = true;

            if (!LitTile.IsNullOrEmpty())
                ParentObject.Render.Tile = LitTile;

            if (!LitDetail.IsNullOrEmpty())
                ParentObject.Render.DetailColor = LitDetail;
        }

        private string GetLitTag(out int order)
        {
            if (LitTags.GetHighestAtOrBelowThreshold(Fuel) is string tag)
                return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (lit)", tag, -40, out order);

            foreach ((int fuelThreshold, string tagValue) in LitTags.IteratorSafe())
                if (Fuel >= fuelThreshold)
                    return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (lit)", tagValue, -40, out order);

            order = 0;
            return null;
        }

        private string GetUnlitTag(out int order)
        {
            if (UnlitTags.GetHighestAtOrBelowThreshold(Fuel) is string tag)
                return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (unlit)", tag, -40, out order);

            foreach ((int fuelThreshold, string tagValue) in UnlitTags.IteratorSafe())
                if (Fuel >= fuelThreshold)
                    return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (unlit)", tagValue, -40, out order);

            order = 0;
            return null;
        }

        public void Extinguish()
        {
            if (!ExtinguishSound.IsNullOrEmpty())
                PlayWorldSound(ExtinguishSound);

            LightSource.Lit = false;

            if (!UnlitTile.IsNullOrEmpty())
                ParentObject.Render.Tile = UnlitTile;

            if (!UnlitDetail.IsNullOrEmpty())
                ParentObject.Render.DetailColor = UnlitDetail;
        }

        public bool WantsColorChange()
            => ChangeColorString
            || ChangeDetailColor
            ;

        public override bool Render(RenderEvent E)
        {
            char c = FlickerDefault;
            if (WantsColorChange()
                && LightSource.Lit
                && !FlickerColors.IsNullOrEmpty())
            {
                double frame = (XRLCore.CurrentFrame + FrameOffset) % (20.0 * FlickerColors.Count); // double so that Math.Floor works
                // 20 frames per color works out to about the same rate as torches.
                // we could put this into its own field too and let the xml control it.

                if (!Options.DisableTextAnimationEffects)
                    FrameOffset += Stat.Random(1, 5);

                /*int d = (int)Math.Floor(60f / FlickerColors.Count);
                for (int i = 0; i < FlickerColors.Count; i++)
                    if (frame < (i + 1) * d)
                        c = FlickerColors[i][0];*/

                // this creates a flicker effect, feel free to deconstruct it and adjust the above if needed
                var index = (int)Math.Floor(frame / 20.0);
                c = FlickerColors[index][0]; // string are arrays (char[]), [0] on a string gives you the first char.
                // UnityEngine.Debug.Log($"frame: {frame}/{(20.0 * FlickerColors.Count)}, index: {index}/{FlickerColors.Count - 1}");
                // The above was just so I could reason out the math.
            }
            if (WantsColorChange()
                && LightSource.Lit)
            {
                if (ChangeColorString
                    || (ChangeDetailColor
                        && !Options.UseTiles))
                    E.ColorString = ColorUtility.GetColorString(c);

                if (ChangeDetailColor)
                    E.DetailColor = c.GetString();
            }
            return true;
        }

        public bool IsUnlightableBecauseOfSubmersion(Cell Cell = null)
            => LiquidExtinguishes
            && (Cell ?? ParentObject.CurrentCell)?.HasWadingDepthLiquid() is true
            ;

        public bool IsUnlightableBecauseOfLiquidCovering(LiquidCovered FX = null)
            => LiquidExtinguishes
            && (FX ?? ParentObject.GetEffect<LiquidCovered>())?.Liquid is LiquidVolume liquid
            && liquid.GetLiquidCombustibility() < 30
            && liquid.GetLiquidTemperature() < 100
            ;
    }

}
