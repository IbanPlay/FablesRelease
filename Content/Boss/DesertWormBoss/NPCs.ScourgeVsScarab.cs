using CalamityFables.Content.Buffs;
using CalamityFables.Content.Items.EarlyGameMisc;
using CalamityFables.Content.NPCs.Desert;
using CalamityFables.Particles;
using System.IO;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.Creative;
using Terraria.GameContent.Events;
using Terraria.GameContent.ItemDropRules;
using Terraria.Localization;
using Terraria.Utilities;
using static CalamityFables.Content.Boss.DesertWormBoss.ScourgeVsScarab;

namespace CalamityFables.Content.Boss.DesertWormBoss
{
    public partial class ScourgeVsScarab : ModNPC
    {
        public static bool HasCorrectSpiritVersion => ModLoader.TryGetMod("SpiritReforged", out Mod spir) && spir.Version > new Version(0, 2, 0, 1);

        public override bool IsLoadingEnabled(Mod mod) => HasCorrectSpiritVersion;
        public override string Texture => AssetDirectory.Invisible;
        public static readonly SoundStyle InsaneLoudSlamSound = new SoundStyle(SoundDirectory.DesertScourge + "UltraMegaLoudSlam");
        public static readonly SoundStyle DeathStingerSound = new SoundStyle(SoundDirectory.Music + "ScourgeVsScarabFinalStinger", SoundType.Music);

        public Player Target => Main.player[NPC.target];
        public NPC Scourge => Main.npc[(int)NPC.ai[2]];
        public NPC Scarabeus => Main.npc[(int)NPC.ai[1]];
        public ref float Counter => ref NPC.ai[3];
        public bool ScourgeIdle => Scourge.ai[0] - (Scourge.ai[0] % 10) == 0;
        public bool ScarabIdle => Scarabeus.ai[0] >= 7 && Scarabeus.ai[0] <= 9;
        public bool ScarabIdlebroad => ScarabIdle || Scarabeus.ai[0] == (int)ScarabAIState.DuoFightIdleStandStill;

        public static int ScourgeType = -1;
        public static int ScarabType = -1;
        public static int VersusType = -1;

        public int biomeDespawnTimer = 1000;
        public int distanceDespawnTimer = 1000;

        public float BigAttackShake = 0f;
        public bool BigAttackHitScourge = false;
        public DampedVelocityTracker BossBarShakeTracker;

        private static AttackDelegate[] _stateAI;
        public delegate float AttackDelegate(ScourgeVsScarab self, ref bool retarget);


        public static bool[] _desertScourgeSegmentTypes;

        #region Variables & Setup
        private static float DifficultyScale => Main.getGoodWorld ? 4 : Main.masterMode ? 2.5f : Main.expertMode ? 2 : 0;

        public static float Stat_IdleTimeMin = 1.5f;
        public static float Stat_IdleTimeMax = 1.9f;
        public static float Stat_IdleTimeReductionExpert = 0.3f;
        public static float Stat_IdleTimeReductionMaster = 0.6f;
        public static float Stat_IdleTimePercentAtLowHealth = 0.5f;

        //damage values from each other fighting
        public static int Stat_ScourgeDamageWhenLaunchedUp = 200;
        public static int Stat_ScourgeDamageWhenHittingGroundFromLaunch = 60;
        public static int Stat_ScarabDamageWhenSlammedIntoFloor = 80;
        public static int Stat_ScarabDamageWhenEatenWhole = 180;
        public static int Stat_ScourgeDamageWhenGettingBurntByCookedAntlions = 3;
        public static int Stat_ScourgeDamageWhenRegurgitatingScarab = 30;
        public static int Stat_ScourgeDamageWhenRollBonkedByScarab = 60;
        public static int Stat_JoustDamage = 80;

        public static int Stat_LightningBoltDamage = 30;
        public static int Stat_LightningBoltTrackTime = 30;
        public static int Stat_LightningBoltStrikeDelay = 40;

        #region AI State Enums
        public enum AIState
        {
            SpawnAnim,
            Idle,

            SendScourgeFlying,

            JoustScourgeFirst,
            JoustScarabFirst,

            ElectrolungeWithScarab,

            LightbulbAttractScourge,

            BowlingSlamChain,

            Despawning,
            DeathAnim,
            MaxValue
        }

        public enum ScarabAIState
        {
            SpawnAnim,
            Roar,
            Charmed,
            Dance,
            PhaseTransitionAnim,
            Despawn,
            DeathAnim,

            IdleTowardsPlayer,
            IdleAwayFromPlayer,
            IdleBackAwayFast,

            //P1 Attacks
            GroundPound,
            Shockwave,
            Dig,
            Roll,

            //P2 Attacks
            SwoopDash,
            Swarm,

            //Duo Fight Attacks
            DuoFightSpawnAnim,
            DuoFightSpawnAnimFallback,
            DuoFightIdleStandStill,
            DuoFightGrabbedByScourge,
            DuoFightTakeoff,
            DuoFightEaten,
            DuoFightGunkRoll,
            DuoFightFollowLeader,
            DuoFightFlyBackToTheFloor,
            DuoFightDeathSwarm,
            DuoFightDeathAnim,

            MaxValue
        }

        public enum ScourgeAIState
        {
            IdleMovement,
            IdleMovement_LargeArcs,
            IdleMovement_SmallArcs,
            IdleMovement_SlowArcs,
            IdleMovement_MeleeArcs,

            PreyBelch = 10,
            PreyBelch_TransitionIntoAttack,
            PreyBelch_Position,
            PreyBelch_Telegraph,
            PreyBelch_BackInTheGround,

            ElectroLunge = 20,
            ElectroLunge_BurrowBack, //Placing it earlier than it is in the order, because the other after it actually all do the zappies by default.
            ElectroLunge_TransitionIntoAttack,
            ElectroLunge_Position,
            ElectroLunge_Peek,
            ElectroLunge_Backpedal,
            ElectroLunge_Jump,

            FastLunge = 30,
            FastLunge_TransitionIntoAttack,
            FastLunge_Burrow,
            FastLunge_Anticipation,
            FastLunge_Lunge,
            FastLunge_FallDown,

            LeviathanLunge = 40,
            LeviathanLunge_TransitionIntoAttack,
            LeviathanLunge_Position,
            LeviathanLunge_Anticipation,
            LeviathanLunge_Lunge,

            ChungryLunge = 50,
            ChungryLunge_TransitionIntoAttack,
            ChungryLunge_Reposition,
            ChungryLunge_Anticipation,
            ChungryLunge_Lunge,
            ChungryLunge_FallDown,

            CutsceneFightStart = 100,
            CutsceneFightStart_CameraMagnetize,
            CutsceneFightStart_ThrowCreatureAndWait,
            CutsceneFightStart_EatCreature,
            CutsceneFightStart_FallBack,

            CutsceneDeath = 110,
            CutsceneDeath_TransitionIntoPose,
            CutsceneDeath_Position,
            CutsceneDeath_Peek,
            CutsceneDeath_Backpedal,
            CutsceneDeath_Jump,
            CutsceneDeath_SegmentsBurn,
            CutsceneDeath_ComedicPause,

            UnnagroedMovement = 120,
            UnnagroedMovement_Idle,
            UnnagroedMovement_SinkDown,

            Despawning = 130,

            ManualControl = 140,

            CutsceneDuoFightStart = 150,

            DuoFightFlungUp = 160,
            DuoFightFlungUpDigDown,
            DuoFightFlungUpRecoilOnHit,

            DuoFightReachingForScarab = 170,
            DuoFightReachingForScarabShortHop,
            DuoFightReachingForScarabHugeLunge,

            DuoFightArcingSlam = 180,
        }
        #endregion

        #region AI states
        public AIState CurrentState {
            get => (AIState)NPC.ai[0];
            set => NPC.ai[0] = (int)value;
        }

        public AIState LastAttack {
            get => (AIState)NPC.localAI[0];
            set => NPC.localAI[0] = (int)value;
        }

        public ref float ExtraMemory => ref NPC.localAI[1];

        private bool IsIdling => CurrentState == AIState.Idle;

        public void SetScarabState(ScarabAIState state)
        {
            Scarabeus.ai[0] = (int)state;
            Scarabeus.ai[1] = 0;
            Scarabeus.ai[2] = 0;
            Scarabeus.netUpdate = true;
        }

        public void SetScourgeState(ScourgeAIState state)
        {
            Scourge.ai[0] = (int)state;
            Scourge.netUpdate = true;
        }

        public void ResetScourgeTimer()
        {
            Scourge.ai[1] = 0;
            Scourge.netUpdate = true;
        }
        public void ResetScourgeMemory()
        {
            Scourge.ai[3] = 0;
            Scourge.netUpdate = true;
        }
        #endregion

        #region Loading/Setdefaults BULLSHIT!
        public override void Load()
        {
            TrophyType = BossTrophyLoader.LoadBossTrophy("ScourgeVsScarab", "Scourge VS Scarab", AssetDirectory.DesertScourgeDrops, true);
            RelicType = BossRelicLoader.LoadBossRelic("ScourgeVsScarab", "Scourge VS Scarab", AssetDirectory.DesertScourgeDrops, true);
            FablesNPC.ModifyJourneyStatScalingPerNPCEvent.Add(Type, FablesNPC.NoJourneyScaling);
            SoundHandler.ModifyMusicChoiceEvent += SelectMusic;
            FablesPlayer.PreKillEvent += CustomDeathMessage;

            //No bosschecklist for now
            //FablesGeneralSystemHooks.LogBossChecklistEvent += AddToChecklist;
        }

        public override void SetStaticDefaults()
        {
            _desertScourgeSegmentTypes = NPCID.Sets.Factory.CreateBoolSet(ModContent.NPCType<DesertScourge>(), ModContent.NPCType<DesertScourgeHitbox>());

            NPCID.Sets.NPCBestiaryDrawModifiers drawModifiers = new NPCID.Sets.NPCBestiaryDrawModifiers()
            {
                Hide = true
            };
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, drawModifiers);

