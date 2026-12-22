using System;
using System.Collections.Generic;

namespace PeglinEnemyIntents.Core
{
    /// <summary>
    /// Predicts every enemy's next turn by replaying the game's own turn rules on a copy of the board
    /// (EnemyManager.ResolveEnemyTurns / TellEnemyToTakeAction and Enemy.Attack / StartAttackCoroutine / RangedAttack).
    /// Enemies act slot by slot, ground then flying then stationary, and a walker that moves frees its old slot for
    /// the enemies behind it, exactly as in the game. Nothing here changes the enemies' own counters.
    /// </summary>
    public static class TurnSimulator
    {
        private static readonly Lane[] LaneOrder = { Lane.Ground, Lane.Flying, Lane.Stationary };

        /// <summary>The demon wall's bite: DealUnblockableDamage(2000, instakill: true).</summary>
        public const float DemonWallBite = 2000f;

        private const float MaxStrength = 999f;

        /// <summary>What has changed since the enemies' turn began, carried from one enemy to the next.</summary>
        private sealed class Turn
        {
            public Board Board;

            /// <summary>Strength given to every enemy by buffs cast so far this turn.</summary>
            public float Buffs;

            /// <summary>Strength the acting enemy gave itself this turn.</summary>
            public float Own;

            /// <summary>The acting enemy dies with its own melee hit, which frees its slot.</summary>
            public bool Died;

            public Turn Copy() => (Turn)MemberwiseClone();
        }

        /// <summary>Each enemy's intent, by <see cref="EnemyState.Id"/>. The board passed in is not changed.</summary>
        public static Dictionary<int, Intent> Predict(Board board)
        {
            var intents = new Dictionary<int, Intent>();
            if (board == null)
            {
                return intents;
            }
            var rows = new Dictionary<Lane, EnemyState[]>();
            var byId = new Dictionary<int, EnemyState>();
            foreach (Lane lane in LaneOrder)
            {
                rows[lane] = (EnemyState[])board.Row(lane).Clone();
                foreach (EnemyState enemy in rows[lane])
                {
                    if (enemy != null && !byId.ContainsKey(enemy.Id))
                    {
                        byId[enemy.Id] = enemy;
                    }
                }
            }

            // EnemyManager.ResolveEnemyTurns: special-movement enemies move first, in the game's list order.
            var before = new Dictionary<int, IntentPart>();
            var fled = new List<int>();
            foreach (int id in board.SpecialMoveOrder)
            {
                if (byId.TryGetValue(id, out EnemyState mover) && !intents.ContainsKey(id))
                {
                    SpecialMove(rows, mover, intents, before, fled);
                }
            }
            // An enemy that runs off the board keeps its slot until every special move has started.
            foreach (int id in fled)
            {
                rows[Lane.Ground][IndexOf(rows[Lane.Ground], id)] = null;
            }

            var turn = new Turn { Board = board };

            for (int slot = 0; slot < board.Slots; slot++)
            {
                foreach (Lane lane in LaneOrder)
                {
                    EnemyState[] row = rows[lane];
                    EnemyState enemy = row[slot];
                    if (enemy == null || intents.ContainsKey(enemy.Id))
                    {
                        continue;
                    }
                    turn.Own = 0f;
                    turn.Died = false;
                    Intent intent = TakeAction(turn, row, slot, enemy);
                    if (turn.Died)
                    {
                        row[slot] = null;
                    }
                    if (before.TryGetValue(enemy.Id, out IntentPart first))
                    {
                        intent = WithSpecialMove(first, intent);
                    }
                    intents[enemy.Id] = intent;
                }
            }
            return intents;
        }

        private static Intent WithSpecialMove(IntentPart move, Intent intent)
        {
            if (intent.Main.Kind == IntentKind.None)
            {
                return new Intent(move);
            }
            intent.Extras.Add(move);
            return intent;
        }

        // The StartSpecialMove overrides. Each changes only the simulator's own rows.
        private static void SpecialMove(Dictionary<Lane, EnemyState[]> rows, EnemyState enemy, Dictionary<int, Intent> intents, Dictionary<int, IntentPart> before, List<int> fled)
        {
            switch (enemy.Custom)
            {
                case CustomRule.AlternateFlying:
                    AlternateFly(rows, enemy);
                    break;
                case CustomRule.Flees:
                    Flee(rows[Lane.Ground], enemy, intents, before, fled);
                    break;
                case CustomRule.Rotates:
                    Rotate(rows, enemy, intents);
                    break;
            }
        }

