using System.IO;
using Terraria.DataStructures;
using Terraria.Localization;

namespace CalamityFables.Content.Boss.DesertWormBoss
{
    public partial class DesertScourge : ModNPC
    {
        public bool FightingScarabeus
        {
            get => scarabeus != null;
        }

        private int scarabFightManagerIndex = -1;
        public ScourgeVsScarab scarabFightManager;
        public NPC scarabeus => scarabFightManager == null ? null : scarabFightManager.Scarabeus;

        private static LocalizedText DuoFightHoverText;
        private static int duoFightManagerType = -1;

        public void DigToScarab()
        {
            GoTowardsRadial(scarabeus.Center, scarabFightManager.NPC.Center - Vector2.UnitY * 100, 40 - scarabFightManager.Counter / 2f);
        }

        #region Setup
        private void LoadDuoFight()
        {
            DuoFightHoverText = Mod.GetLocalization("Extras.ScourgeVsScarabHover");
            duoFightManagerType = ModContent.NPCType<ScourgeVsScarab>();
            if (!CalamityFables.SpiritEnabled)
                return;
        }

        public void CheckDuoFightStart(IEntitySource source, ref int realLife)
        {
            //If we've been spawned by the duo fight manager, use it as the lifemax
            if (source is EntitySource_Parent parentSource && parentSource.Entity is NPC parentNPC && parentNPC.type == duoFightManagerType)
            {
                NPC.realLife = parentNPC.whoAmI;
                realLife = parentNPC.whoAmI;
                scarabFightManagerIndex = parentNPC.whoAmI;
                scarabFightManager = parentNPC.ModNPC as ScourgeVsScarab;

                AIState = ActionState.CutsceneDuoFightStart;
            }
        }

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => !FightingScarabeus;

        public override bool PreHoverInteract(bool mouseIntersects)
        {
            if (mouseIntersects && !Main.LocalPlayer.mouseInterface && FightingScarabeus && !NPC.dontTakeDamage)
            {
                Main.LocalPlayer.cursorItemIconEnabled = false;
                string text = DuoFightHoverText.Format(NPC.GivenOrTypeName, scarabeus.GivenOrTypeName);
                Main.instance.MouseTextHackZoom(text);
                Main.mouseText = true;
                return false;
            }

            return true;
        }

        public override bool ModifyDeathMessage(ref NetworkText customText, ref Color color)
        {
            //Disables the death message when fighting scarab
            return !FightingScarabeus;
        }
        #endregion

        #region Spawn anim
        public bool DuoFightSpawnAnimation(bool inGround, bool onlyInsidePlatforms, ref float rotationAmount, ref float rotationFade, ref float velocityWiggle, ref float velocityWiggleFrequency)
        {
            velocityWiggle = 0f;
            rotationAmount = 0f;

            AttackTimer += 1;

            if (scarabFightManager == null || !scarabFightManager.NPC.active)
            {
                return true;
            }

            Vector2 targetPosition = scarabFightManager.GetPositionForSpawnAnim(true);
            NPC.velocity = targetPosition - NPC.Center;

            mandibleJerkiness = MathF.Pow(AttackTimer / 120f, 0.4f) * 0.6f;

            if (NPC.velocity.Length() > 0.5f)
            {
                NPC.rotation = NPC.velocity.ToRotation();
            }

            return false;
        }
        #endregion