            if (CalamityFables.SpiritEnabled && CalamityFables.SpiritReforged.TryFind("Scarabeus", out ModNPC scarb))
                ScarabType = scarb.Type;
            ScourgeType = ModContent.NPCType<DesertScourge>();
            VersusType = Type;


            _stateAI = new AttackDelegate[(int)AIState.MaxValue];
            _stateAI[(int)AIState.SpawnAnim] = (ScourgeVsScarab fightManager, ref bool retarget) => fightManager.SpawnAnimation(ref retarget);
            _stateAI[(int)AIState.Idle] = (ScourgeVsScarab fightManager, ref bool retarget) => fightManager.IdleBetweenAttacks(ref retarget);
            _stateAI[(int)AIState.SendScourgeFlying] = (ScourgeVsScarab fightManager, ref bool retarget) => fightManager.SendScourgeFlying(ref retarget);
            _stateAI[(int)AIState.ElectrolungeWithScarab] = (ScourgeVsScarab fightManager, ref bool retarget) => fightManager.ElectrolungeWithScarab(ref retarget);
            _stateAI[(int)AIState.LightbulbAttractScourge] = (ScourgeVsScarab fightManager, ref bool retarget) => fightManager.LightbulbAttractScourge(ref retarget);
            _stateAI[(int)AIState.JoustScarabFirst] = (ScourgeVsScarab fightManager, ref bool retarget) => fightManager.JoustAttack(ref retarget, true);
            _stateAI[(int)AIState.JoustScourgeFirst] = (ScourgeVsScarab fightManager, ref bool retarget) => fightManager.JoustAttack(ref retarget, false);
            _stateAI[(int)AIState.BowlingSlamChain] = (ScourgeVsScarab fightManager, ref bool retarget) => fightManager.BowlingSlamChainAttack(ref retarget);
            _stateAI[(int)AIState.Despawning] = (ScourgeVsScarab fightManager, ref bool retarget) => fightManager.DespawnState(ref retarget);
            _stateAI[(int)AIState.DeathAnim] = (ScourgeVsScarab fightManager, ref bool retarget) => fightManager.DeathAnimation(ref retarget);            
        }

        public override void SetDefaults()
        {
            NPC.lifeMax = 10000;
            NPC.defense = 0;
            NPC.damage = 10;
            NPC.npcSlots = 20;
            NPC.width = 1;
            NPC.height = 1;

            NPC.aiStyle = -1;
            AIType = -1;
            NPC.knockBackResist = 0f;
            NPC.boss = true;
            NPC.value = Item.buyPrice(1, 0, 0, 0);
            NPC.behindTiles = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.netAlways = true;
            Music = MusicLoader.GetMusicSlot(CalamityFables.Instance, "Sounds/Music/ScourgeVsScarab");
            SceneEffectPriority = SceneEffectPriority.BossMedium;
            NPC.BossBar = new ScourgeVsScarabBossBar();
            NPC.dontTakeDamage = true;
            NPC.chaseable = false;
        }

        public void SetMusic()
        {
            Music = SoundHandler.GetMusic("DesertScourge", MusicID.OtherworldlyBoss1);
        }

