using PeglinEnemyIntents.Core;
using Xunit;

namespace PeglinEnemyIntents.Tests
{
    public class IntentTextTests
    {
        private static string Name(int type) => type == 4 ? "Confusion" : type == 3 ? "Blind" : null;

        [Theory]
        [InlineData(0f, 0)]
        [InlineData(-3f, 0)]
        [InlineData(float.NaN, 0)]
        [InlineData(2.5f, 3)]
        [InlineData(7.4f, 7)]
        [InlineData(float.PositiveInfinity, int.MaxValue)]
        public void Whole_RoundsAndClamps(float value, int expected)
        {
            Assert.Equal(expected, IntentText.Whole(value));
        }

        [Theory]
        [InlineData(1f, 1, 1)]
        [InlineData(9f, 1, 1)]
        [InlineData(10f, 1, 2)]
        [InlineData(19f, 1, 2)]
        [InlineData(20f, 1, 3)]
        [InlineData(29f, 1, 3)]
        [InlineData(30f, 1, 4)]
        [InlineData(5f, 2, 2)]
        [InlineData(5f, 6, 4)]
        [InlineData(0f, 0, 1)]
        public void AttackTier_UsesTotalDamage(float perHit, int hits, int tier)
        {
            Assert.Equal(tier, IntentText.AttackTier(perHit, hits));
        }

        [Fact]
        public void IconKeys()
        {
            Assert.Equal("melee1", IntentText.IconKey(new IntentPart { Kind = IntentKind.Melee, Amount = 7 }));
            Assert.Equal("melee4", IntentText.IconKey(new IntentPart { Kind = IntentKind.Melee, Amount = 31 }));
            Assert.Equal("ranged", IntentText.IconKey(new IntentPart { Kind = IntentKind.Ranged, Amount = 99 }));
            var debuff = new IntentPart { Kind = IntentKind.Debuff };
            Assert.Equal("debuff", IntentText.IconKey(debuff));
            debuff.Statuses.Add(new StatusApplication(4, 2));
            Assert.Equal("status:4", IntentText.IconKey(debuff));
            Assert.Equal("", IntentText.IconKey(new IntentPart { Kind = IntentKind.None }));
            Assert.Equal("", IntentText.IconKey(null));
        }

        [Fact]
        public void Numbers()
        {
            Assert.Equal("7", IntentText.Number(new IntentPart { Kind = IntentKind.Melee, Amount = 7 }).Main);
            IntentNumber multi = IntentText.Number(new IntentPart { Kind = IntentKind.Ranged, Amount = 3, Hits = 2 });
            Assert.Equal("3", multi.Main);
            Assert.Equal("×2", multi.Suffix);

            IntentNumber charge = IntentText.Number(new IntentPart { Kind = IntentKind.Charging, Amount = 18, Turns = 2, ChargedKind = IntentKind.Melee });
            Assert.Equal("18", charge.Main);
            Assert.Equal(" in 2", charge.Suffix);

            IntentNumber bare = IntentText.Number(new IntentPart { Kind = IntentKind.Charging, Turns = 3, ChargedKind = IntentKind.None });
            Assert.Equal("", bare.Main);
            Assert.Equal("in 3", bare.Suffix);

            Assert.Equal("+1", IntentText.Number(new IntentPart { Kind = IntentKind.Buff, Amount = 1 }).Main);
            Assert.True(IntentText.Number(new IntentPart { Kind = IntentKind.Buff }).IsEmpty);
            Assert.True(IntentText.Number(new IntentPart { Kind = IntentKind.Move, Amount = 2 }).IsEmpty);
            Assert.True(IntentText.Number(null).IsEmpty);
        }

        [Fact]
        public void DebuffNumber_ShowsIntensityOnlyForOneStatusAboveOne()
        {
            var part = new IntentPart { Kind = IntentKind.Debuff };
            part.Statuses.Add(new StatusApplication(4, 1));
            Assert.True(IntentText.Number(part).IsEmpty);
            part.Statuses[0] = new StatusApplication(4, 2);
            Assert.Equal("2", IntentText.Number(part).Main);
            part.Statuses.Add(new StatusApplication(3, 2));
            Assert.True(IntentText.Number(part).IsEmpty);
        }

        [Fact]
        public void Describe_Attacks()
        {
            Assert.Equal("Attacks for 7 damage.", IntentText.Describe(new Intent(new IntentPart { Kind = IntentKind.Melee, Amount = 7 }), Name));
            Assert.Equal("Shoots twice for 3 damage each (6 total).",
                IntentText.Describe(new Intent(new IntentPart { Kind = IntentKind.Ranged, Amount = 3, Hits = 2 }), Name));
            Assert.Equal("Shoots 3 times for 4 damage each (12 total).",
                IntentText.Describe(new Intent(new IntentPart { Kind = IntentKind.Ranged, Amount = 4, Hits = 3 }), Name));
        }

