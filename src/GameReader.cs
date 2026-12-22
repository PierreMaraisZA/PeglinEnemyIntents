using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Battle;
using Battle.Enemies;
using Battle.Enemies.Behaviours;
using Battle.Enemies.C20Upgrades;
using Battle.Enemies.StatusEffects;
using Battle.EnemyBehaviours;
using Battle.StatusEffects;
using Challenges;
using Cruciball;
using HarmonyLib;
using Battle.Enemies.Behaviours.SpiritOfRadia;
using I2.Loc;
using PeglinEnemyIntents.Core;
using Relics;
using UnityEngine;

namespace PeglinEnemyIntents
{
    /// <summary>
    /// Copies the live battle into a <see cref="Board"/> for the simulator. Reads only: it never calls a game method
    /// that changes state (the few alternate-action conditions that would are worked out here instead).
    /// </summary>
    internal sealed class GameReader
    {
        private readonly Dictionary<int, Enemy> _enemiesById = new Dictionary<int, Enemy>();
        private StatusEffectData _statusData;
        private PlayerStatusEffectController _playerStatus;
        private EnemyManager _manager;
        private PegManager _pegs;
        private readonly Dictionary<int, int> _breathHits = new Dictionary<int, int>();

        public IReadOnlyDictionary<int, Enemy> EnemiesById => _enemiesById;

        public void Forget()
        {
            _enemiesById.Clear();
            _statusData = null;
            _playerStatus = null;
            _manager = null;
            _pegs = null;
        }

        /// <summary>The board right now, or null when there's no battle with slots.</summary>
        /// <param name="turnStarted">True from the TakeTurns patch, where the game has already applied the challenge Strength.</param>
        public Board Read(EnemyManager manager, bool turnStarted = false)
        {
            _enemiesById.Clear();
            if (manager != _manager)
            {
                _pegs = null;
                _breathHits.Clear();
            }
            _manager = manager;
            if (manager == null)
            {
                return null;
            }
            EnemyManager.EnemySlot[] ground = Reflect.Get<EnemyManager.EnemySlot[]>(manager, "_groundSlots");
            EnemyManager.EnemySlot[] flying = Reflect.Get<EnemyManager.EnemySlot[]>(manager, "_flyingSlots");
            EnemyManager.EnemySlot[] stationary = Reflect.Get<EnemyManager.EnemySlot[]>(manager, "_stationarySlots");
            if (ground == null)
            {
                return null;
            }
            int slots = ground.Length;
            var board = new Board(slots)
            {
                EnemyCount = manager.Enemies?.Count ?? 0,
                DamagedEnemyCount = SafeDamagedCount(manager),
                ExtraStrength = turnStarted ? 0f : ChallengeStrength() * PlayerStatusFactor(manager),
            };
            AddSpecialMovers(board, manager);
            Fill(board.Ground, ground);
            Fill(board.Flying, flying);
            Fill(board.Stationary, stationary);
            return board;
        }

        private void Fill(EnemyState[] row, EnemyManager.EnemySlot[] slots)
        {
            if (slots == null)
            {
                return;
            }
            for (int i = 0; i < row.Length && i < slots.Length; i++)
            {
                Enemy enemy = slots[i]?.Enemy;
                if (enemy == null)
                {
                    continue;
                }
                int id = enemy.GetInstanceID();
                if (!_enemiesById.ContainsKey(id))
                {
                    _enemiesById[id] = enemy;
                }
                row[i] = ReadEnemy(enemy, id);
            }
        }

