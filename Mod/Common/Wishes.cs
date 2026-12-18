using System;
using System.Collections.Generic;
using System.Text;

using XRL;
using XRL.Wish;

namespace UDEC_DLC_RuinsWilds.Mod
{
    [HasWishCommand]
    public static class Wishes
    {
        /*[WishCommand("gimme da rings")]
        public static bool GimmeDaRingsWish()
        {
            try
            {
                The.Player.ReceiveObject("UD Gold Ring", 4, BonusModChance: 0, SetModNumber: 0);
                The.Player.ReceiveObject("Carbide Cestus", 4, BonusModChance: 0, SetModNumber: 0);
                return true;
            }
            catch (Exception x)
            {
                ModManager.GetMod(typeof(Wishes).Assembly).Error($"{nameof(GimmeDaRingsWish)} failed: {x}");
                return false;
            }
        }*/
    }
}