        private static int IndexOf(EnemyState[] row, int id)
        {
            for (int i = 0; i < row.Length; i++)
            {
                if (row[i] != null && row[i].Id == id)
                {
                    return i;
                }
            }
            return -1;
        }

        // AlternateFlyingEnemy.StartSpecialMove: swap lanes when the slot above or below is free, unless Thorned or Stunned.
        // Afterwards it only shoots if it's in the air.
        private static void AlternateFly(Dictionary<Lane, EnemyState[]> rows, EnemyState enemy)
        {
            EnemyState[] ground = rows[Lane.Ground];
            EnemyState[] flying = rows[Lane.Flying];
            Lane from = Lane.Ground;
            int slot = IndexOf(ground, enemy.Id);
            if (slot < 0)
            {
                from = Lane.Flying;
                slot = IndexOf(flying, enemy.Id);
                if (slot < 0)
                {
                    return;
                }
            }
            Lane to = from;
            if (!enemy.Thorned && !enemy.Stunned)
            {
                if (from == Lane.Ground && flying[slot] == null)
                {
                    to = Lane.Flying;
                }
                else if (from == Lane.Flying && ground[slot] == null)
                {
                    to = Lane.Ground;
                }
            }
            EnemyState moved = enemy.Copy();
            moved.Custom = to == Lane.Ground ? CustomRule.ShootsOnlyWhileFlying : CustomRule.None;
            rows[from][slot] = null;
            rows[to][slot] = moved;
        }

        // FleeingEnemy.StartSpecialMove: back away along the ground, or run off the board when there's no room behind.
        private static void Flee(EnemyState[] ground, EnemyState enemy, Dictionary<int, Intent> intents, Dictionary<int, IntentPart> before, List<int> fled)
        {
            int slot = IndexOf(ground, enemy.Id);
            if (slot < 0 || enemy.Thorned || enemy.Stunned)
            {
                return;
            }
            int slots = ground.Length;
            int step = enemy.DefaultMovement;
            int to = -1;
            if (slot + step < slots)
            {
                for (int i = slot + step; i > slot; i--)
                {
                    if (ground[i] == null)
                    {
                        to = i;
                        break;
                    }
                }
                if (to < 0 && enemy.MaxMovement > step)
                {
                    for (int i = slot + step + 1; i <= slot + enemy.MaxMovement; i++)
                    {
                        if (i >= slots || ground[i] == null)
                        {
                            to = i;
                            break;
                        }
                    }
                }
            }
            else
            {
                to = slots;
            }
            if (to >= slots)
            {
                fled.Add(enemy.Id);
                intents[enemy.Id] = new Intent(new IntentPart { Kind = IntentKind.Special, Label = "Runs away." });
                return;
            }
            if (to > slot)
            {
                ground[slot] = null;
                ground[to] = enemy;
                int back = to - slot;
                before[enemy.Id] = new IntentPart
                {
                    Kind = IntentKind.Move,
                    Amount = back,
                    Label = back > 1 ? $"Runs back {back} spaces first." : "Runs back first.",
                };
            }
        }

        // RotatingSquareEnemy.StartSpecialMove: four steps around a square of two slots, from the slot the game remembers.
        private static void Rotate(Dictionary<Lane, EnemyState[]> rows, EnemyState enemy, Dictionary<int, Intent> intents)
        {
            if (enemy.Thorned || enemy.Stunned)
            {
                return;
            }
            EnemyState[] ground = rows[Lane.Ground];
            EnemyState[] flying = rows[Lane.Flying];
            int from = enemy.RotationSlot;
            EnemyState[] fromRow, toRow;
            int to;
            switch (enemy.Rotation)
            {
                case 0:
                    fromRow = flying;
                    toRow = flying;
                    to = from + 1;
                    break;
                case 1:
                    fromRow = flying;
                    toRow = ground;
                    to = from;
                    break;
                case 2:
                    fromRow = ground;
                    toRow = ground;
                    to = from - 1;
                    break;
                case 3:
                    fromRow = ground;
                    toRow = flying;
                    to = from;
                    break;
                default:
                    intents[enemy.Id] = Intent.Of(IntentKind.Unknown);
                    return;
            }
            if (from < 0 || from >= fromRow.Length || to < 0 || to >= toRow.Length)
            {
                intents[enemy.Id] = Intent.Of(IntentKind.Unknown);
                return;
            }
            if (fromRow[from] != null && fromRow[from].Id == enemy.Id)
            {
                fromRow[from] = null;
            }
            toRow[to] = enemy;
        }

