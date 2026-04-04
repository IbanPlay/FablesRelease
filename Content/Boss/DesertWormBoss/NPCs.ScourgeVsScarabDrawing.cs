using CalamityFables.Content.Buffs;
using CalamityFables.Content.Items.BurntDesert;
using CalamityFables.Content.Items.DesertScourgeDrops;
using CalamityFables.Content.Tiles.Graves;
using CalamityFables.Content.Tiles.MusicBox;
using MonoMod.RuntimeDetour;
using ReLogic.Utilities;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Xml;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.Events;
using Terraria.GameContent.ItemDropRules;
using Terraria.Graphics.Shaders;
using Terraria.Localization;

namespace CalamityFables.Content.Boss.DesertWormBoss
{
    public partial class ScourgeVsScarab : ModNPC
    {
        /*
        public Vector2 GoDownToFloorPos(Vector2 position)
        {
            int x = (int)(position.X / 16);
            int y = (int)(position.Y / 16);

            Tile tile = Framing.GetTileSafely(x, y);

            if (tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] && !TileID.Sets.Platforms[tile.TileType])
                {
                Tile tileBelow = Framing.GetTileSafely(x, y - j + 1);
                if (!tileBelow.HasTile || !Main.tileSolid[tileBelow.TileType] || Main.tileSolidTop[tileBelow.TileType])
                    continue;

                CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "doDigRumbleVFX", new Rectangle((int)(rumbleOrigin.X - rumbleWidth / 2), (y - j + 1) * 16, (int)rumbleWidth, 2), doTileWave);
                break;
            }


            for (int j = 0; j < 100; j++)
            {
                tile = Framing.GetTileSafely(x, y + j);
                if (!tile.HasUnactuatedTile || !Main.tileSolid[tile.TileType] || TileID.Sets.Platforms[tile.TileType]) && (tile.WallType == 0 || Main.wallHouse[tile.WallType]))
                {
                    Tile tileBelow = Framing.GetTileSafely(x, y - j + 1);
                    if (!tileBelow.HasTile || !Main.tileSolid[tileBelow.TileType] || Main.tileSolidTop[tileBelow.TileType])
                        continue;

                    CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "doDigRumbleVFX", new Rectangle((int)(rumbleOrigin.X - rumbleWidth / 2), (y - j + 1) * 16, (int)rumbleWidth, 2), doTileWave);
                    break;
                }
            }
        }
        */

        public void SandRumbles(Vector2 rumbleOrigin, float rumbleWidth, int maxSurfaceDist = 100, bool doTileWave = false)
        {
            int x = (int)(rumbleOrigin.X / 16);
            int y = (int)(rumbleOrigin.Y / 16);

            for (int j = 0; j < maxSurfaceDist; j++)
            {
                Tile tile = Framing.GetTileSafely(x, y - j);
                if ((!tile.HasUnactuatedTile || !Main.tileSolid[tile.TileType] || TileID.Sets.Platforms[tile.TileType]) && (tile.WallType == 0 || Main.wallHouse[tile.WallType]))
                {
                    Tile tileBelow = Framing.GetTileSafely(x, y - j + 1);
                    if (!tileBelow.HasTile || !Main.tileSolid[tileBelow.TileType] || Main.tileSolidTop[tileBelow.TileType])
                        continue;

                    CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "doDigRumbleVFX", new Rectangle((int)(rumbleOrigin.X - rumbleWidth /2), (y - j + 1) * 16, (int)rumbleWidth, 2) , doTileWave);
                    break;
                }
            }
        }

        public bool ShouldScarabBeElectrified => ScarabElectrificationOpacity > 0f;

        public float ScarabElectrificationOpacity
        {
            get
            {
                if (CurrentState == AIState.ElectrolungeWithScarab && ExtraMemory >= 1)
                {
                    //No electrification before scourge properly peeks out of the ground
                    if ((int)(Scourge.ai[0] / 10) == (int)ScourgeAIState.ElectroLunge / 10 && Scourge.ai[0] < (int)ScourgeAIState.ElectroLunge_Peek)
                        return 0f;

                    //Held in scourge's jaws
                    float effectOpacity = 0.5f;

                    //Jaws opening up
                    if (Scourge.ai[0] == (int)ScourgeAIState.ElectroLunge_Peek)
                        effectOpacity *= FablesUtils.SineInOutEasing(Scourge.ai[1]);

                    //After emerging out of the ground
                    if (CurrentState == AIState.ElectrolungeWithScarab && ExtraMemory >= 3)
                        effectOpacity = 1f;

                    return effectOpacity;
                }
                if (CurrentState == AIState.DeathAnim && Scourge.active)
                {
                    return (Scourge.ModNPC as DesertScourge).DuoFightDeathAnimElectrocutionOpacity;
                }


                return scarabLingeringElectricGlow;
            }
        }

        private float ScarabZapTime = 0f;

        public Effect SetupElectrificationShader(Texture2D texture, Rectangle frame, int uniqueID)
        {
            float effectOpacity = ScarabElectrificationOpacity;
            float zapping = ScarabZapTime > 0 ? 1 : 0;

            return GetElectrificationShader(texture, frame, uniqueID, effectOpacity, zapping);
        }

