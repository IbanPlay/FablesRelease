using CalamityFables.Content.Items.Cursed;
using static CalamityFables.Content.Items.EarlyGameMisc.PontiffsPiper;

namespace CalamityFables.Content.Items.EarlyGameMisc
{
    [AutoloadEquip(EquipType.Head)]
    public class PontiffsPiper : ModItem
    {
        public override string Texture => AssetDirectory.EarlyGameMisc + Name;

        #region Sounds
        public static readonly SoundStyle ShootSound = new SoundStyle("CalamityFables/Sounds/PontiffsPiperShoot", 4) { MaxInstances = 0 };
        public static readonly SoundStyle TootSound = new SoundStyle("CalamityFables/Sounds/PontiffPiperSing", 5) { MaxInstances = 0 };
        public static readonly SoundStyle UnsummonSound = new SoundStyle("CalamityFables/Sounds/PontiffPiperDie");
        public static readonly SoundStyle BuffMinionSound = new SoundStyle("CalamityFables/Sounds/PontiffsPiperAuraCreate");
        public static readonly SoundStyle BuffProjectileFireSound = new SoundStyle("CalamityFables/Sounds/PontiffsPiperAuraFire");

        #endregion

        public static int SQUID_MAX_RANGE = 600;
        public static int NOTE_DAMAGE = 18;
        public static int SQUID_FIRE_COOLDOWN = 30;
        public static Point SQUID_BUFF_COOLDOWN = new(600, 180);
        public static int SQUID_ATTACK_ANIM_LENGTH = 60;

        public static int MINION_BUFF_MAX_RANGE = 800;
        public static float MINION_BUFF_DAMAGE_MULT = 5f / 9;
        public static Point MINION_BUFF_FIRE_COOLDOWN = new(48, 12);
        public static int MINION_BUFF_DURATION = 360;

        internal static readonly string EquipKey = "PontiffsPiper";
        internal static readonly string VanityKey = "PontiffsPiperVanity";

        internal static int BloodSquidID;
        internal static int NoteID;
        internal static int BuffNoteID;
        internal static int BloodShotID;

        public override void Load()
        {
            FablesPlayer.FrameEffectsEvent += FrameEffects;
            FablesNPC.ModifyNPCLootEvent += DropFromBloodMoons;

            if (!Main.dedServ)
                EquipLoader.AddEquipTexture(Mod, AssetDirectory.EarlyGameMisc + Name + "_HeadVanity", EquipType.Head, name: VanityKey);
        }

        public override void Unload()
        {
            FablesPlayer.FrameEffectsEvent -= FrameEffects;
            FablesNPC.ModifyNPCLootEvent -= DropFromBloodMoons;
        }

        public override void SetStaticDefaults()
        {
            DisplayName.SetDefault("Pontiff's Piper");
            Tooltip.SetDefault("Summons a bagpipe squid ontop of your head\n" +
                "The bagpipe squid can empower other minions, and will gain power as your health lowers\n" +
                "Increases your max number of minions by 1\n" +
                "[c/a97171:'...An engraving is found on the bottom of the plate, which reads “To Giovanni Battista Pamphili: My utmost apologies“']");

            if (Main.netMode == NetmodeID.Server)
                return;

            int equipSlot = EquipLoader.GetEquipSlot(Mod, EquipKey, EquipType.Head);
            ArmorIDs.Head.Sets.DrawHatHair[equipSlot] = true;

            equipSlot = EquipLoader.GetEquipSlot(Mod, VanityKey, EquipType.Head);
            ArmorIDs.Head.Sets.DrawHatHair[equipSlot] = true;
        }

        public override void SetDefaults()
        {
            Item.width = 18;
            Item.height = 18;
            Item.value = Item.sellPrice(0, 2, 0, 0);
            Item.rare = ItemRarityID.Blue;
            Item.defense = 2;
        }

        public override void UpdateEquip(Player player)
        {
            player.maxMinions++;
            player.SetPlayerFlag(EquipKey);
            SummonSquid(player);
        }

