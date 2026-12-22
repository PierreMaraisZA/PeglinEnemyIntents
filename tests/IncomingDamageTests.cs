using PeglinEnemyIntents.Core;
using Xunit;

namespace PeglinEnemyIntents.Tests
{
    public class IncomingDamageTests
    {
        private static Intent Hit(IntentKind kind, float damage, int hits = 1) => new Intent(new IntentPart { Kind = kind, Amount = damage, Hits = hits });

        [Fact]
        public void Nothing_IsZero()
        {
            Assert.False(IncomingDamage.Sum(null, 10).Any);
            Assert.False(IncomingDamage.Sum(new Intent[0], 10).Any);
            Assert.False(IncomingDamage.Sum(new[] { Intent.Of(IntentKind.Move), null }, 0).Any);
        }

        [Fact]
        public void AddsHits_AndBallwarkSoaksThemInOrder()
        {
            IncomingSummary s = IncomingDamage.Sum(new[] { Hit(IntentKind.Melee, 7), Hit(IntentKind.Ranged, 3, 2), Hit(IntentKind.Melee, 31) }, 10);
            Assert.Equal(44, s.Total);
            Assert.Equal(10, s.Blocked);
            Assert.Equal(34, s.HpLoss);
            Assert.Equal(3, s.Attackers);
        }

        [Fact]
        public void BallwarkBiggerThanDamage_BlocksAll()
        {
            IncomingSummary s = IncomingDamage.Sum(new[] { Hit(IntentKind.Melee, 4) }, 50);
            Assert.Equal(4, s.Blocked);
            Assert.Equal(0, s.HpLoss);
        }

        [Fact]
        public void Unblockable_AndMaxHp_SkipBallwark()
        {
            Intent unblockable = Hit(IntentKind.Melee, 5);
            unblockable.Unblockable = true;
            Intent maxHp = Hit(IntentKind.Ranged, 6);
            maxHp.DamagesMaxHp = true;
            IncomingSummary s = IncomingDamage.Sum(new[] { unblockable, maxHp }, 100);
            Assert.Equal(11, s.Total);
            Assert.Equal(0, s.Blocked);
            Assert.Equal(5, s.HpLoss);
            Assert.Equal(6, s.MaxHpLoss);
        }

        [Fact]
        public void ChargingAndExtras()
        {
            var charging = new Intent(new IntentPart { Kind = IntentKind.Charging, Amount = 18, Turns = 2, ChargedKind = IntentKind.Melee });
            var walkAndShoot = new Intent(new IntentPart { Kind = IntentKind.Move, Amount = 1 });
            walkAndShoot.Extras.Add(new IntentPart { Kind = IntentKind.Ranged, Amount = 2 });
            IncomingSummary s = IncomingDamage.Sum(new[] { charging, walkAndShoot }, 0);
            Assert.Equal(2, s.Total);
            Assert.Equal(1, s.Attackers);
        }

        [Fact]
        public void Blind_MarksMayMiss_AndNegativeBallwarkIsZero()
        {
            Intent blind = Hit(IntentKind.Melee, 5);
            blind.MissChance = 0.1f;
            IncomingSummary s = IncomingDamage.Sum(new[] { blind }, -4);
            Assert.True(s.MayMiss);
            Assert.Equal(0, s.Blocked);
            Assert.Equal(5, s.HpLoss);
        }

        [Fact]
        public void Describe()
        {
            Assert.Equal("No attacks this turn.", IncomingDamage.Describe(new IncomingSummary()));
            IncomingSummary s = IncomingDamage.Sum(new[] { Hit(IntentKind.Melee, 23) }, 10);
            Assert.Equal("23 damage this turn.\nBallwark blocks 10, so you lose 13 HP.\nDodges and damage relics aren't counted.", IncomingDamage.Describe(s));
            s = IncomingDamage.Sum(new[] { Hit(IntentKind.Melee, 5) }, 0);
            Assert.StartsWith("5 damage this turn.\nYou lose 5 HP.", IncomingDamage.Describe(s));
        }

        [Fact]
        public void ChargedAttack_CountsOnlyWhenItLandsThisTurn()
        {
            Intent now = new Intent(new IntentPart { Kind = IntentKind.Charging, ChargedKind = IntentKind.Ranged, Amount = 6, Hits = 2, Turns = 1 });
            Intent later = new Intent(new IntentPart { Kind = IntentKind.Charging, ChargedKind = IntentKind.Melee, Amount = 50, Turns = 2 });
            Intent noDamage = new Intent(new IntentPart { Kind = IntentKind.Charging, ChargedKind = IntentKind.None, Amount = 9, Turns = 1 });
            IncomingSummary s = IncomingDamage.Sum(new[] { now, later, noDamage }, 0);
            Assert.Equal(12, s.Total);
            Assert.Equal(1, s.Attackers);
        }

        [Fact]
        public void LethalAttack_IsCalledOut()
        {
            Intent bite = Hit(IntentKind.Melee, TurnSimulator.DemonWallBite);
            bite.Unblockable = true;
            bite.Lethal = true;
            IncomingSummary s = IncomingDamage.Sum(new[] { bite }, 30);
            Assert.True(s.Lethal);
            Assert.Equal(0, s.Blocked);
            Assert.Contains("kills you outright", IncomingDamage.Describe(s));
            Assert.False(IncomingDamage.Sum(new[] { Hit(IntentKind.Melee, 5) }, 0).Lethal);
        }
    }
}