        #region Flung up in the air
        public bool DuoFightFlungUp(bool inGround, bool onlyInsidePlatforms, ref float rotationAmount, ref float rotationFade, ref float velocityWiggle, ref float velocityWiggleFrequency)
        {
            //Dig down into the ground in anticipation for the attack
            if (SubState == ActionState.DuoFightFlungUpDigDown)
            {
                BasicSimulateMovement(50f);
                return false;
            }

            AttackTimer++;
            velocityWiggle = 0f;
            _updateSegments = false;

            Vector2 spinCenter = scarabFightManager.NPC.Center;
            float scourgeTotalLength = SEGMENTSEPARATION * (segmentPositions.Length - 1);
            float rotationCenterFrac = 0.26f + 0.25f * Utils.GetLerpValue(-20f, 5f, scarabFightManager.NPC.velocity.Y, true);

            //Picture DS starting out fully horizontally
            //We start with the head bending upwards, because the head is what got knocked up by the shockwave
            //Then, as it goes airborne, the tail's angular momentum increases and it bends ahead of the head
            //Then finally, as it accelerates, centrifugal force pulls both ends apart with no bend
            float bendStrength = -1f + 2f * Utils.GetLerpValue(-20f, 5f, scarabFightManager.NPC.velocity.Y, true);
            float centrifugalForce = Utils.GetLerpValue(30f, 0f, scarabFightManager.NPC.velocity.Y, true);

            if (SubState == ActionState.DuoFightFlungUpRecoilOnLanding)
            {
                rotationCenterFrac = 0.5f;
                centrifugalForce = 1f;
            }

            bendStrength *= centrifugalForce;
            int centerIndex = (int)(segmentPositions.Length * rotationCenterFrac);
            segmentPositions[centerIndex] = spinCenter;
            float headRotation = 0f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 position = spinCenter;
                Vector2 unitVector = scarabFightManager.NPC.rotation.ToRotationVector2() * side;

                for (int i = centerIndex + side; i < segmentPositions.Length && i >= 0; i += side)
                {
                    float progress = Math.Abs(i - centerIndex) / (float)(segmentPositions.Length * 0.5f);
                    position += unitVector * SEGMENTSEPARATION;
                    segmentPositions[i] = position;

                    if (i == 0)
                        headRotation = unitVector.ToRotation();

                    unitVector = unitVector.RotatedBy(scarabFightManager.NPC.rotation.NonZeroSign() * 0.14f * bendStrength * side);
                }
            }

            NPC.rotation = headRotation;
            NPC.Center = segmentPositions[0];
            NPC.velocity = Vector2.Zero;
            return false;
        }

        public void DuoFightBelchProjectiles()
        {
            SubState = ActionState.DuoFightFlungUpRecoilOnLanding;

            float worthless1 = 0;
            float worthless2 = 0;
            float worthless3 = 0;
            float worthless4 = 0;
            //Position itself right
            DuoFightFlungUp(false, false, ref worthless1, ref worthless2, ref worthless3, ref worthless4);
            movementTarget = target.Center;
            movementTarget.X += target.velocity.X * 12f;

            bool headPointingLeft = NPC.rotation.ToRotationVector2().X < 0;
            if (headPointingLeft)
                movementTarget.X = Math.Min(movementTarget.X, NPC.Center.X - 200);
            else
                movementTarget.X = Math.Max(movementTarget.X, NPC.Center.X + 200);


            PreyBelchSpawnProjectiles(out _);
        }
        #endregion

        #region Electrolunge with scarab
        public void SlamElectrifiedScarabeusIntoFloor()
        {
            scarabFightManager.SlamScarabeusIntoTheFloor();

            //WHAM SFX!
            //SoundEngine.PlaySound(ElectroBlastSound, NPC.Center);

            if (Main.LocalPlayer.Distance(NPC.Center) < 1200 && CameraManager.Shake < 40f)
                CameraManager.Shake += 25;
            if (Main.IsItStorming)
                Main.NewLightning();
            if (SoundEngine.TryGetActiveSound(electroLoopSlot, out var sound))
                sound.Stop();

            AntiGravityCharge = 0;
        }
        #endregion

        #region Reaching for scarab while it is swarming
        public const float STAT_DUOFIGHT_SHORT_HOP_TELEGRAPH_TIME = 44;

