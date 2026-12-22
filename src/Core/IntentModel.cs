using System.Collections.Generic;

namespace PeglinEnemyIntents.Core
{
    /// <summary>The three rows of enemy slots. The game resolves slot 0 of every row, then slot 1, and so on.</summary>
    public enum Lane
    {
        Ground,
        Flying,
        Stationary,
    }

    /// <summary>What an enemy will do on its next turn, in the order the icons are listed in the README.</summary>
    public enum IntentKind
    {
        /// <summary>Nothing to show (a dead enemy, or an enemy that has no turn).</summary>
        None,
        Melee,
        Ranged,
        Charging,
        Move,
        Buff,
        Heal,
        Debuff,
        Summon,
        Special,
        Stunned,
        Unknown,
    }

    /// <summary>
    /// Enemies whose turn the game codes differently from the shared Enemy rules. Each maps to one branch in
    /// <see cref="TurnSimulator"/>; anything not listed here uses the shared rules.
    /// </summary>
    public enum CustomRule
    {
        None,
        /// <summary>Stomper: attacks only when in range, for its melee damage with no Strength, and not while Thorned.</summary>
        Stomp,
        /// <summary>An enemy that only shoots while it is flying (a grounded alternate flier, after its lane swap).</summary>
        ShootsOnlyWhileFlying,
        /// <summary>
        /// Alternate flier: before anyone acts it swaps between the ground and the air if the other lane's slot is free
        /// (AlternateFlyingEnemy.StartSpecialMove), and it only shoots while flying.
        /// </summary>
        AlternateFlying,
        /// <summary>Fleeing enemy: before anyone acts it runs backwards, or off the board (FleeingEnemy.StartSpecialMove).</summary>
        Flees,
        /// <summary>Rotating square: before anyone acts it rolls to the next corner of its square (RotatingSquareEnemy.StartSpecialMove).</summary>
        Rotates,
        /// <summary>Teleporter: gets ready for a turn, then teleports straight to the front slot (TeleportEnemy.Move).</summary>
        Teleport,
        /// <summary>Demon wall boss: eats a nearby minion instead of walking, and its melee hit swallows Peglin whole.</summary>
        DemonWall,
        /// <summary>Mines dragon, still charging its fire breath.</summary>
        DragonCharging,
        /// <summary>Mines dragon, breathing fire this turn.</summary>
        DragonBreath,
        /// <summary>Mines dragon, biting this turn.</summary>
        DragonMelee,
        /// <summary>Spirit of Radia from phase 2: its attack is always a volley of shots, wherever it stands.</summary>
        AlwaysShoots,
        /// <summary>An enemy this mod can't predict: shown as the unknown icon.</summary>
        Unknown,
    }

    /// <summary>A status the enemy puts on Peglin, such as 2 Confusion.</summary>
    public sealed class StatusApplication
    {
        public StatusApplication(int type, int intensity)
        {
            Type = type;
            Intensity = intensity;
        }

        /// <summary>The game's StatusEffectType value; the plugin turns it into an icon and a name.</summary>
        public int Type { get; }

        public int Intensity { get; }
    }

    /// <summary>
    /// A behaviour that acts every <see cref="Interval"/> turns and counts the turns since it last acted
    /// (the game's buff-allies, heal-allies and debuff-Peglin behaviours).
    /// </summary>
    public sealed class Countdown
    {
        public int Interval { get; set; } = 1;

        public int TurnsSince { get; set; }

        /// <summary>True if the next check acts: the game checks "turns since &gt;= interval" before counting up.</summary>
        public bool ActsNextCheck => TurnsSince >= Interval;

        /// <summary>The countdown after one check: back to 0 if it acted, one up if it didn't.</summary>
        public Countdown AfterCheck() => new Countdown { Interval = Interval, TurnsSince = ActsNextCheck ? 0 : TurnsSince + 1 };
    }

    /// <summary>
    /// One of the game's alternate enemy actions (summon, dull the board, add fire...). It charges for
    /// <see cref="ChargeTurns"/> turns and acts on the turn after, if its conditions hold.
    /// </summary>
    public sealed class AltAction
    {
        public IntentKind Kind { get; set; } = IntentKind.Special;

        /// <summary>Short name for the tooltip, e.g. "Summons allies".</summary>
        public string Label { get; set; } = "";

        public int Priority { get; set; }

        public int ChargeTurns { get; set; }

        public int CurrentChargeTurns { get; set; }

        /// <summary>A free action happens without using up the enemy's turn.</summary>
        public bool IsFree { get; set; }

        /// <summary>Lets the actions after this one run even though this one used the turn.</summary>
        public bool AllowActionsAfter { get; set; }

