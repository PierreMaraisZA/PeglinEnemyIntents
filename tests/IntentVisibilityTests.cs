using PeglinEnemyIntents.Core;
using Xunit;

namespace PeglinEnemyIntents.Tests
{
    public class IntentVisibilityTests
    {
        [Theory]
        [InlineData("AWAITING_SHOT", true)]
        [InlineData("AWAITING_SHOT_COMPLETION", true)]
        [InlineData("THROW_BOMBS", true)]
        [InlineData("SPAWNING", true)]
        [InlineData("RELOAD_CORE", true)]
        [InlineData("ATTACKING", false)]
        [InlineData("AWAITING_ENEMY_MOVEMENT", false)]
        [InlineData("AWAITING_STATUS_EFFECT_ANIMATIONS", false)]
        [InlineData("AWAITING_ENEMY_CLEANUP", false)]
        [InlineData("AWAITING_POST_BATTLE_CONTROLLER", false)]
        [InlineData("NAVIGATION", false)]
        [InlineData("NAVIGATION_COMPLETE", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void StateShowsIntents(string state, bool shows)
        {
            Assert.Equal(shows, IntentVisibility.StateShowsIntents(state));
        }

        [Fact]
        public void Show_NeedsEveryCondition()
        {
            Assert.True(IntentVisibility.Show(true, true, "AWAITING_SHOT", false, true));
            Assert.False(IntentVisibility.Show(false, true, "AWAITING_SHOT", false, true));
            Assert.False(IntentVisibility.Show(true, false, "AWAITING_SHOT", false, true));
            Assert.False(IntentVisibility.Show(true, true, "AWAITING_SHOT", true, true));
            Assert.False(IntentVisibility.Show(true, true, "AWAITING_SHOT", false, false));
            Assert.False(IntentVisibility.Show(true, true, "ATTACKING", false, true));
            Assert.False(IntentVisibility.Show(true, true, "AWAITING_SHOT", false, true, menuOpen: true));
            Assert.True(IntentVisibility.Show(true, true, "AWAITING_SHOT", false, true, menuOpen: false));
        }
    }
}