        // EnemyManager.TellEnemyToTakeAction.
        private static Intent TakeAction(Turn turn, EnemyState[] row, int slot, EnemyState enemy)
        {
            if (!enemy.Alive)
            {
                return Intent.Of(IntentKind.None);
            }
            int range = slot + 1;
            if (slot == 0 && !enemy.IsOnlyRanged)
            {
                return Attack(turn, enemy, range);
            }
            if (range <= enemy.AttackRange && (row[0] != null || enemy.RangeOverMelee))
            {
                return Attack(turn, enemy, range);
            }
            if (enemy.IsOnlyRanged)
            {
                return Attack(turn, enemy, range);
            }
            return MoveTurn(turn, row, slot, enemy);
        }

        // The "walk" branch of TellEnemyToTakeAction, with Enemy.Move and WalkEnemy.Move.
        private static Intent MoveTurn(Turn turn, EnemyState[] row, int slot, EnemyState enemy)
        {
            if (enemy.Custom == CustomRule.Unknown)
            {
                return Intent.Of(IntentKind.Unknown);
            }
            int target = enemy.FreeMovement
                ? FreeMovementTarget(row, slot, enemy.MaxMovement)
                : MovementTarget(row, slot, enemy.DefaultMovement, enemy.MaxMovement);

            // DemonWallBossWalkEnemy.Move: a minion in reach is eaten instead of walking, before any status check.
            if (enemy.Custom == CustomRule.DemonWall && target != slot && enemy.MinionInReach)
            {
                return new Intent(new IntentPart { Kind = IntentKind.Special, Label = "Eats a nearby minion." });
            }
            if (enemy.Custom == CustomRule.Teleport)
            {
                return TeleportTurn(row, slot, target, enemy);
            }
            if (enemy.NeverMoves)
            {
                // Its Move returns false, so it keeps its slot. Only a stuck move-and-shoot walker still shoots.
                return target == slot && enemy.MoveAndShoot ? WalkerShot(turn, enemy, slot + 1) : Intent.Of(IntentKind.None);
            }

            if (enemy.MoveAndShoot)
            {
                // WalkEnemy: a walker that can't move shoots; a Thorned one shoots instead of moving (it checks Thorned
                // before Stunned and before a skipped turn); one that moves and stops short of the front also shoots.
                if (target == slot)
                {
                    return WalkerShot(turn, enemy, slot + 1);
                }
                if (enemy.Thorned)
                {
                    Intent shot = WalkerShot(turn, enemy, slot + 1);
                    shot.Extras.Add(new IntentPart { Kind = IntentKind.Stunned, Label = "Thorned, so it can't move." });
                    return shot;
                }
                if (enemy.Stunned)
                {
                    return Stunned("Stunned. Skips its turn.");
                }
                if (enemy.SkipNextAction)
                {
                    return Stunned("Skips its turn.");
                }
                Move(row, slot, target, enemy);
                var move = new Intent(new IntentPart { Kind = IntentKind.Move, Amount = slot - target });
                if (target > 0)
                {
                    Intent shot = WalkerShot(turn, enemy, target + 1);
                    foreach (IntentPart part in shot.Parts)
                    {
                        if (part.Kind != IntentKind.None)
                        {
                            move.Extras.Add(part);
                        }
                    }
                    CopyAttackFlags(shot, move);
                }
                return move;
            }

            if (target == slot)
            {
                // Nowhere to go: the game does nothing.
                return Intent.Of(IntentKind.None);
            }
            // Enemy.Move checks a skipped turn first, then Thorned and Stunned.
            if (enemy.SkipNextAction)
            {
                return Stunned("Skips its turn.");
            }
            if (enemy.Thorned)
            {
                return Stunned("Thorned, so it can't move.");
            }
            if (enemy.Stunned)
            {
                return Stunned("Stunned. Skips its turn.");
            }
            Move(row, slot, target, enemy);
            return new Intent(new IntentPart { Kind = IntentKind.Move, Amount = slot - target });
        }