        [Fact]
        public void Describe_Notes()
        {
            var intent = new Intent(new IntentPart { Kind = IntentKind.Melee, Amount = 31 }) { MissChance = 0.004f, Unblockable = true };
            Assert.Equal("Attacks for 31 damage.\nBlind: 1% chance to miss.\nIgnores Ballwark.", IntentText.Describe(intent, Name));

            intent.DamagesMaxHp = true;
            Assert.EndsWith("Takes it from your max HP.", IntentText.Describe(intent, Name));

            var buff = new Intent(new IntentPart { Kind = IntentKind.Buff, Amount = 1 }) { MissChance = 0.5f };
            Assert.Equal("Gives all enemies +1 Strength.", IntentText.Describe(buff, Name));
        }

        [Fact]
        public void Describe_Charging()
        {
            Assert.Equal("Charging up. Then attacks for 18 damage in 3 turns.",
                IntentText.DescribePart(new IntentPart { Kind = IntentKind.Charging, Amount = 18, Turns = 3, ChargedKind = IntentKind.Melee }, Name));
            Assert.Equal("Charging up. Then shoots 2 times for 5 damage each in 2 turns.",
                IntentText.DescribePart(new IntentPart { Kind = IntentKind.Charging, Amount = 5, Hits = 2, Turns = 2, ChargedKind = IntentKind.Ranged }, Name));
            Assert.Equal("Charging up. Acts in 2 turns.",
                IntentText.DescribePart(new IntentPart { Kind = IntentKind.Charging, Turns = 2, ChargedKind = IntentKind.None }, Name));
        }

        [Fact]
        public void Describe_Debuffs_UseStatusNames_WithFallback()
        {
            var part = new IntentPart { Kind = IntentKind.Debuff };
            part.Statuses.Add(new StatusApplication(4, 2));
            part.Statuses.Add(new StatusApplication(3, 1));
            part.Statuses.Add(new StatusApplication(99, 1));
            Assert.Equal("Gives you 2 Confusion, 1 Blind and another debuff.", IntentText.DescribePart(part, Name));
            Assert.Equal("Debuffs you.", IntentText.DescribePart(new IntentPart { Kind = IntentKind.Debuff }, Name));
            part.Statuses.Add(new StatusApplication(98, 1));
            Assert.Equal("Gives you 2 Confusion, 1 Blind and other debuffs.", IntentText.DescribePart(part, Name));
            Assert.Equal("Debuffs you.", IntentText.DescribePart(part, _ => throw new System.Exception()));
        }

        [Fact]
        public void Describe_LabelReplacesTheDefault_ExceptForAttacks()
        {
            Assert.Equal("Adds fire.", IntentText.DescribePart(new IntentPart { Kind = IntentKind.Special, Label = "Adds fire." }, Name));
            Assert.Equal("Attacks for 2 damage.", IntentText.DescribePart(new IntentPart { Kind = IntentKind.Melee, Amount = 2, Label = "x" }, Name));
        }

        [Fact]
        public void Describe_DropsDuplicateLines_AndNull()
        {
            var intent = new Intent(new IntentPart { Kind = IntentKind.Summon });
            intent.Extras.Add(new IntentPart { Kind = IntentKind.Summon });
            Assert.Equal("Summons more enemies.", IntentText.Describe(intent, Name));
            Assert.Equal("", IntentText.Describe(null, Name));
            Assert.Equal("", IntentText.Describe(Intent.Of(IntentKind.None), Name));
        }

        [Fact]
        public void Describe_Moves()
        {
            Assert.Equal("Moves forward.", IntentText.DescribePart(new IntentPart { Kind = IntentKind.Move, Amount = 1 }, Name));
            Assert.Equal("Moves forward 2 spaces.", IntentText.DescribePart(new IntentPart { Kind = IntentKind.Move, Amount = 2 }, Name));
        }

        [Fact]
        public void JoinAnd()
        {
            Assert.Equal("", IntentText.JoinAnd(new string[0]));
            Assert.Equal("", IntentText.JoinAnd(null));
            Assert.Equal("a", IntentText.JoinAnd(new[] { "a" }));
            Assert.Equal("a and b", IntentText.JoinAnd(new[] { "a", "b" }));
            Assert.Equal("a, b and c", IntentText.JoinAnd(new[] { "a", "b", "c" }));
        }

        [Fact]
        public void Describe_Lethal_ReplacesTheDamageLines()
        {
            var intent = new Intent(new IntentPart { Kind = IntentKind.Melee, Amount = 2000 }) { Unblockable = true, Lethal = true, MissChance = 0.5f };
            Assert.Equal("Swallows you whole: you die, whatever your HP and Ballwark.", IntentText.Describe(intent, Name));
        }

        [Fact]
        public void HugeDamage_DoesNotOverflow()
        {
            Assert.Equal(int.MaxValue, IntentText.Whole(1e30f));
            Assert.Equal(4, IntentText.AttackTier(1e30f, 1000));
            var part = new IntentPart { Kind = IntentKind.Ranged, Amount = 1e30f, Hits = 3 };
            Assert.Contains("total", IntentText.DescribePart(part, Name));
        }

        [Fact]
        public void Describe_UnknownStatus_FallsBack()
        {
            var part = new IntentPart { Kind = IntentKind.Debuff };
            part.Statuses.Add(new StatusApplication(999, 2));
            Assert.Equal("Debuffs you.", IntentText.DescribePart(part, Name));
            Assert.Equal("Debuffs you.", IntentText.DescribePart(part, _ => throw new System.Exception()));
        }
    }
}