        /// <summary>The action's own conditions, already checked by the plugin (they read the board).</summary>
        public bool ConditionsMet { get; set; } = true;

        /// <summary>Damage this action deals, when it is an attack (0 if it isn't).</summary>
        public float Damage { get; set; }

        /// <summary>The damage grows with the enemy's Strength (and is at least 1).</summary>
        public bool AddsStrength { get; set; }

        public bool Unblockable { get; set; }

        public bool DamagesMaxHp { get; set; }

        /// <summary>Strength the action gives the enemy itself, before anything it does next.</summary>
        public float StrengthGain { get; set; }

        /// <summary>Number of hits, when it is an attack.</summary>
        public int Hits { get; set; } = 1;

        /// <summary>
        /// True if the action acts on the coming turn. The game counts charge as (current + 1) mod (charge + 1) and acts
        /// when that wraps to 0; with no charge it acts every turn.
        /// </summary>
        public bool ActsNextTurn
        {
            get
            {
                if (ChargeTurns <= 0)
                {
                    return ConditionsMet;
                }
                return (CurrentChargeTurns + 1) % (ChargeTurns + 1) == 0 && ConditionsMet;
            }
        }

        /// <summary>Turns until it acts: 1 means the coming turn.</summary>
        public int TurnsUntilActs
        {
            get
            {
                if (ChargeTurns <= 0)
                {
                    return 1;
                }
                int period = ChargeTurns + 1;
                int current = ((CurrentChargeTurns % period) + period) % period;
                return period - current;
            }
        }
    }

    /// <summary>Everything the simulator needs to know about one enemy, copied out of the game.</summary>
    public sealed class EnemyState
    {
        public int Id { get; set; }

        public string Name { get; set; } = "";

        public bool Alive { get; set; } = true;

        /// <summary>The enemy has an attack asset at all (enemies without one never act).</summary>
        public bool HasAttack { get; set; } = true;

        public bool CanAttack { get; set; } = true;

        public bool Stunned { get; set; }

        public bool Thorned { get; set; }

        /// <summary>A relic or effect made it skip its next action.</summary>
        public bool SkipNextAction { get; set; }

        public bool IsOnlyRanged { get; set; }

        public bool RangeOverMelee { get; set; }

        public bool UseRangedForMelee { get; set; }

        /// <summary>The enemy's own range, used to decide whether it attacks or walks.</summary>
        public int AttackRange { get; set; } = 1;

        /// <summary>Its attack's range, used to decide whether a non-front attack is a shot.</summary>
        public int AttackAssetRange { get; set; } = 2;

        public bool FreeMovement { get; set; }

        public int DefaultMovement { get; set; } = 1;

        public int MaxMovement { get; set; } = 2;

        /// <summary>A walker that shoots instead when it can't move.</summary>
        public bool MoveAndShoot { get; set; }

        public int ChargeLength { get; set; }

        public int CurrentCharge { get; set; }

        public float MeleeDamage { get; set; }

        public float RangedDamage { get; set; }

        public float Strength { get; set; }

        /// <summary>What Strength gains are multiplied by: 0 when immune, 2 for enemies that get double stats.</summary>
        public float StrengthFactor { get; set; } = 1f;

        /// <summary>It dies with its own melee hit.</summary>
        public bool DiesAfterMelee { get; set; }

        /// <summary>Hits in the mines dragon's fire breath.</summary>
        public int BreathHits { get; set; } = 1;

        /// <summary>Cruciball's miniboss multiplier; 1 when it doesn't apply. Damage is rounded up after multiplying.</summary>
        public float DamageMultiplier { get; set; } = 1f;

        public int ExtraAttacks { get; set; }

        /// <summary>Chance from 0 to 1 that a Blind attack misses.</summary>
        public float MissChance { get; set; }

        public bool MeleeIgnoresBlind { get; set; }

        public bool Unblockable { get; set; }

        public bool DamagesMaxHp { get; set; }

        public List<AltAction> AltActions { get; } = new List<AltAction>();

        public Countdown BuffAllies { get; set; }

        public int BuffAmount { get; set; }

        public bool BuffAfterMelee { get; set; }

        /// <summary>The buff only happens with more enemies than this on the board.</summary>
        public int BuffAlliesRequired { get; set; }

        public Countdown HealAllies { get; set; }

        public float HealAmount { get; set; }

        /// <summary>The heal only happens with more damaged enemies than this.</summary>
        public float HealDamagedRequired { get; set; }

        /// <summary>Extra HP healed per point of Strength (HealAlliesBehaviour.damageBuffHealMod).</summary>
        public float HealPerStrength { get; set; } = 5f;

        public Countdown DebuffPeglin { get; set; }