        // TeleportEnemy.Move: only a jump to the front counts; the first such turn only gets ready, the next one jumps.
        private static Intent TeleportTurn(EnemyState[] row, int slot, int target, EnemyState enemy)
        {
            if (target == slot)
            {
                return Intent.Of(IntentKind.None);
            }
            if (enemy.Thorned)
            {
                return Stunned("Thorned, so it can't move.");
            }
            if (enemy.Stunned)
            {
                return Stunned("Stunned. Skips its turn.");
            }
            if (target != 0)
            {
                return Intent.Of(IntentKind.None);
            }
            if (!enemy.TeleportReady)
            {
                return new Intent(new IntentPart
                {
                    Kind = IntentKind.Charging,
                    ChargedKind = IntentKind.None,
                    Turns = 2,
                    Label = "Gets ready to teleport to the front next turn.",
                });
            }
            Move(row, slot, 0, enemy);
            return new Intent(new IntentPart { Kind = IntentKind.Move, Amount = slot, Label = "Teleports to the front." });
        }

        private static void Move(EnemyState[] row, int from, int to, EnemyState enemy)
        {
            row[to] = enemy;
            row[from] = null;
        }

        // EnemyManager.CalculateMovement.
        public static int MovementTarget(EnemyState[] row, int slot, int defaultMove, int maxMove)
        {
            if (slot <= 0)
            {
                return 0;
            }
            for (int step = Math.Min(slot, defaultMove); step > 0; step--)
            {
                if (row[slot - step] == null)
                {
                    return slot - step;
                }
            }
            maxMove = Math.Min(slot, maxMove);
            if (maxMove > defaultMove)
            {
                for (int step = defaultMove + 1; step <= maxMove; step++)
                {
                    if (row[slot - step] == null)
                    {
                        return slot - step;
                    }
                }
            }
            return slot;
        }

        // EnemyManager.CalculateFreeMovement.
        public static int FreeMovementTarget(EnemyState[] row, int slot, int speed)
        {
            if (slot <= 0)
            {
                return 0;
            }
            for (int i = 0; i <= slot && slot - i <= speed; i++)
            {
                if (row[i] == null)
                {
                    return i;
                }
            }
            return slot;
        }