        private void SummonSquid(Player player)
        {
            if (Main.gameMenu || Main.LocalPlayer != player)
                return;

            // Check projectile array instead of "ownedProjectileCounts", which only updates while unpaused
            foreach (var projectile in Main.ActiveProjectiles)
            {
                if (projectile.type == BloodSquidID && projectile.owner == player.whoAmI)
                    return;
            }

            Projectile.NewProjectile(player.GetSource_Accessory(Item), player.Center, Vector2.Zero, BloodSquidID, NOTE_DAMAGE, 2, player.whoAmI);
        }

        public override bool IsVanitySet(int head, int body, int legs) => head == EquipLoader.GetEquipSlot(Mod, Name, EquipType.Head);

        public override void PreUpdateVanitySet(Player player)
        {
            player.SetPlayerFlag(VanityKey);
            SummonSquid(player);
        }

        private void FrameEffects(Player player)
        {
            if (player.GetPlayerFlag(VanityKey))
                player.head = EquipLoader.GetEquipSlot(Mod, VanityKey, EquipType.Head);
        }

        private void DropFromBloodMoons(NPC npc, NPCLoot npcloot)
        {
            if (npc.type == NPCID.BloodZombie || npc.type == NPCID.Drippler)
            {
                npcloot.Add(Type, new Fraction(1, 100));
            }
        }
    }

    public class PontiffsPiperSquid : ModProjectile
    {
        public override string Texture => AssetDirectory.Invisible;

        private Player Owner => Main.player[Projectile.owner];
        private ref float FireTimer => ref Projectile.ai[0];
        private ref float BuffFireTimer => ref Projectile.ai[1];
        public NPC Target
        {
            get
            {
                if (Projectile.ai[2] < 0 || Projectile.ai[2] > Main.maxNPCs)
                    return null;

                return Main.npc[(int)Projectile.ai[2]];
            }
            set => Projectile.ai[2] = value is null ? -1 : value.whoAmI;
        }

        public override void SetStaticDefaults()
        {
            DisplayName.SetDefault("Blood Piper");
            BloodSquidID = Type;
        }

        public override void SetDefaults()
        {
            Projectile.width = 12;
            Projectile.height = 12;
            Projectile.friendly = true;
            Projectile.penetrate = -1;
            Projectile.minion = true;
            Projectile.DamageType = DamageClass.Summon;
            Projectile.tileCollide = false;
            Projectile.netImportant = true;
        }

        public override void AI()
        {
            if (Owner.dead || !Owner.active) // This is the "active check", makes sure the minion is alive while the Player is alive, and despawns if not
            {
                Projectile.Kill();
                return;
            }

            var player = Owner;
            if (player.GetPlayerFlag(EquipKey) || player.GetPlayerFlag(VanityKey))
                Projectile.timeLeft = 2;

            Projectile.Center = player.Center - Vector2.UnitY * 30f * player.gravDir;

            Projectile.frameCounter++;
            if (Projectile.frameCounter >= 10)
            {
                Projectile.frame = ++Projectile.frame % 6;
                Projectile.frameCounter = 0;
            }

            if (player.GetPlayerFlag(EquipKey) && !Owner.GetModPlayer<PeculiarPotPlayer>().Potted)
            {
                AttackLogic();
                BuffLogic();
            }
        }

        public void AttackLogic()
        {
            // Find nearest target, prioritizing owner minion attack target
            Target = Projectile.FindTarget(SQUID_MAX_RANGE, true, useMinionAttackTarget: true);

            // Increment timer when not firing the buff note
            // Cant go above 1 until animation starts, then the animation will not stop
            if (FireTimer < 1f && BuffFireTimer < 1f)
                FireTimer = Math.Min(FireTimer + 1f / SQUID_FIRE_COOLDOWN, 1f);

            // Fires when theres a target OR the animation has already started
            else if (Target != null || FireTimer > 1f)
            {
                float addedToTimer = 1f / SQUID_ATTACK_ANIM_LENGTH;
                FireTimer += addedToTimer;

                Projectile.frame = (int)Math.Min(6 + 6f * (FireTimer - 1f), 11); // Attack animation

                if (FireTimer < 1.3f && FireTimer + addedToTimer >= 1.3f)
                {
                    SoundEngine.PlaySound(ShootSound, Projectile.Center);

                    if (Main.LocalPlayer == Owner)
                    {
                        Vector2 projectileVelocity = new Vector2(3f * Owner.direction, -3f * Owner.gravDir);
                        Vector2 projectilePosition = Projectile.Center + projectileVelocity * 3f;

                        Projectile.NewProjectile(Projectile.GetSource_FromAI(), projectilePosition, projectileVelocity, NoteID, Projectile.damage, Projectile.knockBack, Projectile.owner, Projectile.ai[2]);
                    }
                }

                if (FireTimer >= 2f)
                    FireTimer = 0;
            }
        }