        public static Effect GetElectrificationShader(Texture2D texture, Rectangle frame, int uniqueID, float opacity, float zapBoost)
        {
            //Taken from stormlion code
            var shader = GameShaders.Armor.GetShaderFromItemId(ModContent.ItemType<Electrocells>());
            Effect effect = shader.Shader;

            effect.Parameters["uColor"].SetValue(new Color(101, 241, 209));
            effect.Parameters["uSecondaryColor"].SetValue(new Color(177, 237, 59));
            effect.Parameters["uImageSize0"].SetValue(texture.Size());
            effect.Parameters["uSourceRect"].SetValue(new Vector4(frame.X, frame.Y, frame.Width, frame.Height));
            Main.instance.GraphicsDevice.Textures[1] = AssetDirectory.NoiseTextures.RGB.Value;
            effect.Parameters["uImageSize1"].SetValue(AssetDirectory.NoiseTextures.RGB.Size());
            effect.Parameters["uSaturation"].SetValue(uniqueID);
            effect.Parameters["uTime"].SetValue(Main.GlobalTimeWrappedHourly);

            //Gotta do that for the point sampling
            effect.Parameters["rgbNoise"]?.SetValue(AssetDirectory.NoiseTextures.RGB.Value);
            float electricity = Math.Abs((float)Math.Sin(Main.GlobalTimeWrappedHourly));
            effect.Parameters["glowStrenght"]?.SetValue(electricity + zapBoost);

            float displaceDir = (float)Math.Sin(Main.GlobalTimeWrappedHourly);
            effect.Parameters["displaceStrenght"]?.SetValue(Math.Abs(displaceDir) + zapBoost * 0.5f);

            effect.Parameters["uOpacity"]?.SetValue(MathF.Pow(opacity, 0.25f));
            return effect;
        }

        public void ShakeBossBar(bool hitScourge, float shakeValue = 1f)
        {
            if (shakeValue == 0)
                return;

            if (shakeValue < BigAttackShake)
                return;

            BossBarShakeTracker ??= new DampedVelocityTracker(0.3f, 0.06f, 3f);
            BigAttackHitScourge = hitScourge;
            BigAttackShake = shakeValue;
            BossBarShakeTracker.value = Vector2.UnitX.RotatedByRandom(0.1f) * 35f * (BigAttackHitScourge ? -1 : 1);
            BossBarShakeTracker.velocity = BossBarShakeTracker.value * 0.36f;
        }

        public void ManageBossbarShake()
        {
            BigAttackShake = MathHelper.Lerp(BigAttackShake, 0f, 0.1f);

            //Fade faster near the end
            if (BigAttackShake < 0.5)
                BigAttackShake = MathHelper.Lerp(BigAttackShake, 0f, 0.3f);

            if (BigAttackShake < 0.01f)
                BigAttackShake = 0f;

            BossBarShakeTracker ??= new DampedVelocityTracker(0.3f, 0.06f, 3f);
            BossBarShakeTracker.Update(Vector2.Zero);
        }

        public void DoIntroCard()
        {
            if (!FablesConfig.Instance.BossIntroCardsActivated)
                return;

            BossIntroScreens.currentCard = new BossIntroCard("ScourgeVsScarab", (int)(1.9f * 60), NPC.Center.X < Main.LocalPlayer.Center.X,

                Color.GreenYellow * 0.4f,
                Color.Lerp(Color.Goldenrod, Color.LightGray, 0.4f) * 0.8f,
                Color.DarkRed,
                Color.Coral * 0.7f
                )
            {
                music = new MusicTrackInfo("Sunbolt Showdown", "Sbubby")
            };
        }

        #region Boss Checklist shit
        private void AddToChecklist(Mod bossChecklist)
        {
            CalamityFables.SpiritReforged.TryFind("ScarabAltarItem", out ModItem altarItem);
            if (altarItem == null)
                return;

            var collectibleDrops = new List<int>()
                {
                    RelicType, TrophyType, ModContent.ItemType<ScourgeVsScarabMusicBoxItem>()
                };


            bossChecklist.Call("LogBoss", Mod, nameof(ScourgeVsScarab),
                2.999f, //After eye & all other post eye pre EoW bosses
                () => WorldProgressionSystem.DefeatedScourgeVsScarab,
                Type,
                new Dictionary<string, object>()
                {
                    ["spawnInfo"] = Language.GetText("Mods.CalamityFables.Compat.BossChecklist.ScourgeVsScarab.SpawnInfo")
                    .WithFormatArgs(ModContent.ItemType<StormlionLarvaItem>(), ModContent.ItemType<DeadStormlionLarvaItem>(), ModContent.ItemType<BucketOfLarvae>(), altarItem.Type),
                    ["despawnMessage"] = Language.GetText("Mods.CalamityFables.Compat.BossChecklist.ScourgeVsScarab.Despawn"),
                    ["collectibles"] = collectibleDrops,
                    ["availability"] = () => true || WorldProgressionSystem.DefeatedScourgeVsScarab,
                    ["spawnItems"] = new List<int>() { ModContent.ItemType<StormlionLarvaItem>(), ModContent.ItemType<DeadStormlionLarvaItem>(), ModContent.ItemType<BucketOfLarvae>(), altarItem.Type },
                    ["customPortrait"] = DrawBossChecklistPortrait
                });
        }


        private static Asset<Texture2D> bossChecklistPortrait;
        public static void DrawBossChecklistPortrait(SpriteBatch spriteBatch, Rectangle rect, Color color)
        {
            bossChecklistPortrait ??= ModContent.Request<Texture2D>(AssetDirectory.DesertScourge + "ScourgeVsScarabBossChecklist");
            Texture2D tex = bossChecklistPortrait.Value;
            Vector2 drawPos = new Vector2(rect.Center.X, rect.Center.Y);
            spriteBatch.Draw(tex, drawPos, null, color, 0, tex.Size() / 2f, 1f, 0, 0);
        }
        #endregion
    }
}
