using System;
using System.Collections.Generic;
using ConsoleLib.Console;
using XRL.Core;
using XRL.Formatting;
using XRL.Rules;
using XRL.UI;
using XRL.World.Capabilities;
using XRL.World.Effects;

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

        public Dictionary<int, string> LitTags;
        public Dictionary<int, string> UnlitTags;

        public string BurnoutMessage = "=object.t's= =subject.name= burns out!";

        public List<char> FlickerColors;
        public char FlickerDefault;

        private LightSource _pLight;

        private LightSource pLight => _pLight ?? (_pLight = ParentObject.GetPart<LightSource>());

        public override void Write(GameObject Basis, SerializationWriter Writer)
        {
            GameObject.Validate(ref LastThrower);
            base.Write(Basis, Writer);
        }

        public override bool SameAs(IPart p)
        {
            UDEC_ConsumableLightSourceProperties UDEC_ConsumableLightSourceProperties = p as UDEC_ConsumableLightSourceProperties;
            if (UDEC_ConsumableLightSourceProperties.Fuel != Fuel)
            {
                return false;
            }
            if (UDEC_ConsumableLightSourceProperties.ChangeColorString != ChangeColorString)
            {
                return false;
            }
            if (UDEC_ConsumableLightSourceProperties.ChangeDetailColor != ChangeDetailColor)
            {
                return false;
            }
            if (UDEC_ConsumableLightSourceProperties.LiquidExtinguishes != LiquidExtinguishes)
            {
                return false;
            }
            return base.SameAs(p);
        }

        public override bool WantEvent(int ID, int cascade)
        {
            if (!base.WantEvent(ID, cascade) && ID != AddedToInventoryEvent.ID && ID != AfterThrownEvent.ID && (ID != EffectAppliedEvent.ID || !LiquidExtinguishes) && ID != SingletonEvent<EndTurnEvent>.ID && ID != EquippedEvent.ID && (ID != EnteredCellEvent.ID || !LiquidExtinguishes) && ID != PooledEvent<GetDisplayNameEvent>.ID && ID != GetInventoryActionsEvent.ID && ID != InventoryActionEvent.ID && ID != SingletonEvent<RadiatesHeatEvent>.ID && ID != SuspendingEvent.ID)
            {
                return ID == UnequippedEvent.ID;
            }
            return true;
        }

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
            if (!IsUnlightableBecauseOfSubmersion() && !IsUnlightableBecauseOfLiquidCovering())
            {
                Light();
            }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(EnteredCellEvent E)
        {
            if (LiquidExtinguishes)
            {
                LightSource lightSource = pLight;
                if (lightSource != null && lightSource.Lit && IsUnlightableBecauseOfSubmersion(E.Cell))
                {
                    Extinguish();
                }
            }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(EffectAppliedEvent E)
        {
            if (LiquidExtinguishes && E.Effect is LiquidCovered fX)
            {
                LightSource lightSource = pLight;
                if (lightSource != null && lightSource.Lit && IsUnlightableBecauseOfLiquidCovering(fX))
                {
                    Extinguish();
                }
            }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(RadiatesHeatEvent E)
        {
            if (pLight.Lit)
            {
                return false;
            }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(GetDisplayNameEvent E)
        {
            if (!ParentObject.HasPart<Flame>())
            {
                int order;
                if (pLight.Lit)
                {
                    E.AddAdjective(IComponent<GameObject>._S("UDEC_RuinsWilds ConsumableLightSource Display Name - Adjective", "lit", -40, out order), order);
                    E.AddTag(getLitTag(out order), order);
                }
                else
                {
                    E.AddTag(getUnlitTag(out order), order);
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
            if (E.Part != null && E.Part.Type == "Hand")
            {
                if (!IsUnlightableBecauseOfLiquidCovering())
                {
                    Light();
                }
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
            GameObject equipped = ParentObject.Equipped;
            if (equipped != null && equipped.OnWorldMap())
            {
                return true;
            }
            if (Options.AutoTorch && InHand)
            {
                if (pLight.Lit)
                {
                    if (equipped != null && equipped.IsPlayer() && equipped.IsUnderSky() && IsDay())
                    {
                        Extinguish();
                    }
                }
                else if (equipped != null && equipped.IsPlayer())
                {
                    if (equipped.IsUnderSky() && IsNight())
                    {
                        if (!IsUnlightableBecauseOfLiquidCovering())
                        {
                            Light();
                        }
                    }
                    else if (equipped.CurrentZone != null && equipped.CurrentZone.Z > 10 && !IsUnlightableBecauseOfLiquidCovering())
                    {
                        Light();
                    }
                }
            }
            if (pLight.Lit)
            {
                if (Fuel > 0)
                {
                    Fuel--;
                }
                if (Fuel <= 0)
                {
                    Extinguish();
                    if (equipped != null && equipped.IsPlayer() && !BurnoutMessage.IsNullOrEmpty())
                    {
                        AddPlayerMessage(_T("UDEC_RuinsWilds Generic Burnout MessageLog",BurnoutMessage).SetObject(ParentObject.Holder).SetSubject(ParentObject).ToString());
                        AutoAct.Interrupt();
                    }
                    ParentObject.Destroy(null, Silent: true);
                }
                else
                {
                    if (ParentObject.Physics.CurrentCell != null)
                    {
                        int phase = ParentObject.GetPhase();
                        foreach (GameObject item in ParentObject.CurrentCell.GetObjectsWithPartReadonly("Physics"))
                        {
                            if (item == ParentObject)
                            {
                                continue;
                            }
                            if (ParentObject.Physics.IsReal)
                            {
                                if (item.Physics.Temperature < 400 && Stat.Random(1, 4) == 1)
                                {
                                    item.TemperatureChange(400, LastThrower, Radiant: false, MinAmbient: false, MaxAmbient: false, IgnoreResistance: false, phase);
                                }
                            }
                            else if (item.Physics.Temperature < 400 && Stat.Random(1, 4) == 1)
                            {
                                item.TemperatureChange(100, LastThrower, Radiant: false, MinAmbient: false, MaxAmbient: false, IgnoreResistance: false, phase);
                            }
                        }
                    }
                    if (ParentObject.Physics.IsReal && ParentObject.CurrentCell != null && 8.in100())
                    {
                        ParentObject.Smoke();
                    }
                }
            }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if (InHand && ParentObject.Equipped != null)
            {
                if (pLight.Lit)
                {
                    E.AddXMLAction("TorchExtinguish");
                }
                else
                {
                    E.AddXMLAction("TorchLight");
                }
            }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command == "TorchLight")
            {
                if (!E.Actor.CheckFrozen(Telepathic: false, Telekinetic: true))
                {
                    return false;
                }
                if (IsUnlightableBecauseOfLiquidCovering())
                {
                    return E.Actor.Fail(IComponent<GameObject>._T("UDEC_RuinsWilds ConsumableLightSource Light Fail (covered)", "You cannot light =object.the.name= because of the liquid =object.it.is= covered in.").SetSubject(E.Actor).SetObject(ParentObject)
                        .ToString());
                }
                if (IsUnlightableBecauseOfSubmersion())
                {
                    return E.Actor.Fail(IComponent<GameObject>._T("UDEC_RuinsWilds ConsumableLightSource Light Fail (submerged)", "You cannot light =object.the.name= because of the liquid =object.it.is= submerged in.").SetSubject(E.Actor).SetObject(ParentObject)
                        .ToString());
                }
                E.Actor.UseEnergy(1000);
                Light();
            }
            else if (E.Command == "TorchExtinguish")
            {
                if (!E.Actor.CheckFrozen(Telepathic: false, Telekinetic: true))
                {
                    return false;
                }
                E.Actor.UseEnergy(1000);
                Extinguish();
            }
            return base.HandleEvent(E);
        }

        public void Light()
        {
            if (Fuel > 0)
            {
                PlayWorldSound(LightSound);
                pLight.Lit = true;
                ParentObject.Render.Tile = LitTile;
                ParentObject.Render.DetailColor = LitDetail;
            }
        }

        private string getLitTag(out int order)
        {
            //foreach(KeyValuePair<int, string> item in LitTags)
            //    if (Fuel >= item.Key)
            //        return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (lit)", item.Value, -40, out order);
            return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (lit)", "Some default value likely never seen", -40, out order);

            //foreach ((int fuelThreshold, string tagValue) in LitTags)
            //    if (Fuel >= fuelThreshold)
            //        return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (lit)", tagValue, -40, out order);
            //return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (lit)", "Some default value likely never seen", -40, out order);
        }

        private string getUnlitTag(out int order)
        {
            //foreach(KeyValuePair<int, string> item in UnlitTags)
            //    if (Fuel < item.Key)
            //        return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (unlit)", item.Value, -40, out order);
            return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (unlit)", "Some default value likely never seen", -40, out order);

            //foreach ((int fuelThreshold, string tagValue) in UnlitTags)
            //    if (Fuel >= fuelThreshold)
            //        return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (unlit)", tagValue, -40, out order);
            //return _S("UDEC_RuinsWilds ConsumableLightSource Display Name - Tag (unlit)", "Some default value likely never seen", -40, out order);
        }

        public void Extinguish()
        {
            PlayWorldSound(ExtinguishSound);
            pLight.Lit = false;
            ParentObject.Render.Tile = UnlitTile;
            ParentObject.Render.DetailColor = UnlitDetail;
        }

        public override bool Render(RenderEvent E)
        {
            if ((ChangeColorString || ChangeDetailColor) && pLight.Lit)
            {
                int num = (XRLCore.CurrentFrame + FrameOffset) % 60;
                if (!Options.DisableTextAnimationEffects)
                {
                    FrameOffset += Stat.Random(1, 5);
                }

                int d = 60 / FlickerColors.Count;
                char c = FlickerDefault;
                for (int i=0; i<FlickerColors.Count; i++)
                {
                    if (num < (i+1)*d)
                        c = FlickerColors[i];
                }

                /*
                char c = 'W';
                if (num < 15)
                {
                    c = 'R';
                }
                else if (num >= 30 && num < 45)
                {
                    c = 'r';
                }
                */

                if (ChangeColorString || (ChangeDetailColor && !Options.UseTiles))
                {
                    E.ColorString = ColorUtility.GetColorString(c);
                }
                if (ChangeDetailColor)
                {
                    E.DetailColor = c.GetString();
                }
            }
            return true;
        }

        public bool IsUnlightableBecauseOfSubmersion(Cell Cell = null)
        {
            if (!LiquidExtinguishes)
            {
                return false;
            }
            if (Cell == null)
            {
                Cell = ParentObject.CurrentCell;
            }
            return Cell?.HasWadingDepthLiquid() ?? false;
        }

        public bool IsUnlightableBecauseOfLiquidCovering(LiquidCovered FX = null)
        {
            if (!LiquidExtinguishes)
            {
                return false;
            }
            if (FX == null)
            {
                FX = ParentObject.GetEffect<LiquidCovered>();
            }
            if (FX?.Liquid != null && FX.Liquid.GetLiquidCombustibility() < 30 && FX.Liquid.GetLiquidTemperature() < 100)
            {
                return true;
            }
            return false;
        }
    }

}