        public void BuffLogic()
        {
            // Increment timer buff 
            // Cant go above 1 until animation starts, then the animation will not stop
            if (BuffFireTimer < 1f)
            {
                // Faster buff firerate depending on player health
                float addedToTimer = 1f / (int)MathHelper.Lerp(SQUID_BUFF_COOLDOWN.X, SQUID_BUFF_COOLDOWN.Y, Utils.GetLerpValue(Owner.statLifeMax, Owner.statLifeMax * 0.1f, Owner.statLife, true));
                BuffFireTimer = Math.Min(BuffFireTimer + addedToTimer, 1f);
            }
            // Fires when theres a valid minion and a nearby targetted NPC OR the animation has already started
            else if (Main.projectile.Any(proj => ValidBuffTarget(proj, Projectile.owner) && Target != null) || BuffFireTimer > 1f)
            {
                // Timer used for animation
                float addedToTimer = 1f / SQUID_ATTACK_ANIM_LENGTH;
                BuffFireTimer += addedToTimer;

                Projectile.frame = (int)Math.Min(6 + 6f * (BuffFireTimer - 1f), 11); // Attack animation

                if (BuffFireTimer < 1.3f && BuffFireTimer + addedToTimer >= 1.3f)
                {
                    SoundEngine.PlaySound(TootSound, Projectile.Center);

                    if (Main.myPlayer == Owner.whoAmI)
                    {
                        Vector2 projectileVelocity = new Vector2(3f * Owner.direction, -3f * Owner.gravDir);
                        Vector2 projectilePosition = Projectile.Center + projectileVelocity * 3f;

                        int damage = (int)(Projectile.damage * MINION_BUFF_DAMAGE_MULT);
                        Projectile.NewProjectile(Projectile.GetSource_FromAI(), projectilePosition, projectileVelocity, BuffNoteID, damage, Projectile.knockBack, Owner.whoAmI, -1, -1);
                    }
                }

                if (BuffFireTimer >= 2f)
                    BuffFireTimer = 0;
            }
        }

        public static bool ValidBuffTarget(Projectile target, int owner)
        {
            return target.active && target.minion && target.owner == owner && target.type != BloodSquidID && !ProjectileID.Sets.MinionShot[target.type] && !FablesSets.SubMinion[target.type] && !target.GetProjectileFlag("PontiffsPiperBuff");
        }

        public override void OnKill(int timeLeft)
        {
            //Ring of small dust
            for (int i = 0; i < 8; i++)
            {
                Vector2 dustOffset = Vector2.UnitY.RotatedBy(i / 8f * MathHelper.TwoPi);
                Dust.NewDustPerfect(Projectile.Center + dustOffset * 10f, 5, dustOffset * Main.rand.NextFloat(0.2f, 0.7f), 30, default(Color), 1f);
            }

            for (int i = 0; i < 6; i++)
                Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(3f, 3f) * 10f, 5, -Vector2.UnitY * Main.rand.NextFloat(0.2f, 3.2f), 0, default(Color), 1f);

            SoundEngine.PlaySound(UnsummonSound, Owner.Center);
        }

