using System.Collections.Generic;
using System.Linq;
using PeglinEnemyIntents.Core;
using Xunit;

namespace PeglinEnemyIntents.Tests
{
    public class TurnSimulatorTests
    {
        private static int _nextId = 1;

        private static EnemyState Walker(float melee = 5, float ranged = 2, int range = 1, int assetRange = 2)
        {
            return new EnemyState
            {
                Id = _nextId++,
                MeleeDamage = melee,
                RangedDamage = ranged,
                AttackRange = range,
                AttackAssetRange = assetRange,
                DefaultMovement = 1,
                MaxMovement = 2,
            };
        }

        private static Board BoardWith(int slots, params (Lane lane, int slot, EnemyState enemy)[] placed)
        {
            var board = new Board(slots);
            foreach ((Lane lane, int slot, EnemyState enemy) in placed)
            {
                board.Row(lane)[slot] = enemy;
            }
            board.EnemyCount = placed.Length;
            return board;
        }

        private static Intent Only(Board board, EnemyState enemy) => TurnSimulator.Predict(board)[enemy.Id];

        [Fact]
        public void NullOrEmptyBoard_PredictsNothing()
        {
            Assert.Empty(TurnSimulator.Predict(null));
            Assert.Empty(TurnSimulator.Predict(new Board(5)));
            Assert.Empty(TurnSimulator.Predict(new Board(0)));
        }

        [Fact]
        public void FrontEnemy_Melees_WithStrength()
        {
            EnemyState slime = Walker(melee: 5);
            slime.Strength = 2;
            Intent intent = Only(BoardWith(5, (Lane.Ground, 0, slime)), slime);

            Assert.Equal(IntentKind.Melee, intent.Main.Kind);
            Assert.Equal(7f, intent.Main.Amount);
            Assert.Equal(1, intent.Main.Hits);
        }

        [Fact]
        public void MinibossMultiplier_RoundsUp_OnlyWhenItApplies()
        {
            EnemyState plain = Walker(melee: 5);
            plain.Strength = 0.5f;
            Assert.Equal(5.5f, Only(BoardWith(3, (Lane.Ground, 0, plain)), plain).Main.Amount);

            EnemyState mini = Walker(melee: 5);
            mini.DamageMultiplier = 1.25f;
            Assert.Equal(7f, Only(BoardWith(3, (Lane.Ground, 0, mini)), mini).Main.Amount);
        }

        [Fact]
        public void ChallengeStrength_AddsToEveryAttack()
        {
            EnemyState slime = Walker(melee: 5);
            Board board = BoardWith(3, (Lane.Ground, 0, slime));
            board.ExtraStrength = 1;
            Assert.Equal(6f, Only(board, slime).Main.Amount);
        }

        [Fact]
        public void EnemyBehind_Walks_OneSlot_WhenFree()
        {
            EnemyState back = Walker();
            Intent intent = Only(BoardWith(5, (Lane.Ground, 2, back)), back);

            Assert.Equal(IntentKind.Move, intent.Main.Kind);
            Assert.Equal(1f, intent.Main.Amount);
        }

        [Fact]
        public void BlockedWalker_JumpsOverToMaxMovement()
        {
            EnemyState front = Walker();
            EnemyState mid = Walker();
            EnemyState back = Walker();
            back.MaxMovement = 3;
            Board board = BoardWith(6, (Lane.Ground, 0, front), (Lane.Ground, 2, mid), (Lane.Ground, 3, back));
            // mid walks 2 -> 1, freeing slot 2 for back.
            var intents = TurnSimulator.Predict(board);
            Assert.Equal(IntentKind.Move, intents[mid.Id].Main.Kind);
            Assert.Equal(IntentKind.Move, intents[back.Id].Main.Kind);
            Assert.Equal(1f, intents[back.Id].Main.Amount);
        }

        [Fact]
        public void FullyBlockedWalker_DoesNothing()
        {
            EnemyState a = Walker();
            EnemyState b = Walker();
            EnemyState c = Walker();
            c.MaxMovement = 2;
            Board board = BoardWith(3, (Lane.Ground, 0, a), (Lane.Ground, 1, b), (Lane.Ground, 2, c));
            var intents = TurnSimulator.Predict(board);

            Assert.Equal(IntentKind.Melee, intents[a.Id].Main.Kind);
            Assert.Equal(IntentKind.None, intents[b.Id].Main.Kind);
            Assert.Equal(IntentKind.None, intents[c.Id].Main.Kind);
        }

        [Fact]
        public void MovesAreSequential_TheEnemyBehindUsesTheFreedSlot()
        {
            EnemyState first = Walker();
            EnemyState second = Walker();
            second.MaxMovement = 1;
            // first at 1 walks to 0; second at 2 then walks into 1.
            Board board = BoardWith(4, (Lane.Ground, 1, first), (Lane.Ground, 2, second));
            var intents = TurnSimulator.Predict(board);

            Assert.Equal(IntentKind.Move, intents[first.Id].Main.Kind);
            Assert.Equal(IntentKind.Move, intents[second.Id].Main.Kind);
            // The input board isn't changed.
            Assert.Same(first, board.Ground[1]);
            Assert.Null(board.Ground[0]);
        }

        [Fact]
        public void WalkerThatReachesTheFront_DoesNotAttackOnTheSameTurn()
        {
            EnemyState walker = Walker();
            Intent intent = Only(BoardWith(3, (Lane.Ground, 1, walker)), walker);
            Assert.Equal(IntentKind.Move, intent.Main.Kind);
            Assert.Empty(intent.Extras);
        }

        [Fact]
        public void FreeMovement_GoesToTheFrontmostEmptySlot_WhenTheFrontIsWithinSpeed()
        {
            EnemyState front = Walker();
            EnemyState flier = Walker();
            flier.FreeMovement = true;
            flier.MaxMovement = 4;
            Board board = BoardWith(6, (Lane.Ground, 0, front), (Lane.Ground, 4, flier));
            Intent intent = Only(board, flier);
            Assert.Equal(IntentKind.Move, intent.Main.Kind);
            Assert.Equal(3f, intent.Main.Amount); // 4 -> 1 (slot 0 taken)
            Assert.Equal(1, TurnSimulator.FreeMovementTarget(board.Ground, 4, 4));
        }

        [Fact]
        public void FreeMovement_StaysPut_WhenTheFrontIsBeyondItsSpeed()
        {
            // The game's loop (CalculateFreeMovement) starts at slot 0 and stops as soon as slot 0 is out of reach,
            // so a free mover further back than its speed never moves. The simulator copies that.
            var row = new EnemyState[6];
            row[4] = Walker();
            Assert.Equal(4, TurnSimulator.FreeMovementTarget(row, 4, 3));
            Assert.Equal(0, TurnSimulator.FreeMovementTarget(row, 4, 4));
            Assert.Equal(0, TurnSimulator.FreeMovementTarget(row, 0, 1));
        }