        private static int SafeDamagedCount(EnemyManager manager)
        {
            try
            {
                return manager.NumDamagedEnemies();
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>
        /// The "enemies do more damage" challenge gives every enemy 1 Strength right before they act, on odd shots. The
        /// shot counter goes up when Peglin fires, so while aiming the coming shot is counted too.
        /// </summary>
        private static float ChallengeStrength()
        {
            try
            {
                if (ChallengeManager.Instance == null || !ChallengeManager.Instance.AttemptCheckChallenge(ChallengeEffect.ENEMIES_DO_MORE_DAMAGE))
                {
                    return 0f;
                }
                int shots = BattleController.ShotCount;
                if (BattleController.CurrentBattleState == BattleController.BattleState.AWAITING_SHOT)
                {
                    shots++;
                }
                return shots % 2 == 1 ? 1f : 0f;
            }
            catch (Exception)
            {
                return 0f;
            }
        }

        /// <summary>The relic that doubles statuses from Peglin's side, which the challenge Strength counts as.</summary>
        private static float PlayerStatusFactor(EnemyManager manager)
        {
            foreach (Enemy enemy in manager.Enemies)
            {
                if (enemy != null && enemy.relicManager != null)
                {
                    return enemy.relicManager.RelicEffectActive(RelicEffect.DOUBLE_STATUS_EFFECTS) ? 2f : 1f;
                }
            }
            return 1f;
        }

        /// <summary>What Enemy.ApplyStatusEffect multiplies a gain by: 0 when immune, 2 for enemies with double stats.</summary>
        private static int GainFactor(Enemy enemy, StatusEffectType type)
        {
            StatusEffectImmunity immunities = Reflect.Get<StatusEffectImmunity>(enemy, "_statusEffectImmunities");
            if (immunities != null && immunities.Immunities != null && Array.IndexOf(immunities.Immunities, type) >= 0)
            {
                return 0;
            }
            return enemy.GetComponent<EnemyGetsDoubleStats>() != null ? 2 : 1;
        }

        private static int StrengthIn(StatusEffect[] statuses)
        {
            int strength = 0;
            if (statuses != null)
            {
                foreach (StatusEffect status in statuses)
                {
                    if (status != null && status.EffectType == StatusEffectType.Strength)
                    {
                        strength += status.Intensity;
                    }
                }
            }
            return strength;
        }

        /// <summary>
        /// Hits in the mines dragon's fire breath. Each is an animation event, so they're counted in its animations.
        /// </summary>
        private int BreathHits(MinesDragonBoss dragon)
        {
            int id = dragon.GetInstanceID();
            if (_breathHits.TryGetValue(id, out int hits))
            {
                return hits;
            }
            Animator animator = Reflect.Get<Animator>(dragon, "_anim");
            RuntimeAnimatorController controller = animator != null ? animator.runtimeAnimatorController : null;
            if (controller == null)
            {
                return 1;
            }
            foreach (AnimationClip clip in new HashSet<AnimationClip>(controller.animationClips))
            {
                foreach (AnimationEvent e in clip.events)
                {
                    if (e.functionName == nameof(MinesDragonBoss.FlameDamageTick) || e.functionName == nameof(MinesDragonBoss.FinalFlameDamageTick))
                    {
                        hits++;
                    }
                }
            }
            ModLog.Info($"The mines dragon's fire breath hits {hits} times.");
            hits = Math.Max(1, hits);
            _breathHits[id] = hits;
            return hits;
        }

        private EnemyState ReadEnemy(Enemy enemy, int id)
        {
            EnemyAttack attack = Reflect.Get<EnemyAttack>(enemy, "_enemyAttack");
            var state = new EnemyState
            {
                Id = id,
                Name = enemy.name,
                Alive = enemy.CurrentHealth > 0f,
                HasAttack = attack != null,
                CanAttack = enemy.canAttack,
                Stunned = enemy.HasEffect(StatusEffectType.Stunned),
                Thorned = enemy.HasEffect(StatusEffectType.Thorned),
                SkipNextAction = Reflect.Get(enemy, "_skipActionThisTurn", false),
                IsOnlyRanged = enemy.IsOnlyRanged,
                RangeOverMelee = enemy.RangeOverMelee,
                UseRangedForMelee = enemy.useRangedAttackForMelee,
                AttackRange = enemy.AttackRange,
                AttackAssetRange = attack != null ? attack.AttackRange : 0,
                FreeMovement = enemy.FreeMovement,
                DefaultMovement = enemy.defaultMovement,
                MaxMovement = enemy.MaxMovement,
                MoveAndShoot = enemy is WalkEnemy walker && walker.MoveAndShoot,
                ChargeLength = enemy.AttackChargeLength,
                CurrentCharge = enemy.currentChargeTime,
                MeleeDamage = enemy.DamagePerMeleeAttack,
                RangedDamage = enemy.DamagePerRangedAttack,
                Strength = enemy.GetDamageBuff(),
                StrengthFactor = GainFactor(enemy, StatusEffectType.Strength),
                DiesAfterMelee = enemy.destroyAfterAttack,
                DamageMultiplier = BattleController.isMinibossBattle ? MinibossMultiplier(enemy) : 1f,
                ExtraAttacks = Reflect.Get(enemy, "_extraAttacks", 0),
                MissChance = enemy.HasEffect(StatusEffectType.Blind) ? Mathf.Clamp01(enemy.GetEffectIntensity(StatusEffectType.Blind) * 0.01f) : 0f,
                MeleeIgnoresBlind = enemy.GetComponent<MeleeAttackImmuneToBlind>() != null,
                Unblockable = enemy.UnblockableAttacks,
                DamagesMaxHp = enemy.damagesMaxHp,
            };

            BuffAlliesBehaviour buff = Reflect.Get<BuffAlliesBehaviour>(enemy, "_buffAlliesBehaviour");
            if (buff != null)
            {
                state.BuffAllies = new Countdown { Interval = buff.buffInterval, TurnsSince = buff.turnsSinceBuff };
                state.BuffAmount = buff.buffAmount + StrengthIn(buff.additionalStatuses);
                state.BuffAfterMelee = buff.buffAfterMeleeAttack;
                state.BuffAlliesRequired = buff.numAlliesRequired;
            }
            HealAlliesBehaviour heal = Reflect.Get<HealAlliesBehaviour>(enemy, "_healAlliesBehaviour");
            if (heal != null)
            {
                state.HealAllies = new Countdown { Interval = Mathf.RoundToInt(heal.healInterval), TurnsSince = Mathf.FloorToInt(heal.turnsSinceHeal) };
                state.HealAmount = heal.healAmount;
                state.HealPerStrength = heal.damageBuffHealMod;
                state.HealDamagedRequired = heal.numDamagedAlliesRequired;
            }
            ApplyStatusEffectsToPlayerBehaviour debuff = Reflect.Get<ApplyStatusEffectsToPlayerBehaviour>(enemy, "_applyStatusEffectsToPlayerBehaviour");
            if (debuff != null)
            {
                state.DebuffPeglin = new Countdown { Interval = debuff.applicationInterval, TurnsSince = debuff.turnsSinceApplication };
                AddStatuses(state.Debuffs, debuff.statuses);
            }
            AddStatuses(state.MeleeDebuffs, Reflect.Get<StatusEffect[]>(enemy, "_meleeAppliedStatusEffects"));

            foreach (AlternateEnemyAction action in enemy.GetComponents<AlternateEnemyAction>())
            {
                if (action != null && action.enabled)
                {
                    state.AltActions.Add(ReadAltAction(enemy, action));
                }
            }
            ApplyCustomRule(enemy, state);
            return state;
        }

        private static float MinibossMultiplier(Enemy enemy)
        {
            CruciballManager cruciball = Reflect.Get<CruciballManager>(enemy, "_cruciballManager");
            return cruciball != null ? cruciball.GetMinibossDamageModifier() : 1f;
        }

        private static void AddStatuses(List<StatusApplication> into, StatusEffect[] statuses)
        {
            if (statuses == null)
            {
                return;
            }
            foreach (StatusEffect status in statuses)
            {
                if (status != null && status.EffectType != StatusEffectType.None)
                {
                    into.Add(new StatusApplication((int)status.EffectType, status.Intensity));
                }
            }
        }

        private AltAction ReadAltAction(Enemy enemy, AlternateEnemyAction action)
        {
            var alt = new AltAction
            {
                Priority = action.priority,
                ChargeTurns = action.chargeTurns,
                CurrentChargeTurns = action.currentChargeTurns,
                IsFree = action.isFreeAction,
                AllowActionsAfter = action.forceAllowAlternateActionsAfterThis,
            };
            try
            {
                switch (action)
                {
                    case ContinuouslySummonEnemies summon:
                        alt.Kind = IntentKind.Summon;
                        alt.ConditionsMet = !enemy.HasEffect(StatusEffectType.Thorned) && SummonerRespawnsNextTurn(summon);
                        break;
                    case SpawnEnemiesInLoop _:
                        alt.Kind = IntentKind.Summon;
                        alt.ConditionsMet = action.ConditionsMet();
                        break;
                    case DullTheBoard dull:
                        alt.Kind = IntentKind.Special;
                        alt.Label = "Dulls pegs on the board.";
                        alt.ConditionsMet = DullBoardHasWork(dull);
                        break;
                    case ResetObscurerGrid reset:
                        // Its ConditionsMet counts a turn each time it's asked, so work it out without calling it.
                        alt.Kind = IntentKind.Special;
                        alt.Label = "Resets the fog over the board.";
                        alt.ConditionsMet = Reflect.Get<object>(reset, "_bossUpgrade") is BossUpgrade upgrade && upgrade.isUpgraded
                            && Reflect.Get(reset, "turnCounter", 0) + 1 >= Math.Max(1, reset.turnsPerBoardReset);
                        break;
                    case ConvertBallwarkToProjectile convert:
                        // Enemy.PreMoveTurnAction adds Ballwark right before the enemy acts, so count it in.
                        alt.Kind = IntentKind.Ranged;
                        int ballwark = Math.Min(999, enemy.GetEffectIntensity(StatusEffectType.Ballwark) + BallwarkGainedBeforeActing(enemy));
                        alt.ConditionsMet = ballwark >= convert.ballwarkConversionThreshold;
                        CruciballManager cruciball = Reflect.Get<CruciballManager>(convert, "_cruciballManager");
                        float multiplier = cruciball != null ? cruciball.GetMinibossDamageModifier() : 1f;
                        alt.Damage = Mathf.Ceil(Mathf.RoundToInt(ballwark * convert.damageModifier) * multiplier);
                        alt.Hits = enemy.damagesMaxHp ? 1 : Reflect.Get(enemy, "_extraAttacks", 0) + 1;
                        break;
                    case BuffSelfAlternateAction self:
                        alt.Kind = IntentKind.Buff;
                        alt.Label = "Buffs itself.";
                        alt.StrengthGain = StrengthIn(self.statusEffectsToAdd);
                        alt.ConditionsMet = action.ConditionsMet();
                        break;
                    case AddFireToSlot _:
                        alt.Kind = IntentKind.Special;
                        alt.Label = "Sets a slot on fire.";
                        alt.ConditionsMet = action.ConditionsMet();
                        break;
                    case MaxHPSpiritOfRadiaAttack drain:
                        // One hit that ignores Ballwark and comes off max HP; the enemy's own flags are only set while it acts.
                        alt.Kind = IntentKind.Ranged;
                        alt.Damage = drain.maxHpAttackDamage;
                        alt.AddsStrength = true;
                        alt.Unblockable = true;
                        alt.DamagesMaxHp = true;
                        alt.ConditionsMet = action.ConditionsMet();
                        break;
                    case StartSpiritOfRadiaPhaseTransitionAction _:
                        alt.Kind = IntentKind.Special;
                        alt.Label = "Moves to its next phase.";
                        alt.ConditionsMet = action.ConditionsMet();
                        break;
                    case AddBlackHoles _:
                        alt.Kind = IntentKind.Special;
                        alt.Label = "Adds black holes to the board.";
                        alt.ConditionsMet = action.ConditionsMet();
                        break;
                    default:
                        // An action this mod doesn't know (a new game version or another mod): don't call it, in case
                        // asking changes it; assume it may happen.
                        alt.Kind = IntentKind.Special;
                        alt.Label = "Does something special.";
                        alt.ConditionsMet = true;
                        break;
                }
            }
            catch (Exception e)
            {
                ModLog.Warn($"Couldn't read {action.GetType().Name} on {enemy.name}: {e.GetType().Name}: {e.Message}");
                alt.Kind = IntentKind.Special;
                alt.ConditionsMet = true;
            }
            return alt;
        }

        /// <summary>
        /// Ballwark Enemy.PreMoveTurnAction gives right before the enemy acts: shield pegs on the board times
        /// GainBallwarkBasedOnShieldPegs.pegToBallwarkMod, and 5% of max HP under the "enemies gain Ballwark" challenge.
        /// </summary>
        private int BallwarkGainedBeforeActing(Enemy enemy)
        {
            int gain = 0;
            int factor = GainFactor(enemy, StatusEffectType.Ballwark);
            GainBallwarkBasedOnShieldPegs shields = enemy.GetComponent<GainBallwarkBasedOnShieldPegs>();
            if (shields != null)
            {
                if (_pegs == null)
                {
                    // Searching the scene is slow, so keep it for the battle.
                    BattleController battle = UnityEngine.Object.FindObjectOfType<BattleController>();
                    _pegs = battle != null ? battle.pegManager : null;
                }
                if (_pegs != null)
                {
                    gain += _pegs.CountShieldPegsOnBoard().Item1 * shields.pegToBallwarkMod * factor;
                }
            }
            if (ChallengeManager.Instance != null && ChallengeManager.Instance.AttemptCheckChallenge(ChallengeEffect.ENEMIES_GAIN_BALLWARK))
            {
                gain += Mathf.RoundToInt(enemy.maxHealth * 0.05f) * factor;
            }
            return gain;
        }

        /// <summary>
        /// ContinuouslySummonEnemies counts each dead summon's respawn timer down just before it acts and summons the
        /// ones that reach 0.
        /// </summary>
        private static bool SummonerRespawnsNextTurn(ContinuouslySummonEnemies summon)
        {
            if (!(Reflect.Get<object>(summon, "_summonedEnemyData") is IDictionary data))
            {
                return false;
            }
            foreach (object entry in data.Values)
            {
                if (entry == null)
                {
                    continue;
                }
                bool dead = Reflect.Get(entry, "isDead", false);
                int rounds = Reflect.Get(entry, "roundsUntilRespawn", 0);
                if (dead && rounds - 1 <= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static readonly MethodInfo DullCount = AccessTools.Method(typeof(DullTheBoard), "GetActiveDullPegsInSection");

        /// <summary>DullTheBoard acts while some pegs in its section aren't dull yet. Its own check also redraws the board's grey tint, so it isn't called.</summary>
        private static bool DullBoardHasWork(DullTheBoard dull)
        {
            if (DullCount == null || !(Reflect.Get<object>(dull, "_sectionOfPegsToDull") is ICollection section) || section.Count == 0)
            {
                return true;
            }
            object result = DullCount.Invoke(dull, null);
            if (result is ValueTuple<int, int> counts)
            {
                return counts.Item1 != counts.Item2;
            }
            return true;
        }

        /// <summary>The special-movement enemies in the order EnemyManager moves them before anyone acts.</summary>
        private static void AddSpecialMovers(Board board, EnemyManager manager)
        {
            if (!(Reflect.Get<object>(manager, "_specialMovementEnemies") is IEnumerable movers))
            {
                return;
            }
            foreach (object mover in movers)
            {
                if (mover is Enemy enemy && enemy != null)
                {
                    board.SpecialMoveOrder.Add(enemy.GetInstanceID());
                }
            }
        }

        /// <summary>DemonWallBossWalkEnemy.Move eats the nearest FodderEnemy within _enemyEatDistance (sideways) instead of walking.</summary>
        private bool MinionInReach(DemonWallBossWalkEnemy wall)
        {
            float reach = Reflect.Get(wall, "_enemyEatDistance", 2f);
            float x = wall.transform.position.x;
            foreach (Enemy enemy in _manager.Enemies)
            {
                if (enemy is FodderEnemy minion && minion != null && Mathf.Abs(minion.transform.position.x - x) <= reach)
                {
                    return true;
                }
            }
            return false;
        }

        private void ApplyCustomRule(Enemy enemy, EnemyState state)
        {
            if (enemy is WalkEnemy && enemy.TryGetComponent(out SlimeBossUpgrade slime) && slime.isUpgraded)
            {
                state.ShootsTwice = true;
            }
            // These enemies' Move returns false, so they keep their slot.
            state.NeverMoves = enemy is FodderEnemy || enemy is BarricadeEnemy || enemy is StationaryEnemy || enemy is SpecialMovementEnemy;
            switch (enemy)
            {
                case StompEnemy _:
                    state.Custom = CustomRule.Stomp;
                    break;
                case AlternateFlyingEnemy _:
                    state.Custom = CustomRule.AlternateFlying;
                    break;
                case FleeingEnemy _:
                    state.Custom = CustomRule.Flees;
                    break;
                case RotatingSquareEnemy square:
                    state.Custom = CustomRule.Rotates;
                    state.Rotation = square.currentRotation;
                    state.RotationSlot = Reflect.Get(square, "_previousSlotIndex", -1);
                    break;
                case SpecialMovementEnemy _:
                    // A special mover this mod doesn't know: its turn can't be predicted.
                    state.Custom = CustomRule.Unknown;
                    break;
                case TeleportEnemy teleporter:
                    state.Custom = CustomRule.Teleport;
                    state.TeleportReady = Reflect.Get(teleporter, "_chargingMove", false);
                    break;
                case DemonWallBossWalkEnemy wall:
                    state.Custom = CustomRule.DemonWall;
                    state.MinionInReach = MinionInReach(wall);
                    state.BiteBlocked = wall.relicManager != null && wall.relicManager.RelicEffectActive(RelicEffect.IMMORTAL);
                    break;
                case MinesDragonBoss dragon:
                    state.BreathHits = BreathHits(dragon);
                    string phase = Reflect.Get<object>(dragon, "_dragonState")?.ToString();
                    state.Custom = phase == "BreathFire" ? CustomRule.DragonBreath
                        : phase == "MeleeAttack" ? CustomRule.DragonMelee
                        : phase == "Charging" ? CustomRule.DragonCharging
                        : CustomRule.Unknown;
                    break;
                case SpiritOfRadiaBoss radia:
                    int currentPhase = SpiritOfRadiaBoss.CurrentPhase;
                    if (currentPhase <= 1)
                    {
                        // Phase 1 only uses its alternate actions; its own attack does nothing.
                        state.CanAttack = false;
                    }
                    else
                    {
                        state.Custom = CustomRule.AlwaysShoots;
                        int since = BattleController.RoundCount - Reflect.Get(radia, "_phase2StartedOnRound", 0);
                        state.ExtraAttacks = Math.Max(0, since / Math.Max(1, radia.turnsPerExtraRegularAttack));
                    }
                    break;
            }
        }

        /// <summary>A status's in-game name, e.g. "Confusion".</summary>
        public string StatusName(int type)
        {
            StatusEffectData data = StatusData();
            string name = null;
            if (data != null)
            {
                string key = data.GetStatusEffectName((StatusEffectType)type);
                if (!string.IsNullOrEmpty(key))
                {
                    name = LocalizationManager.GetTranslation(key);
                }
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                name = Enum.IsDefined(typeof(StatusEffectType), type) ? ((StatusEffectType)type).ToString() : null;
            }
            return name;
        }

        public Sprite StatusIcon(int type)
        {
            StatusEffectData data = StatusData();
            try
            {
                return data != null ? data.GetStatusEffectIcon((StatusEffectType)type) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private StatusEffectData StatusData()
        {
            if (_statusData == null)
            {
                _statusData = PlayerStatus()?.statusEffectData;
            }
            if (_statusData == null)
            {
                BattleController battle = UnityEngine.Object.FindObjectOfType<BattleController>();
                _statusData = Reflect.Get<StatusEffectData>(battle, "_statusEffectData");
            }
            return _statusData;
        }

        public PlayerStatusEffectController PlayerStatusController() => PlayerStatus();

        private PlayerStatusEffectController PlayerStatus()
        {
            if (_playerStatus == null)
            {
                _playerStatus = UnityEngine.Object.FindObjectOfType<PlayerStatusEffectController>();
            }
            return _playerStatus;
        }

        /// <summary>Peglin's Ballwark right now.</summary>
        public float PlayerBallwark()
        {
            try
            {
                PlayerStatusEffectController status = PlayerStatus();
                return status != null ? status.EffectStrength(StatusEffectType.Ballwark) : 0f;
            }
            catch (Exception)
            {
                return 0f;
            }
        }

        /// <summary>The enemy's name as the game shows it, or its object name.</summary>
        public static string DisplayName(Enemy enemy)
        {
            if (enemy == null)
            {
                return "";
            }
            try
            {
                if (!string.IsNullOrEmpty(enemy.locKey) && Loading.AssetLoading.Instance.EnemyDataTable.TryGetValue(enemy.locKey, out EnemyData data) && data != null)
                {
                    string localized = data.NameLocalized;
                    if (!string.IsNullOrWhiteSpace(localized))
                    {
                        return localized;
                    }
                }
            }
            catch (Exception)
            {
                // Fall back to the object name.
            }
            return enemy.name.Replace("(Clone)", "").Trim();
        }

        /// <summary>The StatusEffectType for a name, for IntentsApi specs ("Blind"), or null.</summary>
        public static int? StatusType(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }
            // One plain name only: Enum.TryParse would also take "Blind,Poison" (combined) and numbers.
            string trimmed = name.Trim();
            if (trimmed.IndexOf(',') >= 0 || !Enum.TryParse(trimmed, true, out StatusEffectType type) || !Enum.IsDefined(typeof(StatusEffectType), type))
            {
                return null;
            }
            return (int)type;
        }
    }
}
