using CalamityFables.Content.Boss.DesertWormBoss;
using CalamityFables.Particles;
using System.Collections;
using static CalamityFables.Helpers.FablesUtils;

namespace CalamityFables.Content.Items.EarlyGameMisc
{
    public class DesertScourgeDelayedLightningStrike : ModProjectile
    {

        public const int START_TIMELEFT = 600;
        public const int LIGHTNINGBOLT_HEIGHT = 800;

        public Player PlayerTarget => Main.player[(int)Projectile.ai[0]];
        public ref float TelegraphTime => ref Projectile.ai[1];
        public ref float StandStillTime => ref Projectile.ai[2];
        public override string Texture => AssetDirectory.Invisible;

        public bool IsJustLingering => Projectile.penetrate <= -1;

        public override void SetStaticDefaults()
        {
        }

        public override void SetDefaults()
        {
            Projectile.width = 8;
            Projectile.height = 8;
            Projectile.friendly = false;
            Projectile.hostile = true;
            Projectile.timeLeft = START_TIMELEFT;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.extraUpdates = 0;
        }

        public override bool ShouldUpdatePosition() => false;
        public override bool? CanDamage() => Projectile.timeLeft < START_TIMELEFT - TelegraphTime && Projectile.timeLeft >= START_TIMELEFT - TelegraphTime - 17;

        public bool didThunderstrikeVFX = false;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            int boltWidth = 28;
            projHitbox = new Rectangle((int)(Projectile.Center.X - boltWidth / 2), (int)(Projectile.Center.Y - LIGHTNINGBOLT_HEIGHT), boltWidth, (int)LIGHTNINGBOLT_HEIGHT);
            return projHitbox.Intersects(targetHitbox);
        }

        public override void AI()
        {
            if (Projectile.timeLeft > START_TIMELEFT - TelegraphTime)
            {
                if (Projectile.timeLeft > START_TIMELEFT - TelegraphTime + StandStillTime)
                {
                    float aimStrength = Utils.GetLerpValue(START_TIMELEFT - TelegraphTime + StandStillTime, START_TIMELEFT, Projectile.timeLeft, true);
                    Projectile.position.X = MathHelper.Lerp(Projectile.position.X, PlayerTarget.Bottom.X, 0.88f * aimStrength) - 4;

                    int playerX = (int)(PlayerTarget.Center.X / 16);
                    int floorHeightAtX = (int)(PlayerTarget.Center.Y / 16);
                    for (int i = floorHeightAtX; i < floorHeightAtX + 50; i++)
                    {
                        Point playerTilePos = new Point(playerX, i);
                        Tile playerTile = Framing.GetTileSafely(playerTilePos);
                        if (playerTile.HasUnactuatedTile && Main.tileSolid[playerTile.TileType])
                            break;
                        floorHeightAtX++;
                    }

                    Projectile.position.Y = floorHeightAtX * 16 - 4;
                }

                if (Projectile.timeLeft < START_TIMELEFT - TelegraphTime + 30)
                {
                    int dustCount = Projectile.timeLeft < START_TIMELEFT - TelegraphTime + 8 ? 3 : Projectile.timeLeft < START_TIMELEFT - TelegraphTime + 18 ? 2 : 1;

                    for (int i = 0; i <= dustCount; i++)
                    {
                        Vector2 dustPos = Projectile.Center - Vector2.UnitY * LIGHTNINGBOLT_HEIGHT * Main.rand.NextFloat() + Main.rand.NextVector2Circular(6f, 6f);
                        Dust d = Dust.NewDustPerfect(dustPos, 206, Vector2.UnitY * Main.rand.NextFloat(1f, 5f), 200, Color.White, Main.rand.NextFloat(0.9f, 1.4f));
                        d.noLightEmittence = !Main.rand.NextBool(6);
                        d.noLight = true;
                    }
                }

                return;
            }
            else
            {
                if (!didThunderstrikeVFX)
                {
                    didThunderstrikeVFX = true;

                    //VFX and Sounds
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundDirectory.CommonSounds.ThunderStrike with { MaxInstances = 5, SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest }, Projectile.Center);
                        if (Main.IsItStorming)
                            Main.NewLightning();

                        CameraManager.Quake = Math.Min(CameraManager.Quake + 7, 30);

                        Particle thunder = new ThunderboltPrim(Projectile.Center - Vector2.UnitY * 800f, Projectile.Center, true, 4, 2);
                        ParticleHandler.SpawnParticle(thunder);
                    }

                    //Electrify surfaces
                    if (Main.expertMode)
                    {
                        int worldX = Math.Clamp((int)(Projectile.Center.X / 16), 0, Main.maxTilesX - 1);
                        int worldStartY = Math.Max(0, (int)((Projectile.Center.Y - LIGHTNINGBOLT_HEIGHT) / 16));
                        int worldEndY = Math.Min(Main.maxTilesY - 1, worldStartY + (int)(LIGHTNINGBOLT_HEIGHT / 16));

                        for (int j = worldStartY; j <= worldEndY; j++)
                        {
                            Tile tile = Main.tile[worldX, j];

                            bool shouldElectrify = tile.HasUnactuatedTile && (TileID.Sets.Platforms[tile.TileType] || tile.TileType != TileID.PlanterBox);
                            //Check water surface
                            if (!shouldElectrify && tile.LiquidAmount > 0)
                                shouldElectrify = Main.tile[worldX, j - 1].LiquidAmount <= 0;

                            if (shouldElectrify)
                            {
                                Vector2 projCenter = new Vector2(worldX, j) * 16 + Vector2.One * 8;
                                SoundEngine.PlaySound(DesertScourge.PlatformElectrificationSound with { Volume = 0.8f }, new Vector2(worldX, j));

                                if (Main.netMode != NetmodeID.MultiplayerClient)
                                {
                                    int projType = ModContent.ProjectileType<PlatformElectrification>();
                                    for (int i = -1; i <= 1; i += 2)
                                        Projectile.NewProjectile(Projectile.GetSource_FromAI(), projCenter, Vector2.UnitX * i, projType, DesertScourge.ElectroLunge_PlatformElectrificationDamage / 2, 0, Main.myPlayer);
                                }
                            }
                        }
                    }
                }
            }

            if (Projectile.timeLeft < START_TIMELEFT - TelegraphTime - 30)
                Projectile.Kill();
        }

        public override bool PreDraw(ref Color lightColor)
        {

            return false;
        }
    }
}