        public bool DuoFightReachUpToScarab(bool inGround, bool onlyInsidePlatforms, ref float rotationAmount, ref float rotationFade, ref float velocityWiggle, ref float velocityWiggleFrequency)
        {
            if (scarabFightManager == null || !scarabFightManager.NPC.active)
                return true;

            bool deathAnimation = scarabFightManager.CurrentState == ScourgeVsScarab.AIState.DeathAnim;

            //Go underground while scarab takes off
            if (SubState == ActionState.DuoFightReachingForScarab)
            {
                BasicSimulateMovement(scarabFightManager.ExtraMemory == 0 ? 20 : 30);

                NPC.velocity.Y += scarabFightManager.ExtraMemory > 0 ? 0.9f : 0.6f;

                if (NPC.Center.Y > scarabFightManager.Scarabeus.Center.Y + 3000)
                    NPC.velocity.Y = 0;
            }

            else if (SubState == ActionState.DuoFightReachingForScarabShortHop)
            {
                const float hopGravity = 1f;

                velocityWiggle = 0f;
                rotationFade = 5f;
                rotationAmount *= 1.2f; //Increased rotation amount means that Ds's tail will straighten out more

                if (AttackTimer < STAT_DUOFIGHT_SHORT_HOP_TELEGRAPH_TIME)
                {
                    AttackTimer++;
                    ForceRotation = true;
                    //Straighten out
                    NPC.rotation = NPC.rotation.AngleTowards(-MathHelper.PiOver2, 0.05f);
                    TelegraphSand(160f, 3.2f, 0.02f);

                    CameraManager.Shake = Math.Max(CameraManager.Shake, AttackTimer / STAT_DUOFIGHT_SHORT_HOP_TELEGRAPH_TIME * 2f);

                    scarabFightManager.SandRumbles(NPC.Center, 7, 100, AttackTimer % 16 == 0);

                    NPC.velocity = Vector2.Zero;

                    if (AttackTimer >= STAT_DUOFIGHT_SHORT_HOP_TELEGRAPH_TIME)
                    {
                        Point? floorTile = (NPC.Center - Vector2.UnitY * 900).RaytraceToFirstSolid(NPC.Center, true);
                        //Snap to floor height
                        if (floorTile.HasValue)
                            NPC.Center = NPC.Center with { Y = floorTile.Value.ToWorldCoordinates().Y + 100 };

                        float targetHeightDiffToScarab = movementTarget.Y - scarabFightManager.Scarabeus.Bottom.Y;
                        targetHeightDiffToScarab *= 0.9f;
                        NPC.velocity = FablesUtils.GetArcVel(NPC.Center, movementTarget, hopGravity, heightAboveTarget: targetHeightDiffToScarab);
                    }
                }
                else
                {
                    NPC.velocity.Y += hopGravity;
                    rotationFade = 30f;

                    if (CanPlayBurrowSound(inGround, onlyInsidePlatforms))
                        CameraManager.Shake += 20f;

                    if (NPC.velocity.Y >= 0 && inGround)
                    {
                        AttackTimer = 0;
                        NPC.netUpdate = true;
                        SubState = ActionState.DuoFightReachingForScarab;
                        NPC.velocity.Y += 10f;
                    }
                }

            }

            //Big lunge at the end where it eats scarab
            if (SubState == ActionState.DuoFightReachingForScarabHugeLunge)
            {
                ref float lungeState = ref ExtraMemory;

                if (AttackTimer == 0 && lungeState == 0)
                {
                    SoundEngine.PlaySound(FastLungeStartSound, target.Center);
                    AttackTimer++;
                }

                float lungePositionDuration = 160f;
                float lungeTelegraphLength = Math.Max(0.3f, 1.1f - DifficultyScale * 0.24f);

                Vector2 targetScarab = scarabFightManager.Scarabeus.Center;
                Point? groundTile = targetScarab.RaytraceToFirstSolid(targetScarab + Vector2.UnitY * 1300f, true);
                Vector2 groundBelowScarab = groundTile.HasValue ? groundTile.Value.ToWorldCoordinates() : targetScarab;

                switch (lungeState)
                {
                    //Dig into the ground
                    case 0:

                        rotationFade = 83f;
                        BasicSimulateMovement(30f);

                        if (CanPlayBurrowSound(inGround, onlyInsidePlatforms))
                            CameraManager.Shake += 20f;
                        if (inGround && AttackTimer > lungePositionDuration / 2f)
                            TelegraphSand(150f, 2f, 0.02f);

                        //Move it faster when in the ground
                        AttackTimer += (inGround && !onlyInsidePlatforms) ? 1.5f : 1;

                        if (AttackTimer >= lungePositionDuration)
                        {
                            AttackTimer = 0;
                            lungeState++;
                        }
                        break;

                    //Wait in anticipation
                    case 1:
                        rotationFade = 35f;
                        rotationAmount = 0.02f;
                        ForceRotation = true;

                        float attackSpeed = 1 / (60f * lungeTelegraphLength);
                        AttackTimer += attackSpeed;

                        NPC.rotation = NPC.rotation.AngleTowards(-MathHelper.PiOver2, 0.02f + AttackTimer * 0.07f);

                        if (AttackTimer >= 0.2f && AttackTimer < 0.2f + attackSpeed)
                            SoundEngine.PlaySound(FastLungeTelegraphSound, NPC.Center);

                        NPC.Center = new Vector2(targetScarab.X, MathHelper.Lerp(NPC.Center.Y, targetScarab.Y + 1300 - 100 * AttackTimer, 0.2f));

                        //Speed up dig sounds
                        if (NPC.soundDelay > 26 - 20 * AttackTimer)
                            NPC.soundDelay = (int)(26 - 20 * AttackTimer);

                        CameraManager.Shake = Math.Max(CameraManager.Shake, AttackTimer * 4f);
                        TelegraphSand(150f, 16f * (float)Math.Pow(AttackTimer, 2f), 0.1f * AttackTimer);

                        if (AttackTimer >= 1)
                        {
                            AttackTimer = 0;
                            lungeState++;
                            movementTarget = targetScarab;
                            NPC.velocity = -Vector2.UnitY * 55;

                            CameraManager.Shake += 15;
                            AttackTimer = 55;
                        }
                        break;

                    //Lunge out
                    case 2:
                        velocityWiggle = 0f;
                        rotationAmount = 0.04f;
                        rotationFade = 5f;

                        //Align with scarab
                        NPC.Center = NPC.Center with { X = targetScarab.X };
                        if (NPC.velocity.Y < -20f)
                            NPC.velocity *= 0.99f;

                        //Gaping maw
                        mandibleJerkiness = 0.6f;

                        AttackTimer--;
                        if (AttackTimer > 0)
                            CameraManager.Shake = AttackTimer;

                        if (inGround)
                            TelegraphSand(150f, 16f, 0.1f);

                        //Fast dig sounds
                        if (NPC.soundDelay > 6f)
                            NPC.soundDelay = 6;
                        if (CanPlayEmergeSound(inGround, onlyInsidePlatforms))
                            SoundEngine.PlaySound(FastLungeEmergeSound with { Volume = 0.5f });

                        bool scarabInRange = targetScarab.WithinRange(NPC.Center, 30f);
                        //When in the dying state, instead of fully gobbling up scarab, Desert scourge instead simply grabs it so we check a bit more ahead
                        if (!scarabInRange && deathAnimation)
                            scarabInRange = targetScarab.WithinRange(NPC.Center + NPC.rotation.ToRotationVector2() * 40f, 30f);

                        if (scarabInRange)
                        { 
                            scarabFightManager.GobbleUpScarab();
                            AttackTimer = 0;
                            lungeState++;
                            movementTarget = Vector2.Zero;
                            mandibleJerkiness = 0f;
                            SoundEngine.PlaySound(SpawnBiteSound, NPC.Center);

                            float bounceUp = deathAnimation ? 100f : 400f;

                            NPC.velocity = FablesUtils.GetArcVel(NPC.Center, target.Center with { Y = NPC.Center.Y - bounceUp }, 1.2f, 500, heightAboveTarget: 500);
                        }
                        break;

                    //Fall down
                    case 3:
                        velocityWiggle = 0f;

                        float lastVelocityX = NPC.velocity.X;

                        float homeStrength = Utils.GetLerpValue(0f, -20f, NPC.velocity.Y, true);
                        NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, (target.Center.X - NPC.Center.X).NonZeroSign() * 20f, 0.02f + 0.07f * homeStrength);
                        if (NPC.velocity.X * (target.Center.X - NPC.Center.X) < 0)
                            NPC.velocity.X *= 0.97f;

                        //Can't change directions
                        if (lastVelocityX.NonZeroSign() != NPC.velocity.X.NonZeroSign())
                            NPC.velocity.X = lastVelocityX.NonZeroSign() * 0.005f;

                        // if (AttackTimer < 20f)
                        //    NPC.velocity.X = Math.Clamp(NPC.velocity.X + (target.Center.X - NPC.Center.X).NonZeroSign() * 0.70f, -8f, 8f);
                        //else if (AttackTimer > 60f)
                       //     NPC.velocity.X *= 0.97f;

                        NPC.velocity.Y += 1.2f;
                        NPC.velocity.Y = Math.Min(NPC.velocity.Y, 30);

                        AttackTimer++;

                        if (deathAnimation)
                            mandibleJerkiness = 0.41f;

                        if (AttackTimer > 120 || target.Center.Y < NPC.Center.Y - 500)
                        {
                            return true;
                        }
                        break;
                }
            }