        [Fact]
        public void MovementTarget_EdgeCases()
        {
            var row = new EnemyState[4];
            Assert.Equal(0, TurnSimulator.MovementTarget(row, 0, 1, 2));
            Assert.Equal(1, TurnSimulator.MovementTarget(row, 3, 2, 2));
            row[2] = Walker();
            row[1] = Walker();
            Assert.Equal(3, TurnSimulator.MovementTarget(row, 3, 1, 2));
            Assert.Equal(0, TurnSimulator.MovementTarget(row, 3, 1, 3));
        }

        [Fact]
        public void InRange_WithSomeoneInFront_Shoots()
        {
            EnemyState front = Walker();
            EnemyState archer = Walker(ranged: 3, range: 3, assetRange: 3);
            Intent intent = Only(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 2, archer)), archer);

            Assert.Equal(IntentKind.Ranged, intent.Main.Kind);
            Assert.Equal(3f, intent.Main.Amount);
        }

        [Fact]
        public void InRange_WithNobodyInFront_Walks_UnlessRangeOverMelee()
        {
            EnemyState archer = Walker(ranged: 3, range: 3, assetRange: 3);
            Assert.Equal(IntentKind.Move, Only(BoardWith(5, (Lane.Ground, 2, archer)), archer).Main.Kind);

            EnemyState sniper = Walker(ranged: 3, range: 3, assetRange: 3);
            sniper.RangeOverMelee = true;
            Assert.Equal(IntentKind.Ranged, Only(BoardWith(5, (Lane.Ground, 2, sniper)), sniper).Main.Kind);
        }

        [Fact]
        public void RangeIsInclusive_AtTheEdge()
        {
            EnemyState front = Walker();
            EnemyState edge = Walker(range: 3, assetRange: 3);
            EnemyState beyond = Walker(range: 3, assetRange: 3);
            Board board = BoardWith(6, (Lane.Ground, 0, front), (Lane.Ground, 2, edge), (Lane.Ground, 3, beyond));
            var intents = TurnSimulator.Predict(board);
            Assert.Equal(IntentKind.Ranged, intents[edge.Id].Main.Kind);
            Assert.Equal(IntentKind.Move, intents[beyond.Id].Main.Kind);
        }

        [Fact]
        public void OnlyRanged_ShootsFromAnywhere_EvenAtTheFront()
        {
            EnemyState turret = Walker(ranged: 4);
            turret.IsOnlyRanged = true;
            Intent front = Only(BoardWith(5, (Lane.Ground, 0, turret)), turret);
            Assert.Equal(IntentKind.Ranged, front.Main.Kind);

            EnemyState far = Walker(ranged: 4);
            far.IsOnlyRanged = true;
            Assert.Equal(IntentKind.Ranged, Only(BoardWith(5, (Lane.Stationary, 4, far)), far).Main.Kind);
        }

        [Fact]
        public void UseRangedForMelee_ShootsFromTheFront()
        {
            EnemyState e = Walker(ranged: 4);
            e.UseRangedForMelee = true;
            Assert.Equal(IntentKind.Ranged, Only(BoardWith(3, (Lane.Ground, 0, e)), e).Main.Kind);
        }

        [Fact]
        public void ExtraAttacks_AreHits_ButNotForMaxHpAttacks()
        {
            EnemyState e = Walker(ranged: 3, range: 3, assetRange: 3);
            e.IsOnlyRanged = true;
            e.ExtraAttacks = 2;
            Intent intent = Only(BoardWith(3, (Lane.Flying, 1, e)), e);
            Assert.Equal(3, intent.Main.Hits);

            e.DamagesMaxHp = true;
            intent = Only(BoardWith(3, (Lane.Flying, 1, e)), e);
            Assert.Equal(1, intent.Main.Hits);
            Assert.True(intent.DamagesMaxHp);
        }

        [Fact]
        public void Stunned_SkipsAttackAndMove()
        {
            EnemyState front = Walker();
            front.Stunned = true;
            EnemyState back = Walker();
            back.Stunned = true;
            var intents = TurnSimulator.Predict(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 2, back)));
            Assert.Equal(IntentKind.Stunned, intents[front.Id].Main.Kind);
            Assert.Equal(IntentKind.Stunned, intents[back.Id].Main.Kind);
        }

        [Fact]
        public void StunnedWalker_StaysPut_SoTheOneBehindCantTakeItsSlot()
        {
            EnemyState stunned = Walker();
            stunned.Stunned = true;
            EnemyState behind = Walker();
            behind.MaxMovement = 1;
            var intents = TurnSimulator.Predict(BoardWith(5, (Lane.Ground, 1, stunned), (Lane.Ground, 2, behind)));
            Assert.Equal(IntentKind.Stunned, intents[stunned.Id].Main.Kind);
            Assert.Equal(IntentKind.None, intents[behind.Id].Main.Kind);
        }

        [Fact]
        public void Thorned_CantMove_ButStillAttacksFromTheFront()
        {
            EnemyState front = Walker(melee: 6);
            front.Thorned = true;
            EnemyState back = Walker();
            back.Thorned = true;
            var intents = TurnSimulator.Predict(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 2, back)));
            Assert.Equal(IntentKind.Melee, intents[front.Id].Main.Kind);
            Assert.Equal(IntentKind.Stunned, intents[back.Id].Main.Kind);
            Assert.Contains("Thorned", intents[back.Id].Main.Label);
        }

        [Fact]
        public void SkippedAction_ShowsAsSkippingItsTurn()
        {
            EnemyState e = Walker();
            e.SkipNextAction = true;
            Intent intent = Only(BoardWith(3, (Lane.Ground, 0, e)), e);
            Assert.Equal(IntentKind.Stunned, intent.Main.Kind);
            Assert.Equal("Skips its turn.", intent.Main.Label);
        }

        [Fact]
        public void DeadOrAttackless_DoesNothing()
        {
            EnemyState dead = Walker();
            dead.Alive = false;
            EnemyState noAttack = Walker();
            noAttack.HasAttack = false;
            EnemyState cantAttack = Walker();
            cantAttack.CanAttack = false;
            Assert.Equal(IntentKind.None, Only(BoardWith(3, (Lane.Ground, 0, dead)), dead).Main.Kind);
            Assert.Equal(IntentKind.None, Only(BoardWith(3, (Lane.Ground, 0, noAttack)), noAttack).Main.Kind);
            Assert.Equal(IntentKind.None, Only(BoardWith(3, (Lane.Ground, 0, cantAttack)), cantAttack).Main.Kind);
        }

        [Fact]
        public void Charging_CountsTurnsIncludingTheAttack()
        {
            EnemyState bush = Walker(melee: 18);
            bush.ChargeLength = 2;
            bush.CurrentCharge = 0;
            Intent intent = Only(BoardWith(3, (Lane.Ground, 0, bush)), bush);
            Assert.Equal(IntentKind.Charging, intent.Main.Kind);
            Assert.Equal(3, intent.Main.Turns);
            Assert.Equal(IntentKind.Melee, intent.Main.ChargedKind);
            Assert.Equal(18f, intent.Main.Amount);

            bush.CurrentCharge = 1;
            Assert.Equal(2, Only(BoardWith(3, (Lane.Ground, 0, bush)), bush).Main.Turns);

            bush.CurrentCharge = 2;
            Intent fires = Only(BoardWith(3, (Lane.Ground, 0, bush)), bush);
            Assert.Equal(IntentKind.Melee, fires.Main.Kind);
        }

        [Fact]
        public void BuffAllies_AlternatesWithShooting_AndNeedsEnoughAllies()
        {
            EnemyState front = Walker();
            EnemyState bat = Walker(ranged: 2, range: 3, assetRange: 3);
            bat.BuffAllies = new Countdown { Interval = 1, TurnsSince = 1 };
            bat.BuffAmount = 1;
            bat.BuffAlliesRequired = 1;
            Board board = BoardWith(5, (Lane.Flying, 0, front), (Lane.Flying, 2, bat));
            Intent buff = Only(board, bat);
            Assert.Equal(IntentKind.Buff, buff.Main.Kind);
            Assert.Equal(1f, buff.Main.Amount);

            bat.BuffAllies.TurnsSince = 0;
            Assert.Equal(IntentKind.Ranged, Only(board, bat).Main.Kind);

            bat.BuffAllies.TurnsSince = 1;
            board.EnemyCount = 1;
            Assert.Equal(IntentKind.Ranged, Only(board, bat).Main.Kind);
        }

        [Fact]
        public void BuffAllies_Shoots_EvenOutOfItsAttackRange()
        {
            // StartAttackCoroutine sends buffers to RangedAttack before checking the attack's range.
            EnemyState front = Walker();
            EnemyState bat = Walker(ranged: 2, range: 5, assetRange: 1);
            bat.BuffAllies = new Countdown { Interval = 2, TurnsSince = 0 };
            Intent intent = Only(BoardWith(6, (Lane.Flying, 0, front), (Lane.Flying, 3, bat)), bat);
            Assert.Equal(IntentKind.Ranged, intent.Main.Kind);
        }

        [Fact]
        public void Heal_NeedsEnoughDamagedAllies_AndAddsHealPerStrength()
        {
            EnemyState front = Walker();
            EnemyState healer = Walker(range: 3, assetRange: 3);
            healer.HealAllies = new Countdown { Interval = 1, TurnsSince = 1 };
            healer.HealAmount = 30;
            healer.HealPerStrength = 5;
            healer.Strength = 2;
            healer.HealDamagedRequired = 1;
            Board board = BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 1, healer));
            board.DamagedEnemyCount = 2;
            Intent heal = Only(board, healer);
            Assert.Equal(IntentKind.Heal, heal.Main.Kind);
            Assert.Equal(40f, heal.Main.Amount);

            board.DamagedEnemyCount = 1;
            Assert.Equal(IntentKind.Ranged, Only(board, healer).Main.Kind);
        }

        [Fact]
        public void BuffBeatsHealBeatsDebuff()
        {
            EnemyState front = Walker();
            EnemyState e = Walker(range: 3, assetRange: 3);
            e.BuffAllies = new Countdown { TurnsSince = 1 };
            e.HealAllies = new Countdown { TurnsSince = 1 };
            e.DebuffPeglin = new Countdown { TurnsSince = 1 };
            e.Debuffs.Add(new StatusApplication(4, 2));
            Board board = BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 1, e));
            board.DamagedEnemyCount = 5;
            Assert.Equal(IntentKind.Buff, Only(board, e).Main.Kind);

            e.BuffAllies = null;
            Assert.Equal(IntentKind.Heal, Only(board, e).Main.Kind);

            e.HealAllies = null;
            Intent debuff = Only(board, e);
            Assert.Equal(IntentKind.Debuff, debuff.Main.Kind);
            Assert.Equal(4, debuff.Main.Statuses.Single().Type);
            Assert.Equal(2, debuff.Main.Statuses.Single().Intensity);
        }

        [Fact]
        public void MeleeBuffAndMeleeDebuff_AreExtras()
        {
            EnemyState e = Walker(melee: 4);
            e.BuffAllies = new Countdown { TurnsSince = 1 };
            e.BuffAfterMelee = true;
            e.BuffAmount = 2;
            e.MeleeDebuffs.Add(new StatusApplication(3, 1));
            Board board = BoardWith(3, (Lane.Ground, 0, e), (Lane.Ground, 1, Walker()), (Lane.Ground, 2, Walker()));
            Intent intent = Only(board, e);
            Assert.Equal(IntentKind.Melee, intent.Main.Kind);
            Assert.Equal(new[] { IntentKind.Buff, IntentKind.Debuff }, intent.Extras.Select(p => p.Kind));
            Assert.Equal(6f, intent.Main.Amount); // the game buffs before it works out the hit
        }

        // ---- Changes during the enemies' turn ----

        private static EnemyState Buffer(int amount)
        {
            EnemyState e = Walker(range: 5, assetRange: 5);
            e.IsOnlyRanged = true;
            e.BuffAllies = new Countdown { TurnsSince = 1 };
            e.BuffAmount = amount;
            return e;
        }

        private static EnemyState Archer(float damage)
        {
            EnemyState e = Walker(ranged: damage, range: 5, assetRange: 5);
            e.IsOnlyRanged = true;
            return e;
        }

        [Fact]
        public void Buff_CountsForEnemiesActingLater_NotEarlier()
        {
            EnemyState early = Archer(3), buffer = Buffer(2), late = Archer(3), immune = Archer(3), doubled = Archer(3);
            immune.StrengthFactor = 0f;
            doubled.StrengthFactor = 2f;
            Board board = BoardWith(5, (Lane.Ground, 0, early), (Lane.Ground, 1, buffer), (Lane.Ground, 2, late), (Lane.Ground, 3, immune), (Lane.Ground, 4, doubled));
            var intents = TurnSimulator.Predict(board);
            Assert.Equal(IntentKind.Buff, intents[buffer.Id].Main.Kind);
            Assert.Equal(3f, intents[early.Id].Main.Amount);
            Assert.Equal(5f, intents[late.Id].Main.Amount);
            Assert.Equal(3f, intents[immune.Id].Main.Amount);
            Assert.Equal(7f, intents[doubled.Id].Main.Amount);
            Assert.Equal(0f, late.Strength);
            Assert.Equal(5f, TurnSimulator.Predict(board)[late.Id].Main.Amount); // asking twice doesn't add up
        }

        [Fact]
        public void Buff_FromAChargingEnemy_DoesNotCountYet()
        {
            EnemyState charging = Buffer(2), late = Archer(3);
            charging.ChargeLength = 2;
            var intents = TurnSimulator.Predict(BoardWith(5, (Lane.Ground, 0, charging), (Lane.Ground, 1, late), (Lane.Ground, 2, Archer(1))));
            Assert.Equal(IntentKind.Charging, intents[charging.Id].Main.Kind);
            Assert.Equal(3f, intents[late.Id].Main.Amount);
        }

        [Fact]
        public void Strength_StopsAt999()
        {
            EnemyState late = Archer(1);
            late.Strength = 998;
            Assert.Equal(1000f, TurnSimulator.Predict(BoardWith(3, (Lane.Ground, 0, Buffer(5)), (Lane.Ground, 1, late)))[late.Id].Main.Amount);
        }

        [Fact]
        public void SelfBuff_AsAFreeAction_CountsForItsOwnAttackOnly()
        {
            EnemyState e = Walker(melee: 4), other = Archer(3);
            e.AltActions.Add(new AltAction { Kind = IntentKind.Buff, IsFree = true, StrengthGain = 3 });
            var intents = TurnSimulator.Predict(BoardWith(3, (Lane.Ground, 0, e), (Lane.Ground, 1, other)));
            Assert.Equal(7f, intents[e.Id].Main.Amount);
            Assert.Equal(3f, intents[other.Id].Main.Amount);
        }

        [Fact]
        public void DiesAfterMelee_FreesTheFrontSlot()
        {
            EnemyState bomber = Walker(), behind = Walker();
            behind.DefaultMovement = behind.MaxMovement = 1;
            Board board = BoardWith(3, (Lane.Ground, 0, bomber), (Lane.Ground, 1, behind));
            Assert.Equal(IntentKind.None, TurnSimulator.Predict(board)[behind.Id].Main.Kind);
            bomber.DiesAfterMelee = true;
            Assert.Equal(IntentKind.Move, TurnSimulator.Predict(board)[behind.Id].Main.Kind);
        }

        [Fact]
        public void MaxHpAction_AddsStrength_AndCarriesItsOwnFlags()
        {
            EnemyState radia = Walker();
            radia.Strength = 2;
            radia.MissChance = 0.5f;
            radia.AltActions.Add(new AltAction { Kind = IntentKind.Ranged, Damage = 5, AddsStrength = true, Unblockable = true, DamagesMaxHp = true });
            Intent intent = Only(BoardWith(3, (Lane.Stationary, 0, radia)), radia);
            Assert.Equal(7f, intent.Main.Amount);
            Assert.True(intent.Unblockable);
            Assert.True(intent.DamagesMaxHp);
            Assert.Equal(0f, intent.MissChance);
            Assert.Equal(7, IncomingDamage.Sum(new[] { intent }, 100).MaxHpLoss);
        }

        [Fact]
        public void FleeingEnemy_KeepsItsSlot_UntilTheOthersHaveMoved()
        {
            EnemyState leaving = Walker(), next = Walker();
            leaving.Custom = next.Custom = CustomRule.Flees;
            leaving.DefaultMovement = next.DefaultMovement = leaving.MaxMovement = next.MaxMovement = 1;
            Board board = BoardWith(4, (Lane.Ground, 3, leaving), (Lane.Ground, 2, next));
            board.SpecialMoveOrder.AddRange(new[] { leaving.Id, next.Id });
            var intents = TurnSimulator.Predict(board);
            Assert.Equal("Runs away.", intents[leaving.Id].Main.Label);
            Assert.DoesNotContain(intents[next.Id].Parts, p => p.Label.StartsWith("Runs"));
        }

        [Fact]
        public void Stomper_ShowsItsMeleeStatuses()
        {
            EnemyState stomper = Walker();
            stomper.Custom = CustomRule.Stomp;
            stomper.MeleeDebuffs.Add(new StatusApplication(3, 1));
            Assert.Equal(IntentKind.Debuff, Only(BoardWith(3, (Lane.Ground, 0, stomper)), stomper).Extras.Single().Kind);
        }

        [Fact]
        public void EqualPriorityActions_RunInTheGamesOrder()
        {
            EnemyState boss = Walker();
            boss.AltActions.Add(new AltAction { Kind = IntentKind.Summon });
            boss.AltActions.Add(new AltAction { Kind = IntentKind.Special });
            Assert.Equal(IntentKind.Special, Only(BoardWith(3, (Lane.Ground, 0, boss)), boss).Main.Kind);
        }

        [Fact]
        public void AltAction_TakesTheTurn_WhenItsChargeWraps()
        {
            EnemyState boss = Walker(melee: 10);
            boss.AltActions.Add(new AltAction { Kind = IntentKind.Summon, ChargeTurns = 2, CurrentChargeTurns = 2 });
            Intent intent = Only(BoardWith(3, (Lane.Ground, 0, boss)), boss);
            Assert.Equal(IntentKind.Summon, intent.Main.Kind);

            boss.AltActions[0].CurrentChargeTurns = 1;
            Assert.Equal(IntentKind.Melee, Only(BoardWith(3, (Lane.Ground, 0, boss)), boss).Main.Kind);
        }

        [Fact]
        public void AltAction_WithUnmetConditions_IsSkipped()
        {
            EnemyState boss = Walker(melee: 10);
            boss.AltActions.Add(new AltAction { Kind = IntentKind.Summon, ConditionsMet = false });
            Assert.Equal(IntentKind.Melee, Only(BoardWith(3, (Lane.Ground, 0, boss)), boss).Main.Kind);
        }

        [Fact]
        public void FreeAltAction_HappensAsWellAsTheAttack()
        {
            EnemyState boss = Walker(melee: 10);
            boss.AltActions.Add(new AltAction { Kind = IntentKind.Special, IsFree = true, Label = "Adds fire." });
            Intent intent = Only(BoardWith(3, (Lane.Ground, 0, boss)), boss);
            Assert.Equal(IntentKind.Melee, intent.Main.Kind);
            Assert.Equal("Adds fire.", intent.Extras.Single().Label);
        }

        [Fact]
        public void AltActions_RunInPriorityOrder_AndStopAtTheFirstTurnTaker()
        {
            EnemyState boss = Walker(melee: 10);
            boss.AltActions.Add(new AltAction { Kind = IntentKind.Special, Priority = 1, Label = "low" });
            boss.AltActions.Add(new AltAction { Kind = IntentKind.Summon, Priority = 5, Label = "high" });
            boss.AltActions.Add(new AltAction { Kind = IntentKind.Buff, Priority = 5, IsFree = true, Label = "free" });
            Intent intent = Only(BoardWith(3, (Lane.Ground, 0, boss)), boss);
            Assert.Equal("high", intent.Main.Label);
            Assert.Equal(new[] { "free" }, intent.Extras.Select(p => p.Label));
        }

        [Fact]
        public void AltAction_AllowActionsAfter_KeepsGoing()
        {
            EnemyState boss = Walker(melee: 10);
            boss.AltActions.Add(new AltAction { Kind = IntentKind.Summon, Priority = 5, AllowActionsAfter = true, Label = "a" });
            boss.AltActions.Add(new AltAction { Kind = IntentKind.Special, Priority = 1, Label = "b" });
            Intent intent = Only(BoardWith(3, (Lane.Ground, 0, boss)), boss);
            Assert.Equal("a", intent.Main.Label);
            Assert.Equal(new[] { "b" }, intent.Extras.Select(p => p.Label));
        }

        [Fact]
        public void OnlyFreeActions_WithNoAttack_PromotesTheFirstFreeAction()
        {
            EnemyState e = Walker();
            e.CanAttack = false;
            e.AltActions.Add(new AltAction { Kind = IntentKind.Special, IsFree = true, Label = "x" });
            Intent intent = Only(BoardWith(3, (Lane.Ground, 0, e)), e);
            Assert.Equal("x", intent.Main.Label);
            Assert.Empty(intent.Extras);
        }

        [Fact]
        public void AltAction_TurnsUntilActs_WrapsAround()
        {
            var action = new AltAction { ChargeTurns = 2, CurrentChargeTurns = 0 };
            Assert.Equal(3, action.TurnsUntilActs);
            action.CurrentChargeTurns = 2;
            Assert.Equal(1, action.TurnsUntilActs);
            action.CurrentChargeTurns = 5; // already wrapped in the game; treated modulo
            Assert.Equal(1, action.TurnsUntilActs);
            Assert.Equal(1, new AltAction().TurnsUntilActs);
        }

        [Fact]
        public void Blind_AppliesToShots_AndToMeleeUnlessImmune()
        {
            EnemyState e = Walker(melee: 5);
            e.MissChance = 0.12f;
            Assert.Equal(0.12f, Only(BoardWith(3, (Lane.Ground, 0, e)), e).MissChance);

            e.MeleeIgnoresBlind = true;
            Assert.Equal(0f, Only(BoardWith(3, (Lane.Ground, 0, e)), e).MissChance);
        }

        [Fact]
        public void Stomp_UsesRawMeleeDamage_AndDoesNothingOutOfRange()
        {
            EnemyState stomp = Walker(melee: 8, range: 3, assetRange: 2);
            stomp.Custom = CustomRule.Stomp;
            stomp.Strength = 5;
            EnemyState front = Walker();
            Board board = BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 1, stomp));
            Intent intent = Only(board, stomp);
            Assert.Equal(IntentKind.Melee, intent.Main.Kind);
            Assert.Equal(8f, intent.Main.Amount);

            EnemyState far = Walker(melee: 8, range: 3, assetRange: 1);
            far.Custom = CustomRule.Stomp;
            Assert.Equal(IntentKind.None, Only(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 2, far)), far).Main.Kind);

            stomp.Thorned = true;
            Assert.Equal(IntentKind.Stunned, Only(board, stomp).Main.Kind);
        }

        [Fact]
        public void LandedFlier_DoesNotShoot()
        {
            EnemyState front = Walker();
            EnemyState e = Walker(range: 3, assetRange: 3);
            e.Custom = CustomRule.ShootsOnlyWhileFlying;
            Assert.Equal(IntentKind.None, Only(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 1, e)), e).Main.Kind);
        }

        [Fact]
        public void Dragon_ChargesThenBreathes()
        {
            EnemyState dragon = Walker(melee: 20, ranged: 40);
            dragon.IsOnlyRanged = true;
            dragon.Custom = CustomRule.DragonCharging;
            dragon.ChargeLength = 3;
            dragon.CurrentCharge = 1;
            Intent charging = Only(BoardWith(3, (Lane.Stationary, 0, dragon)), dragon);
            Assert.Equal(IntentKind.Charging, charging.Main.Kind);
            Assert.Equal(3, charging.Main.Turns);
            Assert.Equal(40f, charging.Main.Amount);

            dragon.CurrentCharge = 3;
            dragon.BreathHits = 4;
            dragon.SkipNextAction = true; // the dragon ignores it
            Intent breath = Only(BoardWith(3, (Lane.Stationary, 0, dragon)), dragon);
            Assert.Equal(IntentKind.Ranged, breath.Main.Kind);
            Assert.Equal(4, breath.Main.Hits);

            dragon.Custom = CustomRule.DragonMelee;
            dragon.Strength = 1;
            Intent bite = Only(BoardWith(3, (Lane.Stationary, 0, dragon)), dragon);
            Assert.Equal(IntentKind.Melee, bite.Main.Kind);
            Assert.Equal(21f, bite.Main.Amount);
        }

        [Fact]
        public void Unknown_CustomRule_ShowsUnknown_WhereverItStands()
        {
            EnemyState unknown = Walker();
            unknown.Custom = CustomRule.Unknown;
            Assert.Equal(IntentKind.Unknown, Only(BoardWith(3, (Lane.Ground, 0, unknown)), unknown).Main.Kind);
            Assert.Equal(IntentKind.Unknown, Only(BoardWith(3, (Lane.Ground, 2, unknown)), unknown).Main.Kind);
        }

        // ---- Enemies whose Move never moves them ----

        [Fact]
        public void NeverMoves_StaysPut_AndKeepsItsSlotBlocked()
        {
            EnemyState front = Walker();
            EnemyState fodder = Walker();
            fodder.NeverMoves = true;
            EnemyState behind = Walker();
            behind.MaxMovement = 1;
            // Slot 1 is free: a normal walker would step into it and free slot 2 for the one behind.
            Board board = BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 2, fodder), (Lane.Ground, 3, behind));
            var intents = TurnSimulator.Predict(board);
            Assert.Equal(IntentKind.None, intents[fodder.Id].Main.Kind);
            Assert.Equal(IntentKind.None, intents[behind.Id].Main.Kind);
        }

        [Fact]
        public void NeverMoves_MoveAndShootWalker_ShootsOnlyWhenItCouldNotMoveAnyway()
        {
            EnemyState a = Walker();
            EnemyState b = Walker();
            EnemyState stuck = Walker(ranged: 3);
            stuck.NeverMoves = true;
            stuck.MoveAndShoot = true;
            Assert.Equal(IntentKind.Ranged, Only(BoardWith(3, (Lane.Ground, 0, a), (Lane.Ground, 1, b), (Lane.Ground, 2, stuck)), stuck).Main.Kind);

            EnemyState free = Walker(ranged: 3);
            free.NeverMoves = true;
            free.MoveAndShoot = true;
            Assert.Equal(IntentKind.None, Only(BoardWith(5, (Lane.Ground, 0, a), (Lane.Ground, 3, free)), free).Main.Kind);
        }

        [Fact]
        public void NeverMoves_StillAttacksInRange()
        {
            EnemyState barricade = Walker(melee: 4);
            barricade.NeverMoves = true;
            Assert.Equal(IntentKind.Melee, Only(BoardWith(3, (Lane.Ground, 0, barricade)), barricade).Main.Kind);
        }

        // ---- Alternate fliers ----

        private static EnemyState AltFlier()
        {
            EnemyState e = Walker(ranged: 3, range: 4, assetRange: 4);
            e.IsOnlyRanged = true;
            e.Custom = CustomRule.AlternateFlying;
            e.NeverMoves = true;
            return e;
        }

        private static Board WithOrder(Board board, params EnemyState[] movers)
        {
            foreach (EnemyState mover in movers)
            {
                board.SpecialMoveOrder.Add(mover.Id);
            }
            return board;
        }

        [Fact]
        public void AlternateFlier_OnTheGround_FliesUpAndShoots()
        {
            EnemyState front = Walker();
            EnemyState flier = AltFlier();
            Board board = WithOrder(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 2, flier)), flier);
            Intent intent = Only(board, flier);
            Assert.Equal(IntentKind.Ranged, intent.Main.Kind);
            Assert.Equal(3f, intent.Main.Amount);
        }

        [Fact]
        public void AlternateFlier_InTheAir_LandsAndDoesNotShoot()
        {
            EnemyState front = Walker();
            EnemyState flier = AltFlier();
            Board board = WithOrder(BoardWith(5, (Lane.Ground, 0, front), (Lane.Flying, 2, flier)), flier);
            Assert.Equal(IntentKind.None, Only(board, flier).Main.Kind);
        }

        [Fact]
        public void AlternateFlier_StaysWhenTheOtherLaneIsTaken_OrWhenStunnedOrThorned()
        {
            EnemyState front = Walker();
            EnemyState above = Walker();
            EnemyState flier = AltFlier();
            // Grounded, the slot above is taken: stays grounded, so no shot.
            Board blocked = WithOrder(BoardWith(5, (Lane.Ground, 0, front), (Lane.Flying, 2, above), (Lane.Ground, 2, flier)), flier);
            Assert.Equal(IntentKind.None, Only(blocked, flier).Main.Kind);

            // Flying and Thorned: can't land, so it shoots.
            EnemyState thorned = AltFlier();
            thorned.Thorned = true;
            Board air = WithOrder(BoardWith(5, (Lane.Ground, 0, front), (Lane.Flying, 2, thorned)), thorned);
            Assert.Equal(IntentKind.Ranged, Only(air, thorned).Main.Kind);
        }

        [Fact]
        public void AlternateFlier_WithoutSpecialMoveOrder_IsReadFromItsLane()
        {
            // No order given (nothing to swap): it behaves as an ordinary enemy where it stands, and never moves.
            EnemyState front = Walker();
            EnemyState flier = AltFlier();
            Assert.Equal(IntentKind.Ranged, Only(BoardWith(5, (Lane.Ground, 0, front), (Lane.Flying, 2, flier)), flier).Main.Kind);
        }

        [Fact]
        public void SpecialMove_DoesNotChangeTheBoardPassedIn()
        {
            EnemyState front = Walker();
            EnemyState flier = AltFlier();
            Board board = WithOrder(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 2, flier)), flier);
            TurnSimulator.Predict(board);
            Assert.Same(flier, board.Ground[2]);
            Assert.Null(board.Flying[2]);
            Assert.Equal(CustomRule.AlternateFlying, flier.Custom);
        }

        [Fact]
        public void SpecialMoveOrder_IgnoresIdsNotOnTheBoard()
        {
            EnemyState front = Walker();
            Board board = BoardWith(3, (Lane.Ground, 0, front));
            board.SpecialMoveOrder.Add(12345);
            Assert.Single(TurnSimulator.Predict(board));
        }

        // ---- Fleeing enemies ----

        private static EnemyState Fleer()
        {
            EnemyState e = Walker(melee: 2);
            e.Custom = CustomRule.Flees;
            e.NeverMoves = true;
            return e;
        }

        [Fact]
        public void Fleer_RunsBack_ThenActsFromItsNewSlot()
        {
            EnemyState front = Walker();
            EnemyState fleer = Fleer();
            Board board = WithOrder(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 1, fleer)), fleer);
            Intent intent = Only(board, fleer);
            // Ran back to slot 2: out of melee range and it can't walk, so the run is all it does.
            Assert.Equal(IntentKind.Move, intent.Main.Kind);
            Assert.Equal(1f, intent.Main.Amount);
            Assert.Equal("Runs back first.", intent.Main.Label);
        }

        [Fact]
        public void Fleer_InTheFront_RunsBack_InsteadOfAttacking()
        {
            EnemyState fleer = Fleer();
            Board board = WithOrder(BoardWith(5, (Lane.Ground, 0, fleer)), fleer);
            Intent intent = Only(board, fleer);
            Assert.Equal(IntentKind.Move, intent.Main.Kind);
            Assert.DoesNotContain(intent.Parts, p => p.Kind == IntentKind.Melee);
        }

        [Fact]
        public void Fleer_AtTheBack_RunsAway_AndFreesItsSlot()
        {
            EnemyState fleer = Fleer();
            EnemyState front = Walker();
            Board board = WithOrder(BoardWith(3, (Lane.Ground, 0, front), (Lane.Ground, 2, fleer)), fleer);
            Intent intent = Only(board, fleer);
            Assert.Equal(IntentKind.Special, intent.Main.Kind);
            Assert.Equal("Runs away.", intent.Main.Label);
        }

        [Fact]
        public void Fleer_StunnedOrThorned_StaysAndAttacks()
        {
            EnemyState fleer = Fleer();
            fleer.Thorned = true;
            Board board = WithOrder(BoardWith(5, (Lane.Ground, 0, fleer)), fleer);
            Assert.Equal(IntentKind.Melee, Only(board, fleer).Main.Kind);
        }

        [Fact]
        public void Fleer_BlockedBehind_UsesMaxMovement_OrRunsOffTheEnd()
        {
            EnemyState fleer = Fleer();
            fleer.DefaultMovement = 1;
            fleer.MaxMovement = 2;
            EnemyState block = Walker();
            EnemyState front = Walker();
            // Slot 2 taken, slot 3 free: runs back two.
            Board board = WithOrder(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 1, fleer), (Lane.Ground, 2, block)), fleer);
            Assert.Equal(2f, Only(board, fleer).Main.Amount);

            // Slot 3 is past the end of a 3-slot board: it runs away.
            Board small = WithOrder(BoardWith(3, (Lane.Ground, 0, front), (Lane.Ground, 1, fleer), (Lane.Ground, 2, block)), fleer);
            Assert.Equal(IntentKind.Special, Only(small, fleer).Main.Kind);
        }

        // ---- Rotating squares ----

        private static EnemyState Square(int rotation, int slot)
        {
            EnemyState e = Walker(melee: 6);
            e.Custom = CustomRule.Rotates;
            e.NeverMoves = true;
            e.Rotation = rotation;
            e.RotationSlot = slot;
            return e;
        }

        [Fact]
        public void Square_RollsDownToTheGround_ThenAttacksFromThere()
        {
            // Rotation 1: flying slot 0 -> ground slot 0, where it melees.
            EnemyState square = Square(1, 0);
            Board board = WithOrder(BoardWith(3, (Lane.Flying, 0, square)), square);
            Assert.Equal(IntentKind.Melee, Only(board, square).Main.Kind);
        }

        [Fact]
        public void Square_RollsBackOnTheGround_AndStopsAttacking()
        {
            // Rotation 2: ground slot 1 -> ground slot 0. Rotation 0: flying slot 0 -> flying slot 1.
            EnemyState down = Square(2, 1);
            Assert.Equal(IntentKind.Melee, Only(WithOrder(BoardWith(3, (Lane.Ground, 1, down)), down), down).Main.Kind);

            EnemyState front = Walker();
            EnemyState away = Square(0, 0);
            Assert.Equal(IntentKind.None, Only(WithOrder(BoardWith(3, (Lane.Ground, 0, front), (Lane.Flying, 0, away)), away), away).Main.Kind);
        }

        [Fact]
        public void Square_OffTheBoard_OrBadRotation_IsUnknown()
        {
            EnemyState edge = Square(0, 2);
            Assert.Equal(IntentKind.Unknown, Only(WithOrder(BoardWith(3, (Lane.Flying, 2, edge)), edge), edge).Main.Kind);
            EnemyState odd = Square(7, 0);
            Assert.Equal(IntentKind.Unknown, Only(WithOrder(BoardWith(3, (Lane.Flying, 0, odd)), odd), odd).Main.Kind);
            EnemyState low = Square(2, 0);
            Assert.Equal(IntentKind.Unknown, Only(WithOrder(BoardWith(3, (Lane.Ground, 0, low)), low), low).Main.Kind);
        }

        [Fact]
        public void Square_Stunned_DoesNotRoll()
        {
            EnemyState square = Square(1, 0);
            square.Stunned = true;
            Board board = WithOrder(BoardWith(3, (Lane.Flying, 0, square)), square);
            Assert.Equal(IntentKind.Stunned, Only(board, square).Main.Kind);
        }

        // ---- Teleporters ----

        private static EnemyState Teleporter(bool ready)
        {
            EnemyState e = Walker(melee: 9);
            e.Custom = CustomRule.Teleport;
            e.FreeMovement = true;
            e.MaxMovement = 99;
            e.TeleportReady = ready;
            return e;
        }

        [Fact]
        public void Teleporter_GetsReady_ThenTeleportsToTheFront()
        {
            EnemyState first = Teleporter(ready: false);
            Intent ready = Only(BoardWith(5, (Lane.Ground, 3, first)), first);
            Assert.Equal(IntentKind.Charging, ready.Main.Kind);
            Assert.Equal(2, ready.Main.Turns);

            EnemyState second = Teleporter(ready: true);
            EnemyState behind = Walker();
            Board board = BoardWith(5, (Lane.Ground, 3, second), (Lane.Ground, 4, behind));
            var intents = TurnSimulator.Predict(board);
            Assert.Equal(IntentKind.Move, intents[second.Id].Main.Kind);
            Assert.Equal(3f, intents[second.Id].Main.Amount);
            // Its old slot is free for the walker behind.
            Assert.Equal(IntentKind.Move, intents[behind.Id].Main.Kind);
        }

        [Fact]
        public void Teleporter_DoesNothing_WhenTheFrontIsTaken()
        {
            EnemyState front = Walker();
            EnemyState tp = Teleporter(ready: true);
            Assert.Equal(IntentKind.None, Only(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 3, tp)), tp).Main.Kind);
        }

        [Fact]
        public void Teleporter_ThornedOrStunned_CantMove_ButASkippedTurnDoesNotStopIt()
        {
            EnemyState thorned = Teleporter(ready: true);
            thorned.Thorned = true;
            Assert.Equal(IntentKind.Stunned, Only(BoardWith(5, (Lane.Ground, 3, thorned)), thorned).Main.Kind);

            EnemyState skipping = Teleporter(ready: true);
            skipping.SkipNextAction = true;
            Assert.Equal(IntentKind.Move, Only(BoardWith(5, (Lane.Ground, 3, skipping)), skipping).Main.Kind);
        }

        // ---- Demon wall ----

        private static EnemyState DemonWall()
        {
            EnemyState e = Walker(melee: 5);
            e.Custom = CustomRule.DemonWall;
            e.Strength = 3;
            return e;
        }

        [Fact]
        public void DemonWall_Bite_IsLethalAndUnblockable()
        {
            EnemyState wall = DemonWall();
            Intent bite = Only(BoardWith(3, (Lane.Ground, 0, wall)), wall);
            Assert.Equal(IntentKind.Melee, bite.Main.Kind);
            Assert.Equal(TurnSimulator.DemonWallBite, bite.Main.Amount);
            Assert.True(bite.Lethal);
            Assert.True(bite.Unblockable);
            Assert.Equal(0f, bite.MissChance);
        }

        [Fact]
        public void DemonWall_BiteBlockedByRelic_DealsNoDamage()
        {
            EnemyState wall = DemonWall();
            wall.BiteBlocked = true;
            Intent intent = Only(BoardWith(3, (Lane.Ground, 0, wall)), wall);
            Assert.Equal(IntentKind.Special, intent.Main.Kind);
            Assert.False(intent.Lethal);
        }

        [Fact]
        public void DemonWall_EatsAMinionInReach_InsteadOfWalking()
        {
            EnemyState wall = DemonWall();
            wall.MinionInReach = true;
            EnemyState behind = Walker();
            behind.MaxMovement = 1;
            Board board = BoardWith(5, (Lane.Ground, 2, wall), (Lane.Ground, 3, behind));
            var intents = TurnSimulator.Predict(board);
            Assert.Equal(IntentKind.Special, intents[wall.Id].Main.Kind);
            Assert.Equal("Eats a nearby minion.", intents[wall.Id].Main.Label);
            // It didn't move, so the walker behind is still blocked.
            Assert.Equal(IntentKind.None, intents[behind.Id].Main.Kind);

            wall.MinionInReach = false;
            Assert.Equal(IntentKind.Move, Only(BoardWith(5, (Lane.Ground, 2, wall)), wall).Main.Kind);
        }

        // ---- Upgraded slime boss ----

        [Fact]
        public void UpgradedSlime_ShootsTwice_WhenItMovesAndShoots()
        {
            EnemyState front = Walker();
            EnemyState slime = Walker(ranged: 4);
            slime.MoveAndShoot = true;
            slime.ShootsTwice = true;
            slime.ExtraAttacks = 1;
            Intent intent = Only(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 3, slime)), slime);
            Assert.Equal(IntentKind.Move, intent.Main.Kind);
            Assert.Equal(4, intent.Extras.Single(p => p.Kind == IntentKind.Ranged).Hits);

            slime.ChargeLength = 2;
            slime.CurrentCharge = 0;
            Intent charging = Only(BoardWith(3, (Lane.Ground, 0, front), (Lane.Ground, 1, Walker()), (Lane.Ground, 2, slime)), slime);
            Assert.Equal(IntentKind.Charging, charging.Main.Kind);
            Assert.Equal(4, charging.Main.Hits);
        }

        [Fact]
        public void UpgradedSlime_CountsDownBetweenItsTwoShots()
        {
            EnemyState front = Walker(), slime = Walker(ranged: 4);
            slime.MoveAndShoot = slime.ShootsTwice = true;
            slime.DebuffPeglin = new Countdown { TurnsSince = 1 };
            slime.Debuffs.Add(new StatusApplication(3, 1));
            Board board = BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 3, slime));
            Assert.Equal(new[] { IntentKind.Debuff, IntentKind.Ranged }, Only(board, slime).Extras.Select(p => p.Kind));
            slime.DebuffPeglin.TurnsSince = 0;
            Assert.Equal(new[] { IntentKind.Ranged, IntentKind.Debuff }, Only(board, slime).Extras.Select(p => p.Kind));
        }

        // ---- Alternate-action attacks ----

        [Fact]
        public void AltActionAttack_UsesItsHits_AndIgnoresBlind()
        {
            EnemyState e = Walker();
            e.MissChance = 0.3f;
            e.AltActions.Add(new AltAction { Kind = IntentKind.Ranged, Damage = 30, Hits = 2 });
            Intent intent = Only(BoardWith(3, (Lane.Ground, 0, e)), e);
            Assert.Equal(IntentKind.Ranged, intent.Main.Kind);
            Assert.Equal(2, intent.Main.Hits);
            Assert.Equal(0f, intent.MissChance);
        }

        [Fact]
        public void FreeAltAction_KeepsTheAttacksOwnBlindRule()
        {
            EnemyState e = Walker(melee: 5);
            e.MissChance = 0.3f;
            e.MeleeIgnoresBlind = true;
            e.AltActions.Add(new AltAction { Kind = IntentKind.Buff, IsFree = true });
            Intent intent = Only(BoardWith(3, (Lane.Ground, 0, e)), e);
            Assert.Equal(IntentKind.Melee, intent.Main.Kind);
            Assert.Equal(0f, intent.MissChance);
        }

        [Fact]
        public void MoveAndShoot_ShootsAfterMoving_UnlessItReachesTheFront()
        {
            EnemyState front = Walker();
            EnemyState walker = Walker(ranged: 3);
            walker.MoveAndShoot = true;
            Intent intent = Only(BoardWith(5, (Lane.Ground, 0, front), (Lane.Ground, 3, walker)), walker);
            Assert.Equal(IntentKind.Move, intent.Main.Kind);
            Assert.Equal(IntentKind.Ranged, intent.Extras.Single().Kind);

            EnemyState lone = Walker(ranged: 3);
            lone.MoveAndShoot = true;
            Intent toFront = Only(BoardWith(5, (Lane.Ground, 1, lone)), lone);
            Assert.Equal(IntentKind.Move, toFront.Main.Kind);
            Assert.Empty(toFront.Extras);
        }

        [Fact]
        public void MoveAndShoot_ShootsWhenBlockedOrThorned()
        {
            EnemyState a = Walker();
            EnemyState b = Walker();
            EnemyState walker = Walker(ranged: 3);
            walker.MoveAndShoot = true;
            walker.MaxMovement = 2;
            Intent blocked = Only(BoardWith(3, (Lane.Ground, 0, a), (Lane.Ground, 1, b), (Lane.Ground, 2, walker)), walker);
            Assert.Equal(IntentKind.Ranged, blocked.Main.Kind);

            EnemyState thorned = Walker(ranged: 3);
            thorned.MoveAndShoot = true;
            thorned.Thorned = true;
            Intent t = Only(BoardWith(5, (Lane.Ground, 0, a), (Lane.Ground, 3, thorned)), thorned);
            Assert.Equal(IntentKind.Ranged, t.Main.Kind);
            Assert.Contains(t.Extras, p => p.Kind == IntentKind.Stunned);
        }

        [Fact]
        public void Lanes_ResolveSlotBySlot_GroundThenFlyingThenStationary()
        {
            // A flier in slot 1 acts before the ground walker in slot 2, and lanes don't block each other.
            EnemyState ground = Walker();
            EnemyState flier = Walker();
            Board board = BoardWith(4, (Lane.Ground, 2, ground), (Lane.Flying, 1, flier));
            var intents = TurnSimulator.Predict(board);
            Assert.Equal(IntentKind.Move, intents[ground.Id].Main.Kind);
            Assert.Equal(IntentKind.Move, intents[flier.Id].Main.Kind);
        }

        [Fact]
        public void SameEnemyInTwoSlots_IsPredictedOnce()
        {
            EnemyState big = Walker();
            Board board = BoardWith(3, (Lane.Ground, 0, big), (Lane.Ground, 1, big));
            var intents = TurnSimulator.Predict(board);
            Assert.Single(intents);
            Assert.Equal(IntentKind.Melee, intents[big.Id].Main.Kind);
        }

        [Fact]
        public void Countdown_ActsWhenTurnsSinceReachesInterval()
        {
            Assert.True(new Countdown { Interval = 1, TurnsSince = 1 }.ActsNextCheck);
            Assert.False(new Countdown { Interval = 2, TurnsSince = 1 }.ActsNextCheck);
            Assert.True(new Countdown { Interval = 0, TurnsSince = 0 }.ActsNextCheck);
        }
    }
}