        // Enemy.Attack, plus the enemies that override it.
        private static Intent Attack(Turn turn, EnemyState enemy, int range)
        {
            if (enemy.Custom == CustomRule.Unknown)
            {
                return Intent.Of(IntentKind.Unknown);
            }
            if (enemy.Custom == CustomRule.Stomp && enemy.Thorned)
            {
                return Stunned("Thorned, so it can't attack.");
            }
            if (enemy.Stunned)
            {
                return Stunned("Stunned. Skips its turn.");
            }
            if (enemy.Custom == CustomRule.Stomp)
            {
                // StompEnemy deals its melee damage as is: no Strength, no miniboss bonus.
                if (range > enemy.AttackAssetRange)
                {
                    return Intent.Of(IntentKind.None);
                }
                Intent stomp = AttackIntent(enemy, IntentKind.Melee, enemy.MeleeDamage, 1, blindApplies: false);
                AddMeleeDebuffs(stomp, enemy);
                return stomp;
            }
            // MinesDragonBoss.Attack never checks for a skipped turn.
            bool dragon = enemy.Custom == CustomRule.DragonCharging || enemy.Custom == CustomRule.DragonBreath || enemy.Custom == CustomRule.DragonMelee;
            if (enemy.SkipNextAction && !dragon)
            {
                return Stunned("Skips its turn.");
            }
            if (!enemy.Alive || !enemy.HasAttack)
            {
                return Intent.Of(IntentKind.None);
            }

            switch (enemy.Custom)
            {
                case CustomRule.DragonCharging:
                    if (enemy.ChargeLength > 0 && enemy.CurrentCharge < enemy.ChargeLength)
                    {
                        return Charging(ChargeTurns(enemy), IntentKind.Ranged, enemy.RangedDamage, enemy.BreathHits, enemy);
                    }
                    return AttackIntent(enemy, IntentKind.Ranged, enemy.RangedDamage, enemy.BreathHits, blindApplies: false);
                case CustomRule.DragonBreath:
                    return AttackIntent(enemy, IntentKind.Ranged, enemy.RangedDamage, enemy.BreathHits, blindApplies: false);
                case CustomRule.DragonMelee:
                    return Melee(turn, enemy);
            }

            if (enemy.ChargeLength > 0 && enemy.CurrentCharge < enemy.ChargeLength)
            {
                // Worked out on a copy: nothing it does happens this turn.
                Intent landing = StartAttack(turn.Copy(), enemy, range);
                return ChargingInto(landing, ChargeTurns(enemy), enemy);
            }

            var acting = new List<AltAction>();
            foreach (AltAction action in enemy.AltActions)
            {
                if (action.ActsNextTurn)
                {
                    acting.Add(action);
                }
            }
            if (acting.Count == 0)
            {
                return StartAttack(turn, enemy, range);
            }
            // Highest priority first; a free action sorts just above a normal one of the same priority.
            var ordered = new List<AltAction>(acting);
            // The game's comparison never returns 0, which decides the order of equal priorities, so it's copied as is.
            ordered.Sort((a, b) => b.Priority + (b.IsFree ? 0.1f : 0f) - (a.Priority + (a.IsFree ? 0.1f : 0f)) >= 0f ? 1 : -1);

            var parts = new List<IntentPart>();
            IntentPart turnTaker = null;
            bool unblockable = enemy.Unblockable;
            bool damagesMaxHp = enemy.DamagesMaxHp;
            foreach (AltAction action in ordered)
            {
                IntentPart part = AltPart(turn, enemy, action);
                parts.Add(part);
                turn.Own += action.StrengthGain > 0f ? action.StrengthGain * enemy.StrengthFactor : action.StrengthGain;
                unblockable |= action.Unblockable;
                damagesMaxHp |= action.DamagesMaxHp;
                if (!action.IsFree)
                {
                    turnTaker = turnTaker ?? part;
                    if (!action.AllowActionsAfter)
                    {
                        break;
                    }
                }
            }
            Intent attack = null;
            if (turnTaker == null)
            {
                attack = StartAttack(turn, enemy, range);
            }

            Intent result;
            if (turnTaker != null)
            {
                result = new Intent(turnTaker);
                foreach (IntentPart part in parts)
                {
                    if (part != turnTaker)
                    {
                        result.Extras.Add(part);
                    }
                }
            }
            else
            {
                result = attack;
                for (int i = parts.Count - 1; i >= 0; i--)
                {
                    result.Extras.Insert(0, parts[i]);
                }
                if (result.Main.Kind == IntentKind.None && result.Extras.Count > 0)
                {
                    // Only free actions happen: show the first as the main icon.
                    IntentPart first = result.Extras[0];
                    var promoted = new Intent(first) { MissChance = result.MissChance, Unblockable = result.Unblockable, DamagesMaxHp = result.DamagesMaxHp };
                    for (int i = 1; i < result.Extras.Count; i++)
                    {
                        promoted.Extras.Add(result.Extras[i]);
                    }
                    result = promoted;
                }
            }
            if (turnTaker != null && HasAttackPart(result))
            {
                // An alternate action's attack passes its own damage, which skips the Blind miss roll.
                result.Unblockable = unblockable;
                result.DamagesMaxHp = damagesMaxHp;
            }
            return result;
        }

        private static bool HasAttackPart(Intent intent)
        {
            foreach (IntentPart part in intent.Parts)
            {
                if (part.IsAttack)
                {
                    return true;
                }
            }
            return false;
        }

        private static IntentPart AltPart(Turn turn, EnemyState enemy, AltAction action)
        {
            var part = new IntentPart { Kind = action.Kind, Label = action.Label ?? "" };
            if (action.Kind == IntentKind.Melee || action.Kind == IntentKind.Ranged)
            {
                part.Amount = action.AddsStrength ? Math.Max(1f, action.Damage + Strength(turn, enemy)) : action.Damage;
                part.Hits = Math.Max(1, action.Hits);
            }
            return part;
        }