        //Drawing is done on the player layer
        public override bool PreDraw(ref Color lightColor) => false;
    }

    public class PontiffsPiperNotes : ModProjectile
    {
        public override string Texture => AssetDirectory.EarlyGameMisc + Name;

        protected Player Owner => Main.player[Projectile.owner];
        protected virtual Entity Target {
            get {
                if (Projectile.ai[0] < 0 || Projectile.ai[0] > Main.maxNPCs)
                    return null;

                return Main.npc[(int)Projectile.ai[0]];
            }
            set {
                if (value == null)
                    Projectile.ai[0] = -1;
                else
                    Projectile.ai[0] = value.whoAmI;
            }
        }

        private int variant = 0;
        private float wobble = 1f;

        protected virtual Color GlowColor => Color.Gold;
        protected virtual int HomingWaitTime => 20;
        protected virtual int AimingRampupTime => 140;
        protected virtual int Lifetime => 600;

        protected float StartStopTimer {
            get {
                if (Projectile.timeLeft < Lifetime - HomingWaitTime)
                    return 1f;

                return (Lifetime - Projectile.timeLeft) / (float)HomingWaitTime;
            }
        }

        protected float HomeInTimer {
            get {
                float extraTime = 5;
                if (Lifetime - Projectile.timeLeft < HomingWaitTime + extraTime)
                    return 0f;

                return Math.Min(1f, (Lifetime - Projectile.timeLeft - HomingWaitTime - extraTime) / (float)(AimingRampupTime - HomingWaitTime - extraTime));
            }
        }

        public override void SetStaticDefaults()
        {
            DisplayName.SetDefault("Toot");

            ProjectileID.Sets.TrailCacheLength[Projectile.type] = 20;
            ProjectileID.Sets.TrailingMode[Projectile.type] = 0;
            ProjectileID.Sets.MinionShot[Projectile.type] = true;

            NoteID = Type;
        }

        public override void SetDefaults()
        {
            Projectile.width = 8;
            Projectile.height = 8;
            Projectile.friendly = true;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.DamageType = DamageClass.Summon;
            Projectile.timeLeft = Lifetime;

            variant = Main.rand.Next(4);
            wobble = 1f;
        }

        public override void AI()
        {
            Projectile.rotation = Projectile.velocity.X * 0.05f;

            // Spawn dust
            if (Projectile.timeLeft == Lifetime)
            {
                Vector2 dustCenter = Projectile.Center + Projectile.velocity * 1f;

                for (int i = 0; i < 25; i++)
                    Dust.NewDustPerfect(dustCenter, DustID.Blood, Projectile.velocity.RotatedByRandom(MathHelper.PiOver4) * Main.rand.NextFloat(0.6f, 1f), Scale: Main.rand.NextFloat(1f, 1.3f));
            }

            if (StartStopTimer < 1f)
                Projectile.velocity *= 1f - MathF.Pow(StartStopTimer, 3f) * 0.7f;
            else if (HomeInTimer > 0f)
            {
                if (Target != null)
                {
                    if (!TargetIsValid(Target))
                    {
                        Target = null;
                        return;
                    }

                    // Move towards target
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, Projectile.SafeDirectionTo(Target.Center) * 16.01f, 0.02f + 0.2f * MathF.Pow(HomeInTimer, 0.8f));
                }
                else
                {
                    if (!SelectTarget())
                    {
                        Projectile.Kill();
                        return;
                    }

                    // Slow down as long as there is no target
                    if (!TargetIsValid(Target))
                        Projectile.velocity *= 0.9f;
                }
            }

            Lighting.AddLight(Projectile.Center, GlowColor.ToVector3());
        }

        /// <summary>
        /// Determines if the given target is a valid target. Used to clear the current target if they are deemed invalid.
        /// </summary>
        /// <param name="target"></param>
        /// <returns></returns>
        protected virtual bool TargetIsValid(Entity target) => target != null && target.active && !(target is NPC npc && npc.dontTakeDamage);

        /// <summary>
        /// Called when this projectile lacks a valid target. <br/>
        /// Return false to kill this projectile.
        /// </summary>
        /// <returns></returns>
        protected virtual bool SelectTarget()
        {
            Target = Projectile.FindTarget(SQUID_MAX_RANGE, true, (target, canBeChased) => TargetIsValid(target) && canBeChased, useMinionAttackTarget: true);
            return true;
        }

        public override void OnKill(int timeLeft)
        {
            SoundEngine.PlaySound(SoundID.NPCDeath12, Projectile.Center);

            // On kill dust
            int numParticles = Main.rand.Next(4, 7);
            for (int i = 0; i < numParticles; i++)
            {
                Vector2 velocity = Projectile.velocity.SafeNormalize(Vector2.UnitY).RotatedByRandom(MathHelper.Pi / 6f) * (1f + 8f * MathF.Pow(Main.rand.NextFloat(), 4f));
                Dust.NewDustPerfect(Projectile.Center, DustID.Blood, velocity, Scale: Main.rand.NextFloat(1f, 1.3f));
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Type].Value;

            Vector2 drawPosition = Projectile.Center - Main.screenPosition;
            float opacity = MathHelper.Clamp(Projectile.timeLeft / 40f, 0f, 1f);
            Rectangle frame = texture.Frame(1, 4, 0, variant, 0, -2);
            Vector2 origin = frame.Size() / 2f;

            float wobbleSquish = MathF.Sin(wobble * MathHelper.Pi * 5f) * 0.3f;
            Vector2 scale = Vector2.Lerp(Vector2.One, new Vector2(1 + wobbleSquish, 1 + (1 - wobbleSquish)), wobble) * Projectile.scale;
            if (wobble > 0)
                wobble -= 1 / (60f * 0.4f);

            Main.EntitySpriteDraw(texture, drawPosition, frame, Color.White * opacity, Projectile.rotation, origin, scale, 0, 0);

            if (StartStopTimer < 1f)
            {
                float glowOpacity = 1 - MathF.Pow(StartStopTimer, 0.5f);
                Color glowColor = GlowColor with { A = 0 } * glowOpacity;

                Main.EntitySpriteDraw(texture, drawPosition, frame, glowColor * opacity, Projectile.rotation, origin, scale, 0, 0);
            }

            return false;
        }
    }

    public class PontiffsPiperBuffNotes : PontiffsPiperNotes, IDrawPixelated
    {
        public DrawhookLayer layer => DrawhookLayer.AboveNPCs;

        private List<MusicSheetNote> Melody;
        private PrimitiveClosedLoop Loop;
        private float AuraRadius;
        private float MusicLoopApparitionTime = 0f;
        private Color LoopColor;

        protected override Entity Target 
        {
            get
            {
                if (Projectile.ai[0] < 0 || Projectile.ai[0] > Main.maxProjectiles)
                    return null;

                return Main.projectile[(int)Projectile.ai[0]];
            }
            set
            {
                if (value == null)
                    Projectile.ai[0] = -1;
                else
                    Projectile.ai[0] = value.whoAmI;
            }
        }

        private bool IsAuraMode => Projectile.ai[1] >= 0 && Projectile.ai[1] < Main.maxProjectiles;
        private ref float FireTimer => ref Projectile.ai[2];

        protected override Color GlowColor => Color.Crimson;

        public override void SetStaticDefaults() => BuffNoteID = Type;

        public override void SetDefaults()
        {
            base.SetDefaults();
            Projectile.penetrate = -1;
        }

        public override void AI()
        {
            if (!IsAuraMode)
            {
                // Run base AI to home in on target
                base.AI();

                // Anchor to projectile once close enough
                if (Target != null && Projectile.Distance(Target.Center) < 10f)
                {
                    SoundEngine.PlaySound(BuffMinionSound, Projectile.Center);

                    Projectile.ai[1] = Target.whoAmI;
                    Projectile.rotation = 0f;
                    Projectile.timeLeft = MINION_BUFF_DURATION;
                    Projectile.netUpdate = true;
                }
            }
            else
            {
                Projectile anchor = Target as Projectile;

                if (Main.myPlayer == Projectile.owner && !anchor.active || anchor.owner != Projectile.owner)
                {
                    Projectile.Kill();
                    return;
                }

                // Mark this minion as currently possessing a buff
                anchor.SetProjectileFlag("PontiffsPiperBuff");

                Projectile.rotation += 0.04f + 0.26f * (1 - MusicLoopApparitionTime);
                Projectile.velocity = Vector2.Zero;
                Projectile.Center = anchor.Center;

                AuraRadius = anchor.HalfDiagonalLenght() + 30f;

                AttackLogic();
                ManagePrimLoop();

                Lighting.AddLight(Projectile.Center, GlowColor.ToVector3());
            }
        }

        public void AttackLogic()
        {
            // Increment timer
            float addedToTimer = 1f / (int)MathHelper.Lerp(MINION_BUFF_FIRE_COOLDOWN.X, MINION_BUFF_FIRE_COOLDOWN.Y, Utils.GetLerpValue(Owner.statLifeMax, Owner.statLifeMax * 0.1f, Owner.statLife, true));
            FireTimer += addedToTimer;

            if (FireTimer > 1f)
            {
                // Find nearest target, prioritizing owner minion attack target
                NPC target = Projectile.FindTarget(SQUID_MAX_RANGE, true, useMinionAttackTarget: true);
                if (target is null)
                    return;

                SoundEngine.PlaySound(BuffProjectileFireSound, Projectile.Center);
                FireTimer = 0f;

                if (Main.LocalPlayer == Owner)
                    Projectile.NewProjectile(Projectile.GetSource_FromAI(), Projectile.Center, Vector2.Zero, BloodShotID, Projectile.damage, Projectile.knockBack, Projectile.owner);
            }
        }

        protected override bool TargetIsValid(Entity target) => target is Projectile projectile && PontiffsPiperSquid.ValidBuffTarget(projectile, Projectile.owner);

        protected override bool SelectTarget()
        {
            List<Projectile> minions = [];
            foreach (var projectile in Main.ActiveProjectiles)
            {
                if (PontiffsPiperSquid.ValidBuffTarget(projectile, Projectile.owner))
                    minions.Add(projectile);
            }

            Target = minions.OrderBy(proj => proj.Distance(Projectile.Center)).FirstOrDefault();

            return Target != null;
        }

        public override void OnKill(int timeLeft)
        {
            // No effects or sound when in aura mode
            if (IsAuraMode)
                return;
            else
                base.OnKill(timeLeft);
        }

        public override bool? CanDamage() => false;

        private void ManagePrimLoop()
        {
            if (Main.dedServ)
                return;

            Loop ??= new PrimitiveClosedLoop(50, f => 14f, f => LoopColor);
            Loop.SetPositionsCircle(Projectile.Center, AuraRadius, Projectile.rotation);
        }

        #region Visuals
        public override bool PreDraw(ref Color lightColor)
        {
            if (!IsAuraMode)
                base.PreDraw(ref lightColor);
            else
                DrawMusicNotes();

            return false;
        }

        private void DrawMusicNotes()
        {
            if (AuraRadius == 0)
                return;

            // Initialize music note ring
            if (Melody == null)
            {
                Melody = [];
                float melodyProgress = 0f;
                float totalCircumference = AuraRadius * 2f * MathHelper.Pi;

                while (melodyProgress < totalCircumference * 0.95f)
                {
                    Melody.Add(new MusicSheetNote(melodyProgress / totalCircumference));
                    melodyProgress += Melody[Melody.Count - 1].MinSpacing + Main.rand.NextFloat(0f, 20f);
                }
            }

            Texture2D notesShadows = ModContent.Request<Texture2D>(AssetDirectory.EarlyGameMisc + "PontiffsPiperNoteSilouettes").Value;
            Texture2D notes = ModContent.Request<Texture2D>(AssetDirectory.EarlyGameMisc + "PontiffsPiperNoteSmall").Value;

            DrawNoteRing(notesShadows, Color.Maroon * 0.7f);
            DrawNoteRing(notes, Color.White);
        }

        private void DrawNoteRing(Texture2D noteTex, Color color)
        {
            foreach (MusicSheetNote note in Melody)
            {
                float rotation = Projectile.rotation + note.CompletionAroundMusic * MathHelper.TwoPi + 0.03f;
                Vector2 position = Projectile.Center + rotation.ToRotationVector2() * (AuraRadius + note.Elevation);
                Vector2 origin = new Vector2(2f, note.Frame.Height / 2f);

                Main.EntitySpriteDraw(noteTex, position - Main.screenPosition, note.Frame, color * MusicLoopApparitionTime, rotation + MathHelper.PiOver2 + 0.1f, origin, 1f, 0, 0);
            }
        }

        private struct MusicSheetNote
        {
            public Rectangle Frame;
            public int Variant;
            public int Elevation;
            public float CompletionAroundMusic;
            public float MinSpacing;

            public MusicSheetNote(float completion)
            {
                Variant = completion == 0 ? 0 : Main.rand.Next(1, 5);
                Frame = new Rectangle(0, 38 * Variant, 20, 36);
                Elevation = completion == 0 ? 0 : Main.rand.Next(-14, 3);
                CompletionAroundMusic = completion;
                switch (Variant)
                {
                    case 0:
                        MinSpacing = 14;
                        break;
                    case 1:
                        MinSpacing = 6;
                        break;
                    case 2:
                        MinSpacing = 14;
                        break;
                    case 3:
                        MinSpacing = 16;
                        break;
                    case 4:
                    default:
                        MinSpacing = 14;
                        break;
                }
            }
        }

        public void DrawPixelated(SpriteBatch spriteBatch)
        {
            if (!IsAuraMode || Loop is null)
                return;

            if (Projectile.timeLeft > 40f)
            {
                MusicLoopApparitionTime += 1 / (60f * 0.15f);
                if (MusicLoopApparitionTime > 1f)
                    MusicLoopApparitionTime = 1f;
            }
            else
                MusicLoopApparitionTime = Projectile.timeLeft / 40f;

            Effect effect = AssetDirectory.PrimShaders.TextureMap;
            effect.Parameters["scroll"].SetValue(0f);
            effect.Parameters["repeats"].SetValue(5f);
            effect.Parameters["sampleTexture"].SetValue(ModContent.Request<Texture2D>(AssetDirectory.EarlyGameMisc + "PontiffsPiperBar").Value);

            // Shadow with offset
            LoopColor = Color.White * MusicLoopApparitionTime;
            Loop?.Render(effect, -Main.screenPosition + Vector2.UnitY * 2f);

            LoopColor = Color.White with { A = 0 } * MusicLoopApparitionTime * 0.02f;
            Loop?.Render(effect, -Main.screenPosition);
        }

        #endregion
    }

    public class PontiffsPiperBloodShot : ModProjectile, IDrawPixelated
    {
        public override string Texture => AssetDirectory.Particles + "StreakBloom";
        public DrawhookLayer layer => DrawhookLayer.AboveTiles;

        private PrimitiveTrail Trail;
        private List<Vector2> Cache;

        public override void SetStaticDefaults()
        {
            DisplayName.SetDefault("Blood Shot");
            ProjectileID.Sets.MinionShot[Type] = true;
            BloodShotID = Type;
        }

        public override void SetDefaults()
        {
            Projectile.width = 10;
            Projectile.height = 10;
            Projectile.friendly = true;
            Projectile.tileCollide = false;
            Projectile.timeLeft = 60;
            Projectile.DamageType = DamageClass.Summon;
        }

        public override void AI()
        {
            // Track target
            var target = Projectile.FindTarget(MINION_BUFF_MAX_RANGE, true, useMinionAttackTarget: true);
            if (target is null)
            {
                Projectile.Kill();
                return;
            }
            else
            {
                Vector2 direction = (target.Center - Projectile.Center).SafeNormalize(Vector2.One) * 17f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, direction, 0.15f);
            }

            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            Projectile.scale = 0.55f + 0.4f * MathF.Pow(Projectile.timeLeft / 60f, 0.5f);

            PassiveEffects();
            ManageTrail();
        }

        private void ManageTrail()
        {
            if (Main.dedServ)
                return;

            Vector2 position = Projectile.Center + Projectile.velocity;

            // Initialize cache
            Cache ??= [.. Enumerable.Repeat(position, 15)];

            Cache.Add(Projectile.Center + Projectile.velocity);
            while (Cache.Count > 15)
                Cache.RemoveAt(0);

            Trail = Trail ?? new PrimitiveTrail(30, f => f * 3f, f => Color.Red with { A = 100 } * MathF.Sqrt(f));
            Trail.SetPositionsSmart(Cache, Projectile.Center, FablesUtils.RigidPointRetreivalFunction);
            Trail.NextPosition = Projectile.Center + Projectile.velocity * 2f;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            SoundEngine.PlaySound(SoundID.NPCDeath11 with { MaxInstances = 0 }, Projectile.Center);
            DeathEffects();
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            Collision.HitTiles(Projectile.position, Projectile.velocity, Projectile.width, Projectile.height);
            SoundEngine.PlaySound(SoundID.NPCDeath11 with { MaxInstances = 0 }, Projectile.Center);
            DeathEffects();

            return true;
        }

        public override void OnKill(int timeLeft)
        {
            if (Main.dedServ || Cache is null || Cache.Count < 2)
                return;

            // Spawn ghost trail when destroyed
            GhostTrail clone = new GhostTrail(Cache, Trail, 0.25f)
            {
                ShrinkTrailLenght = true,
                Pixelated = true,
                DrawLayer = DrawhookLayer.AboveTiles
            };
            GhostTrailsHandler.LogNewTrail(clone);
        }

        #region Visuals
        private void PassiveEffects()
        {
            if (Main.dedServ)
                return;

            // Dust
            if (Main.rand.NextBool())
            {
                Vector2 dustCenter = Projectile.Center - Projectile.velocity * 0.5f + Main.rand.NextVector2Circular(4f, 4f);

                Vector2 velocityDirection = Projectile.velocity.SafeNormalize(Vector2.Zero);
                dustCenter += velocityDirection.RotatedBy(MathHelper.PiOver2) * Main.rand.NextFloat(-1f, 1f) * 4f;

                int dustCount = Main.rand.Next(1, 3);
                for (int i = 0; i < dustCount; i++)
                {
                    Vector2 dustSpeed = -velocityDirection.RotatedByRandom(MathHelper.PiOver4 * 0.56f) * Main.rand.NextFloat(0f, 2f);
                    Dust.NewDustPerfect(dustCenter, DustID.Blood, dustSpeed, Scale: Main.rand.NextFloat(0.7f, 1f));
                }
            }
        }

        private void DeathEffects()
        {
            if (Main.dedServ)
                return;

            if (Cache != null && Cache.Count > 1)
            {
                GhostTrail clone = new GhostTrail(Cache, Trail, 0.25f)
                {
                    ShrinkTrailLenght = true,
                    Pixelated = true,
                    DrawLayer = DrawhookLayer.AboveTiles
                };
                GhostTrailsHandler.LogNewTrail(clone);
            }

            int dustCount = Main.rand.Next(2, 6);
            for (int i = 0; i < dustCount; i++)
            {
                Vector2 dustSpeed = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(0f, 2f);
                dustSpeed += Projectile.velocity * 0.5f;
                Dust.NewDustPerfect(Projectile.Center, DustID.Blood, dustSpeed, Scale: Main.rand.NextFloat(1f, 1.4f));
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D streakBloomTex = TextureAssets.Projectile[Type].Value;

            Color bloomColor = Color.Red with { A = 120 };
            Vector2 bloomSquish = new Vector2(1f, 0.7f) * Projectile.scale;

            Main.EntitySpriteDraw(streakBloomTex, Projectile.Center - Main.screenPosition, null, bloomColor, Projectile.rotation, streakBloomTex.Size() / 2, bloomSquish, 0, 0);
            return false;
        }

        public void DrawPixelated(SpriteBatch spriteBatch) => Trail?.Render(null, -Main.screenPosition);

        #endregion
    }
}