            return false;
        }

        public void DuoFightHopToReachScarab(int lungeIndex)
        {
            AttackTimer = 0;
            SubState = ActionState.DuoFightReachingForScarabShortHop;
            GetClosestDesertPlayer(30000f);
            Vector2 scarabPos = scarabFightManager.Scarabeus.Center;
            int playerToScarab = (target.Center.X - scarabPos.X).NonZeroSign();
            float startX = scarabPos.X - playerToScarab * Main.rand.NextFloat(140f, 400f);
            float endX = target.Center.X + Main.rand.NextFloat(-20f, 20f);

            Point? floorStart = FablesUtils.RaytraceToFirstSolid(scarabPos with { X = startX }, scarabPos with { X = startX } + Vector2.UnitY * 3000, true);
            NPC.Center = floorStart.HasValue ? (floorStart.Value.ToWorldCoordinates() + Vector2.UnitY * 500f) : (scarabPos with { X = startX } + Vector2.UnitY * 3000);

            Point? floorEnd = FablesUtils.RaytraceToFirstSolid(scarabPos with { X = endX }, scarabPos with { X = endX } + Vector2.UnitY * 3000, true);
            movementTarget = floorEnd.HasValue ? (floorEnd.Value.ToWorldCoordinates()) : (scarabPos with { X = endX } + Vector2.UnitY * 3000);


            NPC.rotation = -MathHelper.PiOver2;
            NPC.velocity = Vector2.Zero;
            ForceRotation = true;

            NPC.netUpdate = true;
        }
        #endregion

        #region Arc slam
        public static float DUO_FIGHT_ARC_SLAM_GRAVITY = 0.5f;

        public bool DuoFightArcSlam(bool inGround, bool onlyInsidePlatforms, ref float rotationAmount, ref float rotationFade, ref float velocityWiggle, ref float velocityWiggleFrequency)
        {
            if (CanPlayBurrowSound(inGround, onlyInsidePlatforms))
                CameraManager.Shake += 10f;

            DUO_FIGHT_ARC_SLAM_GRAVITY = 0.8f;

            switch (ExtraMemory)
            {
                //Dissapear under the ground at the start
                case 0:
                    BasicSimulateMovement(30f);
                    NPC.velocity.Y += 0.3f;
                    return false;

                //Poke out of the floor
                case 1:
                    //Stand upright
                    rotationAmount = 0f;
                    rotationFade = 1000f;
                    //NPC.rotation = scarabFightManager.NPC.rotation;
                    NPC.velocity = Vector2.Zero;

                    if (inGround)
                        TelegraphSand(150f, 16f, 0.1f);

                    return false;

                //Arc attack
                case 2:
                    velocityWiggle = 0f;
                    rotationAmount *= 1.1f;
                    NPC.velocity.Y += DUO_FIGHT_ARC_SLAM_GRAVITY;

                    //Avoid overshooting the player tooooo much

                    if (NPC.velocity.X.NonZeroSign() == (NPC.Center.X - target.Center.X).NonZeroSign())
                    {
                        NPC.velocity.X *= 0.9f;
                        NPC.velocity.Y += 0.03f;
                    }

                    //Slam down into the ground
                    if (NPC.velocity.Y >= 0 && inGround && !onlyInsidePlatforms)
                    {
                        NPC.velocity.Y += 5;
                        return true;
                    }
                    return false;
            }
            return false;
        }

        public void DuoFightStartArcSlam(Vector2 scarabBounceTarget, float scarabBounceAirTime)
        {
            //Land with a delay from scarab
            float lungeAirTime = scarabBounceAirTime + Math.Max(35f - DifficultyScale * 8f, 14f);
            float maxXVelocity = target.accRunSpeed;
            float targetRunSpeed = Math.Max(target.accRunSpeed, target.maxRunSpeed);
            float hopDirection = (target.Center.X - NPC.Center.X).NonZeroSign();

            SoundEngine.PlaySound(EmergeSound, NPC.Center);
            CameraManager.Quake += 15;

            SubState = ActionState.DuoFightArcingSlam;
            ExtraMemory = 2;
            Vector2 myBounceTarget = target.Center + Vector2.UnitX * targetRunSpeed * hopDirection * lungeAirTime * 0.95f;

            //X velocity is easy, it's just the x distance divided by the duration. No gravity here
            NPC.velocity.X = (myBounceTarget.X - NPC.Center.X) / lungeAirTime;
            //Y velocity is also not too hard
            NPC.velocity.Y = -(DUO_FIGHT_ARC_SLAM_GRAVITY * lungeAirTime) / 2f;
        }
        #endregion

        public float DuoFightDeathAnimCharOpacity
        {
            get
            {
                if (!FightingScarabeus)
                    return 0f;

                if (SubState == ActionState.CutsceneDeath_ComedicPause || (SubState == ActionState.CutsceneDeath_SegmentsBurn && AttackTimer > 0.85f))
                    return 1f;
                else if (SubState == ActionState.CutsceneDeath_SegmentsBurn)
                    return AttackTimer * 0.6f;
                return 0f;
            }
        }

        public float DuoFightDeathAnimElectrocutionOpacity
        {
            get
            {
                if (AIState != ActionState.CutsceneDeath || !FightingScarabeus)
                    return 0f;

                if (SubState == ActionState.CutsceneDeath_ComedicPause)
                    return 0f;

                if (SubState == ActionState.CutsceneDeath_Peek)
                   return MathHelper.Lerp(0f, 1f, FablesUtils.PolyInOutEasing(AttackTimer, 2)) * 0.4f;

                if (SubState == ActionState.CutsceneDeath_Backpedal)
                    return 0.4f;

                if (SubState == ActionState.CutsceneDeath_Jump)
                    return 0.4f + AttackTimer * 0.2f;

                else if (SubState == ActionState.CutsceneDeath_SegmentsBurn && AttackTimer <= 0.85f)
                    return 0.6f + AttackTimer;

                return 0f;
            }
        }

        public void DuoFightDrawCharredSkull(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            BurntSkullTexture ??= ModContent.Request<Texture2D>(AssetDirectory.DesertScourge + "DScourge_HeadBurnt");
            Texture2D headTex = BurntSkullTexture.Value;
            Rectangle frame = headTex.Frame();
            DrawHeadWithNoMandibles(spriteBatch, screenPos, drawColor * DuoFightDeathAnimCharOpacity, headTex, frame);
        }

        public void SyncDuoFightStuff(BinaryWriter writer)
        {
            writer.Write(scarabFightManagerIndex);
        }

        public void SyncDuoFightStuff(BinaryReader reader)
        {
            scarabFightManagerIndex = reader.ReadInt32();
            if (scarabFightManagerIndex != -1)
                scarabFightManager = ScourgeVsScarab.VerifyFightManagerAndFindFallback(scarabFightManagerIndex, NPC.whoAmI) as ScourgeVsScarab;
        }
    }
}