        // Enemy.StartAttackCoroutine.
        private static Intent StartAttack(Turn turn, EnemyState enemy, int range)
        {
            if (!enemy.CanAttack)
            {
                return Intent.Of(IntentKind.None);
            }
            if (enemy.Custom == CustomRule.AlwaysShoots)
            {
                return RangedTurn(turn, enemy);
            }
            if (range == 1 && !enemy.IsOnlyRanged && !enemy.UseRangedForMelee)
            {
                return Melee(turn, enemy);
            }
            if (enemy.BuffAllies != null || (enemy.HealAllies != null && turn.Board.DamagedEnemyCount > 0))
            {
                return RangedTurn(turn, enemy);
            }
            if (enemy.DebuffPeglin != null)
            {
                return RangedTurn(turn, enemy);
            }
            if (range <= enemy.AttackAssetRange && !enemy.IsOnlyRanged)
            {
                return RangedTurn(turn, enemy);
            }
            if (enemy.IsOnlyRanged)
            {
                return RangedTurn(turn, enemy);
            }
            return Intent.Of(IntentKind.None);
        }

        // Enemy.MeleeAttack: a buff for everyone if the enemy buffs with its melee (before the hit, so it counts), the hit, then its statuses.
        private static Intent Melee(Turn turn, EnemyState enemy)
        {
            if (enemy.Custom == CustomRule.DemonWall)
            {
                // DemonWallBossWalkEnemy.MeleeAttack: swallows Peglin (2000 unblockable, instakill) unless a relic stops it.
                return enemy.BiteBlocked
                    ? new Intent(new IntentPart { Kind = IntentKind.Special, Label = "Tries to eat you, but a relic saves you." })
                    : new Intent(new IntentPart { Kind = IntentKind.Melee, Amount = DemonWallBite }) { Unblockable = true, Lethal = true };
            }
            bool buffs = enemy.BuffAllies != null && enemy.BuffAfterMelee && enemy.BuffAllies.ActsNextCheck && turn.Board.EnemyCount > enemy.BuffAlliesRequired;
            if (buffs)
            {
                turn.Buffs += enemy.BuffAmount;
            }
            turn.Died = enemy.DiesAfterMelee;
            Intent intent = AttackIntent(enemy, IntentKind.Melee, Damage(turn, enemy, enemy.MeleeDamage), 1, blindApplies: !enemy.MeleeIgnoresBlind);
            if (buffs)
            {
                intent.Extras.Add(new IntentPart { Kind = IntentKind.Buff, Amount = enemy.BuffAmount });
            }
            AddMeleeDebuffs(intent, enemy);
            return intent;
        }

        private static void AddMeleeDebuffs(Intent intent, EnemyState enemy)
        {
            if (enemy.MeleeDebuffs.Count > 0)
            {
                var debuff = new IntentPart { Kind = IntentKind.Debuff };
                debuff.Statuses.AddRange(enemy.MeleeDebuffs);
                intent.Extras.Add(debuff);
            }
        }

        // Enemy.RangedAttack: buff beats heal beats debuff beats a shot.
        private static Intent RangedTurn(Turn turn, EnemyState enemy)
        {
            if (enemy.Custom == CustomRule.ShootsOnlyWhileFlying)
            {
                return Intent.Of(IntentKind.None);
            }
            bool buff = enemy.BuffAllies != null && enemy.BuffAllies.ActsNextCheck && turn.Board.EnemyCount > enemy.BuffAlliesRequired;
            bool heal = enemy.HealAllies != null && enemy.HealAllies.ActsNextCheck && turn.Board.DamagedEnemyCount > enemy.HealDamagedRequired;
            bool debuff = enemy.DebuffPeglin != null && enemy.DebuffPeglin.ActsNextCheck;
            if (buff)
            {
                turn.Buffs += enemy.BuffAmount;
                return new Intent(new IntentPart { Kind = IntentKind.Buff, Amount = enemy.BuffAmount });
            }
            if (heal)
            {
                return new Intent(new IntentPart { Kind = IntentKind.Heal, Amount = enemy.HealAmount + Strength(turn, enemy) * enemy.HealPerStrength });
            }
            if (debuff)
            {
                var part = new IntentPart { Kind = IntentKind.Debuff };
                part.Statuses.AddRange(enemy.Debuffs);
                return new Intent(part);
            }
            int hits = enemy.DamagesMaxHp ? 1 : Math.Max(0, enemy.ExtraAttacks) + 1;
            return AttackIntent(enemy, IntentKind.Ranged, Damage(turn, enemy, enemy.RangedDamage), hits, blindApplies: true);
        }

