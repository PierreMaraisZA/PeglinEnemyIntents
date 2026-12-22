using System.Linq;
using PeglinEnemyIntents.Core;
using Xunit;

namespace PeglinEnemyIntents.Tests
{
    public class IntentSpecTests
    {
        private static int? Status(string name) => name == "Blind" ? 3 : name == "Confusion" ? 4 : (int?)null;

        private static Intent Parse(string spec)
        {
            Intent intent = IntentSpec.Parse(spec, Status, out string error);
            Assert.True(intent != null, error);
            return intent;
        }

        private static string Error(string spec)
        {
            Assert.Null(IntentSpec.Parse(spec, Status, out string error));
            Assert.False(string.IsNullOrEmpty(error));
            return error;
        }

        [Fact]
        public void Attacks()
        {
            Intent melee = Parse("melee 12");
            Assert.Equal(IntentKind.Melee, melee.Main.Kind);
            Assert.Equal(12f, melee.Main.Amount);
            Intent ranged = Parse("RANGED 3x2");
            Assert.Equal(IntentKind.Ranged, ranged.Main.Kind);
            Assert.Equal(2, ranged.Main.Hits);
            Assert.Equal(1.5f, Parse("melee 1.5").Main.Amount);
        }

        [Fact]
        public void Charging()
        {
            IntentPart a = Parse("charging 18 3").Main;
            Assert.Equal(18f, a.Amount);
            Assert.Equal(3, a.Turns);
            Assert.Equal(IntentKind.Melee, a.ChargedKind);
            IntentPart b = Parse("charging 4x2 2 ranged").Main;
            Assert.Equal(IntentKind.Ranged, b.ChargedKind);
            Assert.Equal(2, b.Hits);
            IntentPart c = Parse("charging 2").Main;
            Assert.Equal(IntentKind.None, c.ChargedKind);
            Assert.Equal(2, c.Turns);
        }

        [Fact]
        public void OtherKinds_AndDefaults()
        {
            Assert.Equal(1f, Parse("move").Main.Amount);
            Assert.Equal(2f, Parse("move 2").Main.Amount);
            Assert.Equal(1f, Parse("buff 1").Main.Amount);
            Assert.Equal(0f, Parse("heal").Main.Amount);
            foreach (string kind in new[] { "summon", "special", "stunned", "unknown", "none" })
            {
                Assert.Equal(kind, Parse(kind).Main.Kind.ToString().ToLowerInvariant());
            }
        }

        [Fact]
        public void Debuffs_ByNameOrNumber()
        {
            IntentPart part = Parse("debuff Blind:2 Confusion 32:3").Main;
            Assert.Equal(new[] { 3, 4, 32 }, part.Statuses.Select(s => s.Type));
            Assert.Equal(new[] { 2, 1, 3 }, part.Statuses.Select(s => s.Intensity));
            Assert.Empty(Parse("debuff").Main.Statuses);
        }

        [Fact]
        public void Parts_AndLabels()
        {
            Intent intent = Parse("melee 5 + buff 1 | Rallies the pack. + special|Adds fire.");
            Assert.Equal(IntentKind.Melee, intent.Main.Kind);
            Assert.Equal("Rallies the pack.", intent.Extras[0].Label);
            Assert.Equal("Adds fire.", intent.Extras[1].Label);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("fly 3")]
        [InlineData("melee")]
        [InlineData("melee 3 4")]
        [InlineData("melee -1")]
        [InlineData("melee NaN")]
        [InlineData("ranged 3x0")]
        [InlineData("ranged 1x1000")]
        [InlineData("ranged 3xa")]
        [InlineData("charging 0")]
        [InlineData("charging 5 0")]
        [InlineData("charging a b")]
        [InlineData("charging 1 2 3")]
        [InlineData("move a")]
        [InlineData("buff 1 2")]
        [InlineData("debuff Sleepy")]
        [InlineData("debuff Blind:x")]
        [InlineData("debuff Blind:-1")]
        [InlineData("stunned 2")]
        [InlineData("melee 5 + ")]
        public void Invalid_ReturnsNullWithAReason(string spec)
        {
            Error(spec);
        }

        [Fact]
        public void ThrowingStatusResolver_IsAnUnknownStatus()
        {
            Assert.Null(IntentSpec.Parse("debuff Blind", _ => throw new System.Exception(), out string error));
            Assert.Contains("Blind", error);
        }

        [Theory]
        [InlineData("melee 12")]
        [InlineData("ranged 3x2")]
        [InlineData("charging 18 3")]
        [InlineData("charging 4x2 2 ranged")]
        [InlineData("charging 2")]
        [InlineData("move 2")]
        [InlineData("buff 1")]
        [InlineData("heal 30")]
        [InlineData("debuff 3:2 4:1")]
        [InlineData("summon")]
        [InlineData("stunned + special")]
        [InlineData("melee 5 + buff 1 + debuff 3:1")]
        [InlineData("melee 1.5")]
        [InlineData("special|Rings the bell.")]
        [InlineData("melee 5 + buff 1|Shouts.")]
        public void Format_RoundTrips(string spec)
        {
            Assert.Equal(spec, IntentSpec.Format(Parse(spec)));
        }

        [Fact]
        public void Label_WithPlus_IsReadAsAnotherPart_AndNotWrittenBack()
        {
            // " + " always separates parts, so "buffs" here is read as an unknown kind.
            Assert.Null(IntentSpec.Parse("special|Hits + buffs", Status, out string error));
            Assert.Contains("buffs", error);

            var intent = new Intent(new IntentPart { Kind = IntentKind.Special, Label = "Hits + buffs" });
            Assert.Equal("special", IntentSpec.Format(intent));
        }

        [Fact]
        public void Format_NamesStatuses_WhenANameIsSafe()
        {
            Intent intent = Parse("debuff 3:2 4:1");
            Assert.Equal("debuff Blind:2 4:1", IntentSpec.Format(intent, t => t == 3 ? "Blind" : t == 4 ? "Two words" : null));
            Assert.Equal("debuff 3:2 4:1", IntentSpec.Format(intent, _ => throw new System.Exception()));
            Assert.Equal("none", IntentSpec.Format(null));
        }
    }
}