        public List<StatusApplication> Debuffs { get; } = new List<StatusApplication>();

        /// <summary>Statuses its melee hits put on Peglin.</summary>
        public List<StatusApplication> MeleeDebuffs { get; } = new List<StatusApplication>();

        public CustomRule Custom { get; set; }

        /// <summary>Its Move never moves it (fodder, barricades, stationary and special-movement enemies return false).</summary>
        public bool NeverMoves { get; set; }

        /// <summary>A walker that fires its shot twice when it moves and shoots (the upgraded slime boss).</summary>
        public bool ShootsTwice { get; set; }

        /// <summary><see cref="CustomRule.Teleport"/>: it got ready last turn, so this turn it teleports.</summary>
        public bool TeleportReady { get; set; }

        /// <summary><see cref="CustomRule.DemonWall"/>: a minion is close enough to eat instead of walking.</summary>
        public bool MinionInReach { get; set; }

        /// <summary><see cref="CustomRule.DemonWall"/>: a relic stops its bite (it then does nothing).</summary>
        public bool BiteBlocked { get; set; }

        /// <summary><see cref="CustomRule.Rotates"/>: the game's rotation step, 0 to 3.</summary>
        public int Rotation { get; set; }

        /// <summary><see cref="CustomRule.Rotates"/>: the slot index the game rotates from.</summary>
        public int RotationSlot { get; set; }

        /// <summary>A copy with the same lists, for the simulator's own rows.</summary>
        public EnemyState Copy() => (EnemyState)MemberwiseClone();
    }

    /// <summary>The board at the start of the enemies' turn.</summary>
    public sealed class Board
    {
        public Board(int slots)
        {
            Slots = slots;
            Ground = new EnemyState[slots];
            Flying = new EnemyState[slots];
            Stationary = new EnemyState[slots];
        }

        public int Slots { get; }

        public EnemyState[] Ground { get; }

        public EnemyState[] Flying { get; }

        public EnemyState[] Stationary { get; }

        /// <summary>Enemies the game counts on the board (for "needs more allies than N" buffs).</summary>
        public int EnemyCount { get; set; }

        /// <summary>Enemies below their starting HP that can be healed.</summary>
        public int DamagedEnemyCount { get; set; }

        /// <summary>Strength every enemy gains right before acting (the "enemies do more damage" challenge).</summary>
        public float ExtraStrength { get; set; }

        /// <summary>Ids of the enemies that make a special move before anyone acts, in the game's order.</summary>
        public List<int> SpecialMoveOrder { get; } = new List<int>();

        public EnemyState[] Row(Lane lane)
        {
            switch (lane)
            {
                case Lane.Flying:
                    return Flying;
                case Lane.Stationary:
                    return Stationary;
                default:
                    return Ground;
            }
        }
    }

    /// <summary>One part of an intent: an icon and its numbers.</summary>
    public sealed class IntentPart
    {
        public IntentKind Kind { get; set; }

        /// <summary>Damage per hit for attacks, Strength for buffs, HP for heals.</summary>
        public float Amount { get; set; }

        /// <summary>Number of hits for attacks (at least 1).</summary>
        public int Hits { get; set; } = 1;

        /// <summary>Turns until it happens: 1 is the coming turn (used for charging).</summary>
        public int Turns { get; set; } = 1;

        /// <summary>The kind of attack charging attacks end in (Melee or Ranged).</summary>
        public IntentKind ChargedKind { get; set; } = IntentKind.Melee;

        public List<StatusApplication> Statuses { get; } = new List<StatusApplication>();

        /// <summary>Tooltip text for special actions.</summary>
        public string Label { get; set; } = "";

        public bool IsAttack => Kind == IntentKind.Melee || Kind == IntentKind.Ranged;
    }

    /// <summary>What an enemy will do on its next turn: a main part and any extras (buff after its hit, free actions).</summary>
    public sealed class Intent
    {
        public Intent(IntentPart main)
        {
            Main = main;
        }

        public IntentPart Main { get; }

        public List<IntentPart> Extras { get; } = new List<IntentPart>();

        /// <summary>Chance from 0 to 1 that its attacks miss (Blind).</summary>
        public float MissChance { get; set; }

        public bool Unblockable { get; set; }

        public bool DamagesMaxHp { get; set; }

        /// <summary>The attack kills Peglin outright, whatever its HP and Ballwark.</summary>
        public bool Lethal { get; set; }

        public IEnumerable<IntentPart> Parts
        {
            get
            {
                yield return Main;
                foreach (IntentPart extra in Extras)
                {
                    yield return extra;
                }
            }
        }

        public static Intent Of(IntentKind kind) => new Intent(new IntentPart { Kind = kind });
    }
}
