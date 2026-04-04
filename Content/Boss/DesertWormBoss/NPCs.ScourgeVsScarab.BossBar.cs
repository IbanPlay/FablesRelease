using CalamityFables.Content.Buffs;
using CalamityFables.Content.Items.DesertScourgeDrops;
using CalamityFables.Content.Tiles.Graves;
using CalamityFables.Content.Tiles.MusicBox;
using MonoMod.RuntimeDetour;
using ReLogic.Utilities;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.Events;
using Terraria.GameContent.ItemDropRules;
using Terraria.GameContent.UI.BigProgressBar;
using Terraria.Localization;

namespace CalamityFables.Content.Boss.DesertWormBoss
{
    public class ScourgeVsScarabBossBar : ModBossBar
    {
        public override void Load()
        {
            On_BigProgressBarSystem.TryTracking += StopTracking;
        }

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_currentBar")]
        private extern static ref IBigProgressBar GetCurrentBar(BigProgressBarSystem progressBar);

        private bool StopTracking(On_BigProgressBarSystem.orig_TryTracking orig, BigProgressBarSystem self, int npcIndex)
        {
            //Can't defocus from a scarab VS scourge boss bar by hitting either scarab or scourge
            if (npcIndex >= 0 && npcIndex < Main.maxNPCs && CalamityFables.SpiritEnabled && (Main.npc[npcIndex].type == ScourgeVsScarab.ScarabType || Main.npc[npcIndex].type == ScourgeVsScarab.ScourgeType))
            {
                if (GetCurrentBar(self) is ScourgeVsScarabBossBar)
                    return false;
            }

            return orig(self, npcIndex);
        }

        public override bool PreDraw(SpriteBatch spriteBatch, NPC npc, ref BossBarDrawParams drawParams)
        {
            if (npc.ModNPC is ScourgeVsScarab versus)
            {
                drawParams.BarCenter += Main.rand.NextVector2Circular(8f, 8f) * versus.BigAttackShake;

                if (versus.BossBarShakeTracker != null)
                    drawParams.BarCenter += versus.BossBarShakeTracker.value;
                
                var icon = AssetDirectory.CommonTextures.InvisibleTexture.Value;
                drawParams.IconTexture = icon;
                drawParams.IconFrame = icon.Frame();

                drawParams.BarColor = Color.Lerp(Color.White, Color.Red with { A = 0}, Math.Min(1, MathF.Pow(versus.BigAttackShake, 0.4f)));

                if (versus.CurrentState == ScourgeVsScarab.AIState.DeathAnim)
                    drawParams.BarColor = Color.DarkGray;

                return true;
            }

            return false;
        }

        public override void PostDraw(SpriteBatch spriteBatch, NPC npc, BossBarDrawParams drawParams)
        {
            if (npc.ModNPC is not ScourgeVsScarab versus)
                return;

            int scarabHeadSlot = NPCHeadLoader.GetBossHeadSlot("SpiritReforged/Content/Desert/ScarabBoss/Boss/Scarabeus_Head_Boss2");
            int scourgeHeadSlot = NPCID.Sets.BossHeadTextures[ScourgeVsScarab.ScourgeType];

            Texture2D scarabHeadTex = TextureAssets.NpcHeadBoss[scarabHeadSlot].Value;
            Rectangle scarabFrame = scarabHeadTex.Frame();
            Texture2D scourgeHeadTex = TextureAssets.NpcHeadBoss[scourgeHeadSlot].Value;
            Rectangle scourgeFrame = scourgeHeadTex.Frame();

            //Draw the little circular bubble in which the portrait is contained on scarab's side
            Vector2 barSize = new Vector2(456, 58);
            Rectangle barPosition = Utils.CenteredRectangle(drawParams.BarCenter, barSize);
            Vector2 iconDrawPosition = barPosition.TopRight();
            iconDrawPosition += new Vector2(-4, 4);
            Rectangle portraitCircleFrame = new Rectangle(0, 10, 34, 46);
            Color barColor = Color.White;
            spriteBatch.Draw(drawParams.BarTexture, iconDrawPosition, portraitCircleFrame, barColor, 0f, Vector2.Zero, 1f, SpriteEffects.FlipHorizontally, 0f);

            Vector2 bossIconShake = Main.rand.NextVector2Circular(24f, 24f) * versus.BigAttackShake;
            Vector2 scarabShake = versus.BigAttackHitScourge ? Vector2.Zero : bossIconShake;
            Vector2 scourgeShake = !versus.BigAttackHitScourge ? Vector2.Zero : bossIconShake;
            float scourgeTilt = versus.BigAttackHitScourge ? versus.BigAttackShake : 0f;
            float scarabTilt = !versus.BigAttackHitScourge ? versus.BigAttackShake : 0f;


            spriteBatch.Draw(scarabHeadTex, iconDrawPosition + new Vector2(17, 23) + scarabShake, scarabFrame, Color.White, scarabTilt * 0.5f, scarabFrame.Size() / 2, 1f + scarabTilt, 0, 0);
            spriteBatch.Draw(scourgeHeadTex, iconDrawPosition + new Vector2(17 - 484 , 27) + scourgeShake, scourgeFrame, Color.White, scourgeTilt * -0.5f, scourgeFrame.Size() / 2, 1f + scourgeTilt, 0, 0);
        }
    }
}
