using HowToHunt.Core;
using HowToHunt.Hunting;
using NUnit.Framework;

namespace HowToHunt.Tests
{
    /// <summary>The Mountains' cold (owner, 2026-11-30): an area that freezes you, and the down jacket that keeps it out.</summary>
    public sealed class ColdTests
    {
        [SetUp]
        public void Fresh() => ContentRegistry.Reset();

        [Test]
        public void DownJacket_IsOnSale_AndKeepsTheColdOut()
        {
            UpgradeDefinition jacket = ContentRegistry.Get<UpgradeDefinition>("upgrade.down_jacket");
            Assert.IsNotNull(jacket, "the down jacket is content");
            Assert.AreEqual(UpgradeEffect.ColdProtection, jacket.Effect);
            Assert.IsFalse(jacket.Unlisted, "every outfitter sells it");
            Assert.IsFalse(jacket.SoldByGunsmith);
            Assert.Greater(jacket.CostCoins, 0);
        }
    }
}