        // WalkEnemy.DoMoveAndShootAttack: charge first, otherwise the normal ranged turn (twice for the upgraded slime boss).
        private static Intent WalkerShot(Turn turn, EnemyState enemy, int range)
        {
            bool charging = enemy.ChargeLength > 0 && enemy.CurrentCharge < enemy.ChargeLength;
            if (charging)
            {
                turn = turn.Copy();
            }
            Intent shot = RangedTurn(turn, enemy);
            if (enemy.ShootsTwice)
            {
                // The second ranged turn sees the countdowns as the first one left them.
                EnemyState again = enemy.Copy();
                again.BuffAllies = enemy.BuffAllies?.AfterCheck();
                again.HealAllies = enemy.HealAllies?.AfterCheck();
                again.DebuffPeglin = enemy.DebuffPeglin?.AfterCheck();
                Intent second = RangedTurn(turn, again);
                if (shot.Main.IsAttack && second.Main.IsAttack)
                {
                    shot.Main.Hits += second.Main.Hits;
                }
                else if (second.Main.Kind != IntentKind.None)
                {
                    shot.Extras.Add(second.Main);
                    if (second.Main.IsAttack)
                    {
                        CopyAttackFlags(second, shot);
                    }
                }
            }
            if (charging)
            {
                return ChargingInto(shot, ChargeTurns(enemy), enemy);
            }
            return shot;
        }

        private static Intent ChargingInto(Intent landing, int turns, EnemyState enemy)
        {
            IntentPart hit = null;
            foreach (IntentPart part in landing.Parts)
            {
                if (part.IsAttack)
                {
                    hit = part;
                    break;
                }
            }
            if (hit == null)
            {
                var charging = new Intent(new IntentPart { Kind = IntentKind.Charging, Turns = turns, ChargedKind = IntentKind.None });
                return charging;
            }
            return Charging(turns, hit.Kind, hit.Amount, hit.Hits, enemy);
        }

        private static Intent Charging(int turns, IntentKind into, float damage, int hits, EnemyState enemy)
        {
            var intent = new Intent(new IntentPart { Kind = IntentKind.Charging, Turns = Math.Max(1, turns), ChargedKind = into, Amount = damage, Hits = hits });
            intent.MissChance = enemy.MissChance;
            intent.Unblockable = enemy.Unblockable;
            intent.DamagesMaxHp = enemy.DamagesMaxHp;
            return intent;
        }

        private static Intent AttackIntent(EnemyState enemy, IntentKind kind, float damage, int hits, bool blindApplies)
        {
            return new Intent(new IntentPart { Kind = kind, Amount = damage, Hits = Math.Max(1, hits) })
            {
                MissChance = blindApplies ? enemy.MissChance : 0f,
                Unblockable = enemy.Unblockable,
                DamagesMaxHp = enemy.DamagesMaxHp,
            };
        }

        private static void CopyAttackFlags(Intent from, Intent to)
        {
            to.MissChance = from.MissChance;
            to.Unblockable = from.Unblockable;
            to.DamagesMaxHp = from.DamagesMaxHp;
        }

        /// <summary>
        /// Turns until a charging enemy attacks, where 1 is the coming turn. Each turn below the charge length only adds
        /// charge; the turn after it reaches the length is the attack (Enemy.Attack).
        /// </summary>
        public static int ChargeTurns(EnemyState enemy) => Math.Max(1, enemy.ChargeLength - enemy.CurrentCharge + 1);

        private static Intent Stunned(string label) => new Intent(new IntentPart { Kind = IntentKind.Stunned, Label = label });

        /// <summary>Strength when it acts: what it has now, plus everything gained since the turn began (999 at most, as in the game).</summary>
        private static float Strength(Turn turn, EnemyState enemy)
        {
            float gained = (turn.Board.ExtraStrength + turn.Buffs) * enemy.StrengthFactor + turn.Own;
            return Math.Max(0f, Math.Min(MaxStrength, enemy.Strength + gained));
        }

        /// <summary>
        /// Damage per hit: base damage plus Strength, then the miniboss multiplier rounded up (only when it applies,
        /// as in the game; otherwise the value is used as is).
        /// </summary>
        private static float Damage(Turn turn, EnemyState enemy, float baseDamage)
        {
            float damage = baseDamage + Strength(turn, enemy);
            if (Math.Abs(enemy.DamageMultiplier - 1f) > 0.0001f)
            {
                damage = (float)Math.Ceiling(damage * enemy.DamageMultiplier);
            }
            return damage;
        }
    }
}