        public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
        {
            bestiaryEntry.Info.AddRange(new IBestiaryInfoElement[] {
                BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Desert,
                new FlavorTextBestiaryInfoElement("Mods.CalamityFables.BestiaryEntries.DesertScourge")
            });
        }
        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) => ScaleExpertStats(NPC, numPlayers, balance);
        public static void ScaleExpertStats(NPC npc, int numPlayers, float bossLifeScale)
        {
            int usedLifemax = Main.masterMode ? DesertScourge.Stat_LifeMaxMaster : Main.expertMode ? DesertScourge.Stat_LifeMaxExpert : DesertScourge.Stat_LifeMax;
            usedLifemax += (int)CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "getScarabHealth");
            npc.lifeMax = (int)(usedLifemax * bossLifeScale);
            npc.damage = 0;
        }

        public override void OnSpawn(IEntitySource source)
        {
            CurrentState = AIState.SpawnAnim;
        }
        #endregion
        #endregion

        public static object HandleModCall(object[] args)
        {
            //???
            if (args[1] is string specialInstruction && specialInstruction == "verifyFightHandler")
                return VerifyFightManagerAndFindFallback((int)args[2], (int)args[3]);

            if (args.Length < 3 || args[1] is not string instruction || args[2] is not ScourgeVsScarab fightHandler)
                return null;

            switch (instruction)
            {
                case "getDesertScourge":
                    return fightHandler.Scourge;
                case "getScourgeTarget":
                    return Main.player[fightHandler.Scourge.target];
                case "spawnAnimPos":
                    return fightHandler.GetPositionForSpawnAnim();
                case "spawnAnimPercent":
                    return fightHandler.SpawnAnimProgress();
                case "scarabElectricShaderOpacity":
                    return fightHandler.ScarabElectrificationOpacity;
                case "setupElectricShader":
                    return fightHandler.SetupElectrificationShader((Texture2D)args[3], (Rectangle)args[4], (int)args[5]);
                case "sendScourgeFlyingUp":
                    if (fightHandler.CurrentState != AIState.SendScourgeFlying)
                        return false;
                    fightHandler.NPC.Center = (Vector2)args[3] + Vector2.UnitY * 160; //Position
                    fightHandler.ExtraMemory = (float)args[4]; //Delay
                    fightHandler.NPC.netUpdate = true;
                    return true;
                case "getScourgeLength":
                    return ((fightHandler.Scourge.ModNPC as DesertScourge).segmentPositions.Length - 1) * DesertScourge.SEGMENTSEPARATION;
                case "getPositionInScourgeJaws":
                    return fightHandler.GetScarabPositionWhenHeldByScourge();
                case "spawnThunderColumn":
                    fightHandler.SpawnThunderColumn((Vector2)args[3], (float)args[4], (int)args[5]);
                    return true;
                case "dischargeElectricity":
                    if (fightHandler.CurrentState != AIState.ElectrolungeWithScarab)
                        return false;
                    fightHandler.ScarabDischargeElectricity();
                    return true;
                case "shouldTakeoffIntoLightbulb":
                    return fightHandler.CurrentState == AIState.LightbulbAttractScourge || fightHandler.CurrentState == AIState.DeathAnim;
                case "takeoffCompleted":
                    if (fightHandler.CurrentState == AIState.LightbulbAttractScourge)
                        fightHandler.ScarabeusStartLightbulb();
                    else if (fightHandler.CurrentState == AIState.DeathAnim)
                        fightHandler.ScarabeusStartDeathSwarm();
                    else
                        fightHandler.ScarabeusHoverInAir();
                    return true;
                case "swarmSitStill":
                    return fightHandler.CurrentState == AIState.LightbulbAttractScourge && 
                        ((fightHandler.ExtraMemory == 100 && fightHandler.Counter > Math.Min(80, 36 * DifficultyScale)) ||
                        fightHandler.ExtraMemory > 100);
                case "swarmStopSpawningAntlions":
                    return fightHandler.CurrentState == AIState.LightbulbAttractScourge && fightHandler.ExtraMemory == 100;
                case "inflictScourgeMicroburn":
                    fightHandler.DamageFighter(Stat_ScourgeDamageWhenGettingBurntByCookedAntlions, true, 0f);
                    return true;
                case "pukesplosion":
                    fightHandler.EjectGunk(true);
                    return true;
                case "commitRollSimOutput":
                    fightHandler.RegisterScarabRollTarget((Vector2)args[3], (float)args[4]);
                    return true;
                case "rollBonk":
                    fightHandler.BonkScourgeOut((Vector2)args[3], (float)args[4]);
                    return true;
                case "inDeathAnim":
                    return fightHandler.CurrentState == AIState.DeathAnim;
                case "deathAnimBurnProgress":
                    if (!fightHandler.Scourge.active)
                        return 1f;
                    if (fightHandler.Scourge.ai[0] == (int)ScourgeAIState.CutsceneDeath_ComedicPause)
                        return 1f;
                    if (fightHandler.Scourge.ai[0] == (int)ScourgeAIState.CutsceneDeath_SegmentsBurn && fightHandler.Scourge.ai[1] > 0.85f)
                        return 1f;
                    else if (fightHandler.Scourge.ai[0] == (int)ScourgeAIState.CutsceneDeath_SegmentsBurn)
                        return fightHandler.Scourge.ai[1] / 0.86f;
                    return 0f;
            }

            return null;
        }

        public static ModNPC VerifyFightManagerAndFindFallback(int assumedIndex, int myNPCIndex)
        {
            bool isScourge = Main.npc[myNPCIndex].type == ScourgeType;

            if (assumedIndex >= 0 && assumedIndex < Main.maxNPCs)
            {
                ModNPC result = CheckIfNPCIsFightManager(assumedIndex, myNPCIndex, isScourge);
                if (result != null)
                    return result;
            }

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == assumedIndex || i == myNPCIndex)
                    continue;
                ModNPC result = CheckIfNPCIsFightManager(i, myNPCIndex, isScourge); 
                if (result != null)
                    return result;
            }
            return null;
        }

        private static ModNPC CheckIfNPCIsFightManager(int checkIndex, int myNPCIndex, bool isScourge)
        {
            NPC potentialFightManager = Main.npc[checkIndex];
            if (potentialFightManager.type == VersusType && potentialFightManager.ModNPC is ScourgeVsScarab fight)
            {
                if (isScourge && fight.Scourge.whoAmI == myNPCIndex)
                    return potentialFightManager.ModNPC;
                if (!isScourge && fight.Scarabeus.whoAmI == myNPCIndex)
                    return potentialFightManager.ModNPC;
            }
            return null;
        }

        #region AI
        private bool spawnedBosses = false;
        private float bothBossesIdleTimer = 0;

        public override void AI()
        {
            // Reset the just-died variable. It is only relevant for one frame during hit effects.
            JustDied = false;

            //Retarget when idling
            if (!NPC.HasValidTarget || IsIdling)
                NPC.TargetClosest(false);

            bool retarget = !IsIdling;

            //Run the AI of whatever state we have
            float counterTickMultiplier = _stateAI[(int)CurrentState](this, ref retarget);

            //Retarget late if we're attacking and we need to retarget
            if (retarget)
                NPC.TargetClosest(false);
            Counter += counterTickMultiplier;
            ManageBossbarShake();


            if (!Target.ZoneDesert && CurrentState != AIState.SpawnAnim && CurrentState != AIState.DeathAnim)
                biomeDespawnTimer--;
            else
                biomeDespawnTimer = 60 * 10;

            if (NPC.target >= 0 && NPC.target < Main.maxPlayers && Math.Min(Scourge.Distance(Target.Center), Scarabeus.Distance(Target.Center)) > 200 * 16)
                distanceDespawnTimer--;
            else
                distanceDespawnTimer = 60 * 5;


            //Failsafe: go back to idle if both bosses end up idle for too long (this means we somehow lost a combo somehwere along the way) (it probably broke horrifically anyway)
            if (CurrentState != AIState.DeathAnim && ScarabIdle && ScourgeIdle && CurrentState != AIState.Idle)
            {
                bothBossesIdleTimer++;
                if (Main.netMode != NetmodeID.MultiplayerClient && bothBossesIdleTimer > 60)
                    BackToIdle();
            }
            else
                bothBossesIdleTimer = 0;

            if (CurrentState != AIState.ElectrolungeWithScarab && scarabLingeringElectricGlow > 0f)
            {
                scarabLingeringElectricGlow = MathHelper.Lerp(scarabLingeringElectricGlow, 0f, 0.14f);
                if (scarabLingeringElectricGlow < 0.2f)
                    scarabLingeringElectricGlow = 0f;
            }

            ScarabZapTime--;
            if (Main.rand.NextBool(60))
                ScarabZapTime = 4;

            ManageThunderVisuals();
        }

        public void ManageThunderVisuals()
        {
            float hpPercent = NPC.life / (float)NPC.lifeMax;
            if (hpPercent > 0.33f)
                return;

            if (CreativePowerManager.Instance.GetPower<CreativePowers.FreezeWindDirectionAndStrength>().Enabled || CreativePowerManager.Instance.GetPower<CreativePowers.FreezeRainPower>().Enabled || CreativePowerManager.Instance.GetPower<CreativePowers.FreezeTime>().Enabled)
                return;

            float strength = Utils.GetLerpValue(0.33f, 0.1f, hpPercent, true);

            Main.cloudAlpha = MathHelper.Lerp(Main.cloudAlpha, 0.76f, 0.001f + strength * 0.05f);
            Main.maxRaining = MathHelper.Lerp(Main.maxRaining, 1, 0.001f + strength * 0.05f);
            Main.windSpeedTarget = MathHelper.Lerp(Main.windSpeedTarget, Main.windSpeedTarget.NonZeroSign(), 0.001f + strength * 0.05f);
        }

        public override bool CheckActive() => false;
        #endregion

        #region Attack selection & Dealing Self Damage
        public void DamageFighter(int damage, bool damagingScourge, float healthBarShakeMult = 1f)
        {
            if (CurrentState == AIState.DeathAnim)
                return;

            ShakeBossBar(damagingScourge, healthBarShakeMult);

            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.SimpleStrikeNPC(damage, 0, false, 0, null, false, 0, true);
        }

        private float[] selectionWeightBoost = new float[(int)AIState.MaxValue];
        private AIState SelectAttack()
        {
            WeightedRandom<AIState> state = new();

            Add(AIState.SendScourgeFlying, 1f);
            Add(AIState.ElectrolungeWithScarab, 1f);
            Add(AIState.LightbulbAttractScourge, 1f);
            Add(AIState.JoustScourgeFirst, 1);
            Add(AIState.BowlingSlamChain, 1f);

            if (state.elements.Count == 0)
                return AIState.Idle;

            AIState selectedState = state;
            LastAttack = selectedState;

            //Last attack used gets a negative multiplier and the other ones get a boosted chance to get chosen so that an attack cannot be ignored for too long
            for (int i = 0; i < (int)AIState.MaxValue; i++)
            {
                if (i == (int)selectedState)
                    selectionWeightBoost[i] = -0.1f;
                else
                    selectionWeightBoost[i] += 0.1f;
            }

            //Pincer attack can be scourge first or scarab first, alternating
            if (selectedState == AIState.JoustScourgeFirst && Main.rand.NextBool())
                selectedState = AIState.JoustScarabFirst;

            return selectedState;

            void Add(AIState element, double weight)
            {
                if (weight <= 0)
                    return;
                float weightMult = LastAttack == element ? 0.01f : (1f + Math.Max(0, selectionWeightBoost[(int)element]));
                state.Add(element, weight * weightMult);
            }
        }
        #endregion

        #region Spawning
        public static float combatantSpawnRadius = 500;
        public static float combatantSpawnDepth = 500;
        public static float spawnDelayTime = 120;
        public static float spawnAnimTime = 80;

        public float SpawnAnimation(ref bool retarget)
        {
             spawnAnimTime = 60;
            Vector2 cameraMagnet = NPC.Center - Vector2.UnitY * 300f;
            bool inCutsceneRange = false;

            //Pan camera
            if (CameraManager.PanMagnet.SetMagnetPositionAndImmunityForEveryone(cameraMagnet, NPC.Center, 1800f, 1.5f, FablesUtils.PolyInOutEasing, 4f))
            {
                CameraManager.PanMagnet.PanProgress += 0.02f;
                inCutsceneRange = true;
            }

            if (Counter < spawnDelayTime)
            {
                float anticipationProgress = Counter / spawnDelayTime;

                if (inCutsceneRange)
                    CameraManager.Shake = Math.Max(CameraManager.Shake, anticipationProgress * 3f);

                SandRumbles(NPC.Center + new Vector2(-combatantSpawnRadius, 330f), 140, doTileWave: Counter % 20 == 0);
                SandRumbles(NPC.Center + new Vector2(combatantSpawnRadius, 330f), 140, doTileWave: Counter % 20 == 0);
            }

            else if (Counter < spawnDelayTime + spawnAnimTime)
            {
                if (!spawnedBosses)
                {
                    spawnedBosses = true;
                    SpawnCombatants(combatantSpawnRadius);
                    if (inCutsceneRange)
                    {
                        DoIntroCard();
                        CameraManager.Shake += 20;
                        CameraManager.HideUI();
                    }
                }

                if (inCutsceneRange)
                {
                    float fadeOutProgress = (Counter - spawnDelayTime) / spawnAnimTime;
                    CameraManager.Shake = Math.Max(CameraManager.Shake, fadeOutProgress * 6f);
                }
            }

            else
            {
                CurrentState = AIState.Idle;
                Counter = 0;
                NPC.netUpdate = true;

                if (inCutsceneRange)
                {
                    CameraManager.UnHideUI();
                    CameraManager.Shake += 36;
                }

                if (!Main.dedServ)
                {
                    Vector2 bumpCenter = NPC.Center - Vector2.UnitY * 300;
                    ParticleHandler.SpawnParticle(new CircularScreamRoar(bumpCenter, Color.Goldenrod, 0.5f));
                    ParticleHandler.SpawnParticle(new CircularScreamRoarNonAdditive(bumpCenter, Color.Azure, 0.5f));
                    ParticleHandler.SpawnParticle(new CircularScreamRoarNonAdditive(bumpCenter, Color.Black, 0.55f));

                    SoundEngine.PlaySound(DesertScourge.SpawnSnapSound, NPC.Center);
                }

                SetScourgeState(ScourgeAIState.IdleMovement);
                Scourge.velocity = new Vector2(12f,-15f);

                SetScarabState(ScarabAIState.DuoFightSpawnAnimFallback); //State where scarab bounces back to the side
                Scarabeus.velocity = new Vector2(-12f, -8f);
                Scarabeus.netUpdate = true;
                return 0f;
            }

            return 1f;
        }

        public void SpawnCombatants(float xDistance)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int playerTarget = Player.FindClosest(NPC.Center, NPC.width, NPC.height);
            Vector2 spawnPosition = NPC.Center + Vector2.UnitY * combatantSpawnDepth;

            int scourge = NPC.NewNPC(NPC.GetSource_FromThis(), (int)(spawnPosition.X + xDistance), (int)spawnPosition.Y, ScourgeType, 0, 0, 0, 0f, NPC.whoAmI, Target: playerTarget);
            int scarab = NPC.NewNPC(NPC.GetSource_FromThis(), (int)(spawnPosition.X - xDistance), (int)spawnPosition.Y, ScarabType, 0, 0, 0, 0f, NPC.whoAmI, Target: playerTarget);

            NPC.ai[1] = scarab;
            NPC.ai[2] = scourge;
            NPC.netUpdate = true;
        }

        public Vector2 GetPositionForSpawnAnim(bool desertScourge = false)
        {
            float progress = SpawnAnimProgress();
            Vector2 rotationOrigin = NPC.Center + Vector2.UnitY * (combatantSpawnDepth - 300);
            float offsetX = 38 + MathF.Cos(progress * MathHelper.PiOver2) * combatantSpawnRadius;
            
            //scarab spawns on the left
            if (!desertScourge)
                offsetX *= -1;

            float offsetY = MathF.Sin(progress * MathHelper.PiOver2) * combatantSpawnDepth;

            return new Vector2(rotationOrigin.X + offsetX, rotationOrigin.Y - offsetY);
        }

        public float SpawnAnimProgress()
        {
            float progress = (Counter - spawnDelayTime) / spawnAnimTime;
            if (CurrentState != AIState.SpawnAnim)
                progress = 1f;
            progress = Math.Clamp(progress, 0, 1);
            progress = MathF.Pow(progress, 0.24f);
            return progress;
        }
        #endregion

        #region Despawning
        public float DespawnState(ref bool retarget)
        {
            if (!Scourge.active && !Scarabeus.active)
            {
                NPC.active = false;
                return 0f;
            }

            if (Scourge.active && Scourge.ai[0] != (int)ScourgeAIState.Despawning && Scourge.ai[0] != (int)ScourgeAIState.DuoFightFlungUp)
                SetScourgeState(ScourgeAIState.Despawning);
            if (Scarabeus.active && Scarabeus.ai[0] != (int)ScarabAIState.Despawn)
            {
                if (Scarabeus.ai[0] == (int)ScarabAIState.DuoFightEaten)
                    Scarabeus.active = false;
                else
                    SetScarabState(ScarabAIState.Despawn);
            }
            return 1f;
        }
        #endregion

        public bool GetClosestDesertPlayer(float distance)
        {
            IEnumerable<Player> potentialTargets = Main.player.Where(p => p.active && !p.dead && p.ZoneDesert && p.Distance(NPC.Center) < distance);
            if (potentialTargets.Count() == 0)
                return false;
            Player targetChoice = potentialTargets.OrderBy(p => p.Distance(NPC.Center)).FirstOrDefault();
            if (targetChoice == null)
                return false;
            int oldTarget = NPC.target;
            NPC.target = targetChoice.whoAmI;
            if (oldTarget != NPC.target)
                NPC.netUpdate = true;
            return true;
        }

        #region Idle
        public float IdleBetweenAttacks(ref bool retarget)
        {
            retarget = false;
            //Position itself between scarab and scourge
            NPC.position = Vector2.Lerp(Scarabeus.Center, Scourge.Center, 0.5f);
            bool bothBossesIdle = ScourgeIdle && ScarabIdle;

            if (!NPC.HasValidTarget)
            {
                CurrentState = AIState.Despawning; 
                NPC.netUpdate = true;
                return 0f;
            }
            if (!Target.ZoneDesert)
                GetClosestDesertPlayer(16 * 160);
            if (biomeDespawnTimer <= 0 || distanceDespawnTimer <= 0)
            {
                CurrentState = AIState.Despawning;
                NPC.netUpdate = true;
                return 0f;
            }

            if (Counter > 1f && bothBossesIdle && (bool)CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "isScarabOnTopOfTiles", Scarabeus) && Main.netMode != NetmodeID.MultiplayerClient)
            {
                CurrentState = SelectAttack();
                Counter = 0;
                ExtraMemory = 0;
                NPC.netUpdate = true;
                return 0f;
            }

            //Sink DS down when idling
            if (Scourge.WithinRange(Target.Center, 120) && (int)(Scourge.ai[0] / 10) == (int)ScourgeAIState.IdleMovement && Scourge.velocity.Y < 0)
            {
                Scourge.ai[2] -= 0.24f;
            }

            if (!bothBossesIdle)
                return 0f;
            return 1 / (60f * ExtraMemory);
        }

        public void BackToIdle(float idleTimeModifier = 0f)
        {
            if (CurrentState == AIState.Despawning)
                return;

            ExtraMemory = 0;
            Counter = 0;
            CurrentState = AIState.Idle;
            NPC.velocity = Vector2.Zero;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                ExtraMemory = Main.rand.NextFloat(Stat_IdleTimeMin, Stat_IdleTimeMax);
                if (Main.masterMode)
                    ExtraMemory -= Stat_IdleTimeReductionMaster;
                else
                    ExtraMemory -= Stat_IdleTimeReductionExpert;

                ExtraMemory *= Stat_IdleTimePercentAtLowHealth + (1 - Stat_IdleTimePercentAtLowHealth) * NPC.life / (float)NPC.lifeMax;

                ExtraMemory = MathHelper.Max(0.01f, ExtraMemory + idleTimeModifier);
                NPC.netUpdate = true;
            }
            else
                ExtraMemory = Stat_IdleTimeMax + idleTimeModifier;
        }
        #endregion

        #region Send Scourge Flying
        public float angularAcceleration;
        public float angularVelocity;

        public float SendScourgeFlying(ref bool retarget)
        {
            const float fallGravity = 0.4f;
            retarget = false;
            float idealTelegraphPositionX = Scarabeus.Center.X + (Target.Center.X - Scarabeus.Center.X).NonZeroSign() * 300;

            if (Counter == 0 && ExtraMemory == 0)
            {
                //Shockwave slam animation
                SetScarabState(ScarabAIState.Shockwave);
                SetScourgeState(ScourgeAIState.DuoFightFlungUpDigDown);

                NPC.velocity = Vector2.Zero;
                NPC.position.X = Scourge.Center.X + (Target.Center.X - Scarabeus.Center.X).NonZeroSign() * 400f;
                NPC.position.X = Math.Clamp(NPC.position.X, Target.Center.X - 700, Target.Center.X + 700);
            }

            //Wait (Before scarab slammed
            if (ExtraMemory == 0)
            {
                NPC.velocity.Y = 0;
                NPC.rotation = 0;
                NPC.position.Y = Scarabeus.Bottom.Y + 300;

                if (Counter > 20)
                {
                    //Move undergrounds towards scarab
                    NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, (idealTelegraphPositionX - NPC.position.X).NonZeroSign() * 8f, 0.01f);
                    if (Main.rand.Next(25) < Counter)
                        SandRumbles(NPC.Center, 114, 100, Counter % 10 == 0);
                }
            }

            //Timer down to desert scourge being flung up
            else if (ExtraMemory > 0)
            {
                ExtraMemory -= 1;
                NPC.rotation = 0.5f;
                angularAcceleration = 0.002f;
                angularVelocity = 0.12f;

                if (ExtraMemory <= 0)
                {
                    //KABOOM
                    SetScourgeState(ScourgeAIState.DuoFightFlungUp);
                    Scourge.ai[1] = 0;
                    CameraManager.Shake += 30;
                    NPC.velocity = -Vector2.UnitY * 30f;
                    ExtraMemory = -1;
                    Counter = 0;
                    NPC.netUpdate = true;

                    NPC.velocity = FablesUtils.GetArcVel(NPC.Center, (Target.Center + Target.velocity * 50f) with { Y = NPC.Center.Y }, fallGravity, 1200, maxXvel : 40);

                    float direction = NPC.velocity.X.NonZeroSign();

                    float tiltOnEmerge = 0.8f;
                    NPC.rotation = direction > 0 ? tiltOnEmerge : -MathHelper.Pi - tiltOnEmerge;
                    angularAcceleration = 0.001f * direction;
                    angularVelocity = 0.12f * direction;

                    DamageFighter(Stat_ScourgeDamageWhenLaunchedUp, true, 2f);
                    SandRumbles(NPC.Center - Vector2.UnitY * 30, 640, doTileWave: true);
                }
            }

            //Falling down
            else if (ExtraMemory == -1)
            {
                float ticksLeftUntilGroundContact = HowLongUntilScourgeHitsTheGround(out float groundContactRotation, fallGravity);
                groundContactRotation = groundContactRotation.Modulo(MathHelper.TwoPi);

                UpdateFlungScourgeVelocity(ref NPC.velocity, ref angularVelocity, fallGravity);
                NPC.rotation += angularVelocity;

                if (ticksLeftUntilGroundContact < 120)
                    ComputeAngularAcceleration(groundContactRotation, ticksLeftUntilGroundContact);

                if (DidFlungScourgeHitTheFloor(NPC.Center, NPC.velocity))
                {
                    CameraManager.Shake = 30;
                    ExtraMemory = -2;
                    NPC.netUpdate = true;
                    NPC.position.Y += 20f;
                    NPC.velocity.Y = -13f;
                    NPC.velocity.X *= 0.1f;
                    NPC.rotation = FlungUpScourgeIdealEndRotation;
                    (Scourge.ModNPC as DesertScourge).DuoFightBelchProjectiles();
                    CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "doScourgeLandSlamShockwave", Scarabeus, NPC.Center);

                    SoundEngine.PlaySound(InsaneLoudSlamSound, NPC.Center);
                    DamageFighter(Stat_ScourgeDamageWhenHittingGroundFromLaunch, true);

                    //Recoil
                    if ((bool)CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "isScarabOnTopOfTiles", Scarabeus))
                    {
                        Scarabeus.velocity.Y = -16;
                        Scarabeus.position.Y -= 8;
                    }
                }
            }

            else if (ExtraMemory == -2)
            {
                UpdateFlungScourgeVelocity(ref NPC.velocity, ref angularVelocity, fallGravity);
                if (DidFlungScourgeHitTheFloor(Scourge.Center - Vector2.UnitY * 30f, NPC.velocity))
                {
                    CameraManager.Shake = 10;
                    SetScourgeState(ScourgeAIState.IdleMovement);
                    BackToIdle();
                    return 0f;
                }
            }

            return 1f;
        }

        public float FlungUpScourgeIdealEndRotation => NPC.Center.X - Target.Center.X < 0 ? -MathHelper.Pi : MathHelper.TwoPi;

        public void UpdateFlungScourgeVelocity(ref Vector2 velocity, ref float arcVel, float gravity)
        {
            velocity.Y += gravity;
            arcVel += angularAcceleration;
        }

        public bool DidFlungScourgeHitTheFloor(Vector2 center, Vector2 velocity)
        {
            Vector2 groundCheckSize = new Vector2(100, 40);
            Vector2 groundCheckPos = center - groundCheckSize * 0.5f;
            bool ignorePlatforms = Target.Top.Y >= center.Y;
            return velocity.Y > 0 && Collision.SolidCollision(groundCheckPos, (int)groundCheckSize.X, (int)groundCheckSize.Y, !ignorePlatforms);
        }

        public float HowLongUntilScourgeHitsTheGround(out float angle, float gravity)
        {
            Vector2 simVelocity = NPC.velocity;
            Vector2 simPosition = NPC.Center ;
            angle = NPC.rotation;
            float arcVel = angularVelocity;
            float airTime = 0f;

            for (int i = 0; i < 120; i ++)
            {
                if (DidFlungScourgeHitTheFloor(simPosition, simVelocity))
                    return airTime;

                UpdateFlungScourgeVelocity(ref simVelocity, ref arcVel, gravity);
                simPosition += simVelocity;
                angle += arcVel;
                airTime ++;
            }

            return airTime;
        }

        public void ComputeAngularAcceleration(float currentFinalAngle, float timeUntilLanding)
        {
            float idealAngle = FlungUpScourgeIdealEndRotation;
            bool clockwise = angularAcceleration < 0f;

            float angleDiffToIdealLandingAngle = currentFinalAngle.AngleBetween(idealAngle);
            //Don't do any adjustments if the final angle is close enough, otherwise due to float imprecisions we might end up repeatedly adjusting the accel into adding extra 360° spins
            if (Math.Abs(angleDiffToIdealLandingAngle) < 0.02f)
                return;

            //Get the difference in a clockwise/counter clockwise direction only, to know exactly how much of a turn is left to do
            angleDiffToIdealLandingAngle = currentFinalAngle.AngleBetweenDirectional(idealAngle, clockwise);

            //Use the kinematic formula
            float accelBoost = (2 * (angleDiffToIdealLandingAngle)) / MathF.Pow(timeUntilLanding, 2f);
            angularAcceleration += accelBoost;
        }
        #endregion

        #region Electrolunge With Scarab
        public void PositionAtRotationPoint()
        {
            NPC.Center = (Scarabeus.Center + Scourge.Center) / 2f;
            Counter = 0.5f;
            NPC.netUpdate = true;
        }

        public bool ScourgeGrabbedScarab => 
            (CurrentState == AIState.ElectrolungeWithScarab && ExtraMemory == 1) ||  //Electrolunge
            (CurrentState == AIState.DeathAnim && Scourge.ai[0] == (int)ScourgeAIState.DuoFightReachingForScarabHugeLunge && Scourge.ai[2] > 2) || //Grabbed scarab during the lunge
            (Scourge.active && (int)(Scourge.ai[0] / 10) == (int)ScourgeAIState.CutsceneDeath / 10); //Death anim

        private float scarabLingeringElectricGlow = 0f;

        public float ElectrolungeWithScarab(ref bool retarget)
        {
            if (ShouldScarabBeElectrified)
                 DoVisualEffectsOnElectricScarabeus();

            if (Counter == 0 && ExtraMemory == 0)
            {
                //Shockwave slam animation
                SetScourgeState(ScourgeAIState.ElectroLunge);
                NPC.velocity = Vector2.Zero;
            }

            if (ExtraMemory == 0)
            {
                //failsafe
                if ((int)(Scourge.ai[0] / 10) == ((int)ScourgeAIState.IdleMovement / 10))
                    SetScourgeState(ScourgeAIState.ElectroLunge);

                if (Counter > 20 && Scarabeus.ai[0] != (int)ScarabAIState.DuoFightIdleStandStill)
                    SetScarabState(ScarabAIState.DuoFightIdleStandStill);
            }

            //Scarabeus grabbed, DS doing its lunge attack
            if (ExtraMemory == 1)
            {
                NPC.Center = Scourge.Center;
                NPC.rotation = Scourge.rotation;
            }
            else if (ExtraMemory == 2)
            {
                if (Counter < -20)
                {
                    CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "setFrame", Scarabeus, new Point(0, 1));
                    SetScarabState(ScarabAIState.Dig);
                    Scarabeus.ai[2] = 2; //Already digging into the floor
                    ExtraMemory = 3;
                    scarabLingeringElectricGlow = 1f;
                }
                return -1f;
            }
            else if (ExtraMemory >= 3)
            {
                scarabLingeringElectricGlow = 1f;
                //Wait for scarab to do the lightning strike so we can mark it as complete and remove the shader
                return 0;
            }

            return 1f;
        }

        public void GrabScarabeusIntoElectrolunge()
        {
            if (ExtraMemory == 0)
            {
                SetScarabState(ScarabAIState.DuoFightGrabbedByScourge);
                ExtraMemory = 1; //Indicates that scarabeus has been successfully slammed into the floor and now we're just waiting a bit for it to come back up
                CameraManager.Quake += 15f;
            }
        }

        public Vector3 GetScarabPositionWhenHeldByScourge()
        {
            if (ExtraMemory < 2 || CurrentState == AIState.DeathAnim)
            {
                NPC.Center = Scourge.Center;
                NPC.rotation = Scourge.rotation;
            }

            float rotationOffset = 1.5f;
            float distToHead = 89f;
            if (CurrentState == AIState.DeathAnim)
            {
                rotationOffset = Scarabeus.direction > 0 ? -0.5f : -2.8f;
                distToHead = 100;
            }

            Vector2 idealPosition = NPC.Center + NPC.rotation.ToRotationVector2() * distToHead;
            float idealRotation = NPC.rotation + rotationOffset;
            Vector2 offset = new Vector2(0, 0);
            offset.X *= Scarabeus.direction;


            idealPosition += offset.RotatedBy(NPC.rotation - MathHelper.PiOver2);
            return new Vector3(idealPosition.X, idealPosition.Y, idealRotation);
        }

        public void DrawScarabeus(SpriteBatch sb, Vector2 screenPos, Color drawColor)
        {
            CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "renderScarab", Scarabeus, sb, screenPos, drawColor);
        }

        public void SlamScarabeusIntoTheFloor()
        {
            CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "doGroundPoundShockwaves", Scarabeus, 175f, 6, 340f, 30f, true);
            ExtraMemory = 2; //Indicates that scarabeus has been successfully slammed into the floor and now we're just waiting a bit for it to come back up
            Counter = 0;
            NPC.netUpdate = true;
            NPC.Center = Scourge.Center + Vector2.UnitY * 300; //Hide in the ground a bit

            DamageFighter(Stat_ScarabDamageWhenSlammedIntoFloor, false, 1.4f);
        }

        public void ScarabDischargeElectricity()
        {
            BackToIdle();
            NPC.Center = Scarabeus.Center;
            NPC.TargetClosest();

            if (!Main.dedServ)
            {
                CameraManager.Quake += 20;

                SoundEngine.PlaySound(SoundDirectory.CommonSounds.ThunderStrike with { MaxInstances = 20 }, Scarabeus.Center);
                if (Main.IsItStorming)
                    Main.NewLightning();

                Vector2 lightningBoltStart = Scarabeus.Center + new Vector2(Scarabeus.direction * 90, -52);
                Particle thunder = new ThunderboltPrim(lightningBoltStart - Vector2.UnitY * 800f, lightningBoltStart, true, 4, 2);
                ParticleHandler.SpawnParticle(thunder);

                //Burst of dust
                for (int j = 0; j < 15; j++)
                {
                    Vector2 dustPos = lightningBoltStart + Main.rand.NextVector2Circular(6f, 6f);
                    Dust d = Dust.NewDustPerfect(dustPos, DustID.UnusedWhiteBluePurple, (dustPos - lightningBoltStart) * Main.rand.NextFloat(1f, 5f), 200, Color.White, Main.rand.NextFloat(0.9f, 1.4f));
                    d.noLightEmittence = !Main.rand.NextBool(6);
                    d.noLight = true;
                }

                for (int j = 0; j < 4; j++)
                {
                    Vector2 sparkPosition = lightningBoltStart;
                    Vector2 direction = Main.rand.NextVector2CircularEdge(1f, 1f);
                    sparkPosition += direction * Main.rand.NextFloat(2f, 10f);
                    Particle spark = new ElectroFireEtincelle(sparkPosition, direction * 18f * (float)Math.Pow(Main.rand.NextFloat(), 2f), 12);
                    ParticleHandler.SpawnParticle(spark);
                }
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.NewProjectile(Scarabeus.GetSource_FromThis(), Target.Center, Vector2.Zero, ModContent.ProjectileType<DesertScourgeDelayedLightningStrike>(), Stat_LightningBoltDamage / 2, 0, Main.myPlayer, Target.whoAmI, Stat_LightningBoltStrikeDelay, Stat_LightningBoltStrikeDelay - Stat_LightningBoltTrackTime);
                if (Main.expertMode)
                    Projectile.NewProjectile(Scarabeus.GetSource_FromThis(), Target.Center, Vector2.Zero, ModContent.ProjectileType<DesertScourgeDelayedLightningStrike>(), Stat_LightningBoltDamage / 2, 0, Main.myPlayer, Target.whoAmI, Stat_LightningBoltStrikeDelay + Stat_LightningBoltStrikeDelay, Stat_LightningBoltStrikeDelay - Stat_LightningBoltTrackTime);

                if (Main.masterMode)
                    Projectile.NewProjectile(Scarabeus.GetSource_FromThis(), Target.Center, Vector2.Zero, ModContent.ProjectileType<DesertScourgeDelayedLightningStrike>(), Stat_LightningBoltDamage / 2, 0, Main.myPlayer, Target.whoAmI, Stat_LightningBoltStrikeDelay + Stat_LightningBoltStrikeDelay * 1.5f, Stat_LightningBoltStrikeDelay - Stat_LightningBoltTrackTime);
            }
        }

        public void SpawnThunderColumn(Vector2 thunderboltOrigin, float thunderboltHeight, int delay)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                Projectile.NewProjectile(Scarabeus.GetSource_FromThis(), thunderboltOrigin, Vector2.Zero, ModContent.ProjectileType<DesertScourgeDelayedLightningStrike>(), Stat_LightningBoltDamage / 2, 0, Main.myPlayer, Target.whoAmI, 0, 1);
        }

        #region Scarabeus Electrified visuals
        public void DoVisualEffectsOnElectricScarabeus()
        {
            if (Scarabeus.Opacity <= 0.1f || Main.dedServ)
                return;

            //VFX copied from stormlions
            Lighting.AddLight(Scarabeus.Center, new Vector3(0.5f, 0.5f, 2f));
            if (Main.rand.NextBool(5))
            {
                Dust d = Dust.NewDustPerfect(NPC.Center + Main.rand.NextVector2Circular(30f, 20f), DustID.UnusedWhiteBluePurple, NPC.velocity * 0.1f, 200, Color.White, Main.rand.NextFloat(0.7f, 1.4f));
                d.noLightEmittence = !Main.rand.NextBool(6);
                d.noLight = true;
            }

            if (Main.rand.NextBool(200))
                SpawnRandomLightningArcToGround();
        }

        public void SpawnRandomLightningArcToGround()
        {
            int randomX = Main.rand.Next(6, 20);
            if (Main.rand.NextBool())
                randomX *= -1;

            randomX += (int)Scarabeus.Center.X / 16;

            if (WorldGen.SolidTile(randomX, (int)Scarabeus.Center.Y / 16 - 5))
                return;

            for (int j = -5; j < 5; j++)
            {
                if (WorldGen.SolidTile(randomX, (int)Scarabeus.Center.Y / 16 + j))
                {
                    Vector2 zapOrigin = Scarabeus.Center - Vector2.UnitY * 50f + Main.rand.NextVector2Circular(10f, 10f);
                    Particle zap = new ElectricArcPrim(zapOrigin, new Vector2(randomX * 16 + 8, ((int)Scarabeus.Center.Y / 16 + j) * 16), -Vector2.UnitY * 60f, 4f);
                    ParticleHandler.SpawnParticle(zap);
                    SoundEngine.PlaySound(Stormlion.ElectroArcSound, new Vector2(randomX * 16 + 8, ((int)Scarabeus.Center.Y / 16 + j) * 16));
                    break;
                }
            }
        }

        #endregion
        #endregion

        #region Lightbulb Attract Scourge => Gulped => Vomit Scarab
        public float ScourgeHopsBeforeLungingForScarab = 3;

        public float LightbulbAttractScourge(ref bool retarget)
        {
            ref float scourgeState = ref ExtraMemory;
            bool scarabSwarming = Scarabeus.ai[0] == (int)ScarabAIState.Swarm;
            bool scourgeHopping = Scourge.ai[0] == (int)ScourgeAIState.DuoFightReachingForScarabShortHop;
            bool scarabEaten = Scarabeus.ai[0] == (int)ScarabAIState.DuoFightEaten;

            NPC.velocity = Vector2.Zero;

            if (Counter == 0 && ExtraMemory == 0)
            {
                //Get scarab to takeoff in the air before starting the swarm
                SetScarabState(ScarabAIState.DuoFightTakeoff);
                NPC.velocity = Vector2.Zero;
                NPC.position = Scarabeus.Center;
                Counter = 1;
                SetScourgeState(ScourgeAIState.DuoFightReachingForScarab);
            }

            //Scourge is doing little hopes to try and eat scarab while scarab does its swarm attack
            if (scourgeState < 100)
            {
                NPC.Center = Scarabeus.Center;
                //Wait patiently for scarab's swarm attack to start up
                if (!scarabSwarming)
                    return 0f;

                const float TimeBetweenHops = 30f;

                if (!scourgeHopping && Counter > TimeBetweenHops)
                {
                    if (scourgeState < ScourgeHopsBeforeLungingForScarab)
                    {
                        //Small leap to try and nibble at scarab
                        (Scourge.ModNPC as DesertScourge).DuoFightHopToReachScarab((int)scourgeState);
                        scourgeState++;
                    }
                    else
                    {
                        //Transition into big lunge to gobble it up
                        ResetScourgeMemory();
                        ResetScourgeTimer();
                        SetScourgeState(ScourgeAIState.DuoFightReachingForScarabHugeLunge);
                        scourgeState = 100;
                        Counter = 0;
                        NPC.netUpdate = true;
                    }
                }

                if (scourgeHopping)
                {
                    if (scourgeState <= ScourgeHopsBeforeLungingForScarab)
                        Counter = 1;
                }
            }

            //Doing lunge to gobble up scarab, waiting for scourge to go back into the ground
            else if (scourgeState == 100)
            {
                NPC.Center = Scourge.Center;
                if (ScourgeIdle)
                {
                    SetScourgeState(ScourgeAIState.PreyBelch);
                    scourgeState = 101;
                }
            }
            else
                NPC.Center = Scourge.Center;

            if (scarabEaten && !Main.dedServ)
            {
                DesertScourge scourge = (Scourge.ModNPC as DesertScourge);
                float fireVelocity = scourge.AIState == DesertScourge.ActionState.PreyBelch ? -3f : -13f;

                if (scourge.AIState == DesertScourge.ActionState.PreyBelch && Main.rand.NextBool(3))
                    return 1f;

                for (int i = 0; i < 6f; i++)
                {
                    if (Main.rand.NextBool(6 - i))
                        continue;

                    float segmentIndex = Math.Min(i, scourge.segmentPositions.Length - 1);
                    Vector2 segmentPos = scourge.SegmentPosition(segmentIndex);
                    float segmentRotation = scourge.SegmentRotation(segmentIndex);

                    bool insideTiles = FablesUtils.TileCollision(segmentPos - Vector2.One * Scourge.width * 0.5f, Scourge.width, Scourge.height, out bool onlyInsideTopSurfaces);
                    if (onlyInsideTopSurfaces)
                        insideTiles = false;
                    if (insideTiles)
                        continue;

                    CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "doBurnParticles", Scarabeus, segmentPos, segmentRotation.ToRotationVector2() * fireVelocity, 50f);
                }
            }

            return 1f;
        }

        public void ScarabeusStartLightbulb()
        {
            SetScarabState(ScarabAIState.Swarm);
        }

        public void GobbleUpScarab()
        {
            bool death = CurrentState == AIState.DeathAnim;

            SetScarabState(death ? ScarabAIState.DuoFightDeathAnim : ScarabAIState.DuoFightEaten);

            Scarabeus.Opacity = death ? 1f : 0f;
            CameraManager.Shake += 20;
            DamageFighter(Stat_ScarabDamageWhenEatenWhole, false, 1.4f);

            if (death)
                CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "spawnEltronGore", Scarabeus, Scourge.velocity);
        }

        public void PukeScarabeusOut(Vector2 spitAreaCenter)
        {
            NPC.Center = Scourge.Center;
            NPC.rotation = Scourge.rotation;
            Vector3 scarabPos = GetScarabPositionWhenHeldByScourge();
            CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "getPukedOut", Scarabeus, new Vector2(scarabPos.X, scarabPos.Y), spitAreaCenter);
            DamageFighter(Stat_ScourgeDamageWhenRegurgitatingScarab, true, 1f);
            BackToIdle();

            Vector2 firebreathCenter = Scourge.Center + Scourge.rotation.ToRotationVector2() * 40f;

            for (int i = 0; i < 16f; i++)
            {
                CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "doBurnParticles", Scarabeus, firebreathCenter, (Scourge.rotation + Main.rand.NextFloat(-0.4f, 0.4f)).ToRotationVector2() * -33f, 50f);
            }
        }

        public void EjectGunk(bool finalBurst = false)
        {
            //No gunk in normal <3
            if (!Main.expertMode || Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int gunkType = ModContent.ProjectileType<GunkChunk>();
            Vector2 scarabCenter = Scarabeus.Center;
            Vector2 scarabVelocityInfluence = Scarabeus.velocity * 0.2f;

            for (int i = 0; i < 4; i++)
            {
                Vector2 launchDirection = Vector2.UnitX.RotatedBy(MathHelper.PiOver4 + MathHelper.PiOver2 * (i / 3f) + Main.rand.NextFloat(-0.3f, 0.3f));
                launchDirection.Y *= -1;
                launchDirection.Y -= 0.5f;

                Projectile.NewProjectile(Scarabeus.GetSource_FromThis(), scarabCenter + launchDirection * Main.rand.NextFloat(30f, 56f), launchDirection * Main.rand.NextFloat(1.6f, 4.4f) + scarabVelocityInfluence, gunkType, DesertScourge.PreyBelch_AntlionChunkDamage / 2, 4, Main.myPlayer, Main.rand.Next(3));
            }
        }
        #endregion

        #region Pincer lunges
        private bool joustDidDamage = false;

        public float JoustAttack(ref bool retarget, bool scarabLeading)
        {
            //ScourgeFirst means that scourge will start its lunge from the right overshooting above the player, and be followed up by scarab immediately swooping in from the left
            //ScarabFirst means that scarab will do its swoop from the right, aimed at the player, and then it'll be followed up by scourge lunging from the left aimed at the player

            ref float dashCount = ref ExtraMemory;
            bool scarabInAir = Scarabeus.ai[0] == (int)ScarabAIState.DuoFightFollowLeader;
            bool scarabCharging = Scarabeus.ai[0] == (int)ScarabAIState.SwoopDash;
            bool scourgeCharging = Scourge.ai[0] == (int)ScourgeAIState.LeviathanLunge_Lunge;
            Scourge.target = NPC.target;

            Vector2 idealPosition = Target.Center - Vector2.UnitY * 300f;
            idealPosition.X += 600f * (scarabLeading ? 1 : -1);
            if (Scarabeus.ai[1] >= 0)
                NPC.Center = Vector2.Lerp(NPC.Center, idealPosition, 0.03f);

            if (Counter == 0 && ExtraMemory == 0)
            {
                //Get scarab to takeoff in the air before starting the swarm
                SetScarabState(ScarabAIState.DuoFightTakeoff);
                ResetScourgeTimer();
                ScourgePrepareForLeviathanLunge();
                NPC.Center = idealPosition;
                Counter = 1;
            }

            switch (dashCount)
            {
                case 0:
                    joustDidDamage = false;
                    if (scarabLeading && scarabInAir && ScarabCloseEnoughToTarget(22) && Counter > 30)
                    {
                        if (Scarabeus.ai[1] >= 0)
                        {
                            //negative counter values to signify a countdown to the dash
                            Scarabeus.ai[1] = -40;
                            Scarabeus.netUpdate = true;
                        }
                    }

                    if (scarabLeading&& Scarabeus.ai[1] == -1)
                        ScarabeusStartSwoop();
                    break;
                case 1:
                    //Scarab does followup swoop
                    if (!scarabLeading && Counter > Math.Max(65, 80 - DifficultyScale * 5))
                        ScarabeusStartSwoop();
                    break;
            }

            //Check if they intersect each other and deal damage if so
            if (!joustDidDamage && ((scarabLeading && scarabCharging) || (!scarabLeading && scourgeCharging)))
            {
                Rectangle scarabHitbox = Scarabeus.Hitbox;
                scarabHitbox.Inflate(5, 5);
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC n = Main.npc[i];
                    if (n.active && _desertScourgeSegmentTypes[n.type] && scarabHitbox.Intersects(n.Hitbox))
                    {
                        DamageFighter(Stat_JoustDamage, scarabLeading);
                        joustDidDamage = true;
                        break;
                    }
                }
            }

            if (dashCount >= 2)
            {
                BackToIdle();
                return 0f;
            }
            return 1f;
        }

        public void ScourgePrepareForLeviathanLunge()
        {
            DesertScourge dscourge = Scourge.ModNPC as DesertScourge;

            dscourge.rotationAxis = Vector2.Zero;
            dscourge.movementTarget = Vector2.Zero;
            dscourge.ExtraMemory = CurrentState == AIState.JoustScourgeFirst ? 1 : -1;
            dscourge.SubState = DesertScourge.ActionState.LeviathanLunge_TransitionIntoAttack;
            Scourge.netUpdate = true;
        }

        public void ScourgeStartLunge()
        {
            ExtraMemory++;
            Counter = 0;
            NPC.netUpdate = true;
        }

        public bool ScarabCloseEnoughToTarget(float minDist = 5f, float velocityPortion = 0.4f) => (Scarabeus.Center - NPC.Center).Length() - Scarabeus.velocity.Length() * velocityPortion <= minDist;

        public bool ScourgeBlockedFromLunging(out bool doTelegraphEffects, out float maxAttackTimer)
        {
            doTelegraphEffects = true;
            maxAttackTimer = 1f;

            if (CurrentState is not (AIState.JoustScourgeFirst or AIState.JoustScarabFirst))
                return false;

            //When scourge jumps first it is not blocked
            if (CurrentState == AIState.JoustScourgeFirst)
            {
                //Don't block it after it started
                if (Scourge.ai[1] > 0.1f)
                    return false;

                doTelegraphEffects = false;
                maxAttackTimer = 0f;
                float scarabDistanceFromTarget = (Scarabeus.Center - NPC.Center).Length() - Scarabeus.velocity.Length() * 0.4f;
                return Counter < 6 || !ScarabCloseEnoughToTarget(12f + DifficultyScale * 3f);
            }

            //Wait for scarab & then some
            else
            {
                doTelegraphEffects = Counter < 13;
                maxAttackTimer = 0.16f;
                return ExtraMemory < 1;
            }

            return false;
        }

        public void ScarabeusHoverInAir()
        {
            SetScarabState(ScarabAIState.DuoFightFollowLeader);
        }

        public void ScarabeusStartSwoop()
        {
            ExtraMemory++;
            Counter = 0;
            NPC.netUpdate = true;
            CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "startJoustSwoop", Scarabeus, Target.Center);
        }
        #endregion

        #region Bowling Jumps
        public float BowlingSlamChainAttack(ref bool retarget)
        {
            ref float bowlingState = ref ExtraMemory;
            NPC.velocity = Vector2.Zero;

            if (bowlingState == 0 && Counter == 0)
            {
                Counter = 1;
                SetScarabState(ScarabAIState.Roll);
                ResetScourgeMemory();
                ResetScourgeTimer();
                SetScourgeState(ScourgeAIState.DuoFightArcingSlam);
            }

            switch (bowlingState)
            {
                //Wait for scarab to start its roll
                case 0:
                    break;

                //Scarab started its roll
                case 1:

                    float almostFinishedCounter = Utils.GetLerpValue(30f, -4f, Counter, true);
                    Vector2 finalScourgePos = NPC.Center - Vector2.UnitY * 150f;

                    finalScourgePos.X -= Scarabeus.direction * 140f;

                    finalScourgePos.X += Scarabeus.direction * 260f * (1 -  MathF.Pow(almostFinishedCounter, 1.4f));
                    finalScourgePos.Y += MathF.Pow(1 - almostFinishedCounter, 2.5f) * 500f;

                    NPC.rotation =  -MathHelper.PiOver2 - 0.7f * MathF.Pow(almostFinishedCounter, 0.6f) * Scarabeus.direction;
                    Scourge.Center = finalScourgePos;

                    //Tick down counter
                    return -1f;

            }

            return 1f;
        }

        public void RegisterScarabRollTarget(Vector2 rollFinalPosition, float ticksToFinalPosition)
        {
            NPC.Center = rollFinalPosition;
            NPC.rotation = -MathHelper.PiOver2;
            ExtraMemory++;
            Counter = ticksToFinalPosition;
            NPC.netUpdate = true;
            Scourge.ai[3] = 1;
            return;
        }

        public void BonkScourgeOut(Vector2 bounceTarget, float ticksToBounceLand)
        {
            DamageFighter(Stat_ScourgeDamageWhenRollBonkedByScarab, true, 1.6f);
            (Scourge.ModNPC as DesertScourge).DuoFightStartArcSlam(bounceTarget, ticksToBounceLand);
            CameraManager.Quake += 20;
            BackToIdle();
        }
        #endregion

        #region Death
        public bool JustDied;

        //Scourge can NOT start dying while its being flung up, it would look too strange
        public bool IsAllowedToStartDying => CurrentState != AIState.SendScourgeFlying || Scourge.ai[0] != (int)ScourgeAIState.DuoFightFlungUp;
        public bool ScourgeCaughtScarab => Scourge.active && (Scarabeus.ai[0] == (int)ScarabAIState.DuoFightEaten || Scarabeus.ai[0] == (int)ScarabAIState.DuoFightGrabbedByScourge || Scarabeus.ai[0] == (int)ScarabAIState.DuoFightDeathAnim);
        public bool ScarabeusFlying => (ScarabAIState)(Scarabeus.ai[0]) is ScarabAIState.DuoFightFollowLeader or ScarabAIState.Swarm or ScarabAIState.SwoopDash or ScarabAIState.DuoFightDeathSwarm;

        public int GetScarabDeathState
        {
            get
            {
                int scarabState = Scarabeus.ai[0] == (int)ScarabAIState.DuoFightDeathAnim ? (Scarabeus.ai[2] == 0 ? 3 : 4) : //Dying in scarab's maw
                ScourgeCaughtScarab ? 2 : //Caught by scarab but not in the death pose
                Scarabeus.ai[0] == (int)ScarabAIState.DuoFightDeathSwarm ? 1 : //In the air trying to get scourge's attentipn
                0; //Not doing any of that
                return scarabState;
            }
        }

        public int GetScourgeDeathState
        {
            get
            {
                int scourgeState = (int)(Scourge.ai[0] / 10) == ((int)ScourgeAIState.CutsceneDeath / 10) ? 3 : //Doing the death anim
                ScourgeCaughtScarab ? 2 : //Got scarab in its jaws
                Scourge.ai[0] == (int)ScourgeAIState.DuoFightReachingForScarabHugeLunge ? 1 //Trying to eat scarab
                : 0;
                return scourgeState;
            }
        }

        public float DeathAnimation(ref bool retarget)
        {
            if (ScourgeCaughtScarab)
            {
                NPC.Center = Scourge.Center;
                NPC.rotation = Scourge.rotation;
            }

            //Scourge goes underground ->
            //Scarab Launches in the air ->
            //Scarab does swarm attack ->
            //Scourge leaps up to eat it, creating gores of the eltra and wing -> 
            //Scourge enters death anim, falling back down to the ground, before doing the electrolunge fakeout ->
            //Scourge dies, scarab dies

            int scarabState = GetScarabDeathState;
            int scourgeState = GetScourgeDeathState;

            if (Scarabeus.active)
            {
                switch (scarabState)
                {
                    //Take off whenever idle
                    case 0:
                        //Go immediately into swarm if in the air
                        if (ScarabeusFlying)
                        {
                            //Keep the same counter when transitionning from regular swarm -> death swarm
                            float attackTimer = Scarabeus.ai[0] == (int)ScarabAIState.Swarm ? Scarabeus.ai[1] : 0f;
                            SetScarabState(ScarabAIState.DuoFightDeathSwarm);
                            Scarabeus.ai[1] = attackTimer;
                        }

                        //Otherwise take off asap when on the ground!
                        else if (ScarabIdlebroad && (bool)CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "isScarabOnTopOfTiles", Scarabeus))
                            SetScarabState(ScarabAIState.DuoFightTakeoff);
                        break;
                    case 1:
                        //Wait for scourge
                        break;
                    case 2:
                        if (Scarabeus.ai[0] != (int)ScarabAIState.DuoFightDeathAnim && FablesUtils.TileFillPercent(Scarabeus.position, Scarabeus.width, Scarabeus.height) > 0.8f)
                            SetScarabState(ScarabAIState.DuoFightDeathAnim);
                        break;
                    case 3:
                        //change state to fully burnt detached from scourge
                        if (!Scourge.active)
                        {
                            Scarabeus.ai[2] = 1;
                        }
                        break;
                    case 4:
                        NPC.Center = Scarabeus.Center;
                        break;
                }
            }

            if (Scourge.active)
            {
                switch (scourgeState)
                {
                    case 0:
                        //Sink into the ground, preparing to lunge and eat scarab
                        if (Scourge.ai[0] != (int)ScourgeAIState.DuoFightReachingForScarab)
                        {
                            SetScourgeState(ScourgeAIState.DuoFightReachingForScarab);
                            ResetScourgeMemory();
                            Counter = 0;
                        }

                        if (!ScarabeusFlying)
                            Counter = 0;
                        //Leap up to eat scarab
                        else if (scarabState == 1 && Counter > 40)
                        {
                            ResetScourgeMemory();
                            ResetScourgeTimer();
                            SetScourgeState(ScourgeAIState.DuoFightReachingForScarabHugeLunge);
                            Scourge.ai[3] = 1; //Skip the part where its digging underground
                            Counter = 0;
                        }
                        break;

                    case 1:
                        //Wait for scourge to do its jump and gobble scarab
                        break;

                    //Scarab has been gobbled, so let's just go into the death anim now!!!
                    case 2:
                        ResetScourgeTimer();
                        ResetScourgeMemory();
                        SetScourgeState(ScourgeAIState.CutsceneDeath);
                        break;
                    case 3:
                        if (Scarabeus.ai[0] != (int)ScarabAIState.DuoFightDeathAnim && Scourge.ai[0] == (int)ScourgeAIState.CutsceneDeath_Position)
                            SetScarabState(ScarabAIState.DuoFightDeathAnim);
                        break;
                }
            }

            if (!Scourge.active && !Scarabeus.active)
            {
                NPC.life = 0;
                NPC.checkDead();
                NPC.HitEffect();
            }

            return 1f;
        }

        public void ScarabeusStartDeathSwarm()
        {
            SetScarabState(ScarabAIState.DuoFightDeathSwarm);
        }

        public override bool CheckDead()
        {
            if (CurrentState != AIState.DeathAnim || JustDied)
            {
                NPC.life = 1;
                Scarabeus.life = 1;
                Scourge.life = 1;
                DesertScourge ds = (Scourge.ModNPC as DesertScourge);
                ds.RecursivelyKeepSegmentsAlive(ds.nextHitbox);

                for (int i = 0; i < NPC.maxBuffs; i++)
                {
                    Scourge.buffTime[i] = 0;
                    Scarabeus.buffTime[i] = 0;
                }

                //Can't start dying while desert scourge is tumbling down
                if (!IsAllowedToStartDying || CurrentState == AIState.Despawning)
                    return false;

                ds.SetDontTakeDamage(true);
                ds.segmentDamage[0] = Math.Max(ds.segmentDamage[0], 2f); //The DS death anim has the half skull face so

                Scarabeus.dontTakeDamage = true;
                Scarabeus.immortal = true;
                Scourge.immortal = true;
                CurrentState = AIState.DeathAnim;
                Counter = 0;
                ExtraMemory = 0;
                JustDied = true;
                NPC.immortal = true;

                int scarabState = GetScarabDeathState;
                int scourgeState = GetScourgeDeathState;

                //If scourge already has scarab in its jaws, immediately skip to the death anim!
                if (ScourgeCaughtScarab)
                {
                    CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "spawnEltronGore", Scarabeus, Scourge.velocity);
                    ResetScourgeTimer();
                    ResetScourgeMemory();
                    SetScourgeState(ScourgeAIState.CutsceneDeath);
                    return false;
                }

                //If scarabeus is flying, do the death swarm while waiting for scourge to kill it
                if (ScarabeusFlying)
                {
                    //Keep the same counter when transitionning from regular swarm -> death swarm
                    float attackTimer = Scarabeus.ai[0] == (int)ScarabAIState.Swarm ? Scarabeus.ai[1] : 0f;
                    SetScarabState(ScarabAIState.DuoFightDeathSwarm);
                    Scarabeus.ai[1] = attackTimer;
                }
                //Otherwise, take off and get ready for the death swarm
                else if (ScarabIdlebroad && (bool)CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "isScarabOnTopOfTiles", Scarabeus))
                    SetScarabState(ScarabAIState.DuoFightTakeoff);
                else if (Scarabeus.ai[0] == (int)ScarabAIState.Shockwave || Scarabeus.ai[0] == (int)ScarabAIState.DuoFightSpawnAnim)
                    SetScarabState(ScarabAIState.DuoFightTakeoff);


                //Nothing to do with scourge if it's presently lunging up to eat scarab <3
                if (Scourge.ai[0] == (int)ScourgeAIState.DuoFightReachingForScarabHugeLunge)
                    return false;

                //otherwise, dig down into the ground, to come up and eat scarab later
                if (Scourge.ai[0] != (int)ScourgeAIState.DuoFightReachingForScarab)
                {
                    SetScourgeState(ScourgeAIState.DuoFightReachingForScarab);
                    ResetScourgeMemory();
                    Counter = 0;
                }
                return false;
            }

            if (Scourge.active || Scarabeus.active)
                return false;

            WorldProgressionSystem.DefeatedScourgeVsScarab = true;
            return true;
        }

        public override void HitEffect(NPC.HitInfo hit)
        {
            if (Main.dedServ)
                return;
            if (NPC.life <= 0 && CurrentState == AIState.DeathAnim && !Scourge.active)
                SoundEngine.PlaySound(DeathStingerSound, NPC.Center);
        }
        #endregion

        public override LocalizedText DeathMessage => Mod.GetLocalization("Extras.ScourgeVsScarabDeathMessage");

        private bool CustomDeathMessage(Player player, double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genGore, ref PlayerDeathReason damageSource)
        {
            if (damageSource.TryGetCausingEntity(out Entity damageDealer) && damageDealer is NPC npc)
            {
                if ((npc.type == ScarabType && (bool)CalamityFables.SpiritReforged.Call("fablescrossmod.kaiju", "isFightingScourge", npc)) ||
                    (npc.type == ScourgeType && (npc.ModNPC as DesertScourge).FightingScarabeus))
                {
                    damageSource.CustomReason = Language.GetText("Mods.CalamityFables.Extras.DeathMessages.KaijuBattle." + Main.rand.Next(1, 6).ToString()).ToNetworkText(player.name);
                }
            }

            return true;
        }


        private void SelectMusic()
        {
            if (Main.gameMenu)
                return;
            NPC npc = Main.npc.Where(n => n.active && n.type == Type && n.Distance(Main.LocalPlayer.Center) < 5000f).OrderBy(n => n.Distance(Main.LocalPlayer.Center)).FirstOrDefault();
            if (npc == null || npc == default)
                return;

            ScourgeVsScarab vs = npc.ModNPC as ScourgeVsScarab;
            DesertScourge scourge = vs.Scourge.ModNPC as DesertScourge;

            //Regularly set the music
            if (vs.Music != -1)
            {
                if (vs.CurrentState == AIState.SpawnAnim && vs.Counter < spawnDelayTime)
                {
                    int prevMusic = 0;
                    //Keep the music as whatever it was before the fight started
                    if (Main.curMusic != 0)
                        prevMusic = Main.curMusic;

                    //Force the music to not change, and slowly quiet it
                    Main.newMusic = prevMusic;
                    Main.musicFade[prevMusic] -= (1 / spawnDelayTime) * Utils.GetLerpValue(0f, spawnDelayTime * 0.8f, vs.Counter, true) * 5f;
                    if (Main.musicFade[prevMusic] < 0)
                        Main.musicFade[prevMusic] = 0;

                    //Flat out cut it out for the passive fight start / for the last 0.2% of the time
                    if (vs.Counter > spawnDelayTime * 0.8f)
                    {
                        Main.newMusic = 0;
                        Main.musicFade[prevMusic] = 0;
                    }

                    return;
                }

                //When dying fade into the plonky music
                if (vs.CurrentState == AIState.DeathAnim && scourge.AIState == DesertScourge.ActionState.CutsceneDeath && (int)scourge.SubState >= (int)ScourgeAIState.CutsceneDeath_Peek)
                {
                    Main.newMusic = MusicLoader.GetMusicSlot(CalamityFables.Instance, "Sounds/Music/ScourgeVsScarabDeath");

                    //Start pre-faded
                    float quickFadeTreshold = scourge.SubState == DesertScourge.ActionState.CutsceneDeath_Peek ? Utils.GetLerpValue(0f, 0.3f, scourge.AttackTimer, true) : 1f;
                    quickFadeTreshold = MathF.Pow(quickFadeTreshold, 2f);

                    Main.musicFade[Main.newMusic] = Math.Max(quickFadeTreshold, Main.musicFade[Main.newMusic]);
                    Main.musicFade[vs.Music] = Math.Min(1 - quickFadeTreshold, Main.musicFade[vs.Music]);
                }

                //Otherwise play the default track
                else
                {
                    Main.newMusic = vs.Music;
                    Main.musicFade[Main.newMusic] = 1;
                }
            }
        }

        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write((int)LastAttack);
            writer.Write(ExtraMemory);
            writer.Write(angularVelocity);
            writer.Write(angularAcceleration);
            writer.Write(joustDidDamage);
            writer.Write(NPC.immortal);
            writer.Write(biomeDespawnTimer);
            writer.Write(distanceDespawnTimer);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            LastAttack = (AIState)reader.ReadInt32();
            ExtraMemory = reader.ReadSingle();
            angularVelocity = reader.ReadSingle();
            angularAcceleration = reader.ReadSingle();
            joustDidDamage = reader.ReadBoolean();
            NPC.immortal = reader.ReadBoolean();
            biomeDespawnTimer = reader.ReadInt32();
            distanceDespawnTimer = reader.ReadInt32();
        }

        #region Loot
        public static int TrophyType;
        public static int RelicType;

        public override void ModifyNPCLoot(NPCLoot npcLoot)
        {
            npcLoot.Add(TrophyType);
            npcLoot.Add(ItemDropRule.MasterModeCommonDrop(RelicType));

            //npcLoot.Add(ItemDropRule.MasterModeDropOnAllPlayers(ModContent.ItemType<StormlionChewtoy>(), 4));
        }
        #endregion
    }
}