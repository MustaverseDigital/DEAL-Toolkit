using System;
using NUnit.Framework;
using Mustaverse.DEAL.Combatant;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// A5 verification: the damage hook (IncomingDamage + IDamageModifier + DamagePipeline) —
    /// the open combat seam. Pure logic, no scene required.
    /// </summary>
    public class DamagePipelineTests
    {
        // --- minimal ICombatant test double ---
        private sealed class FakeCombatant : ICombatant
        {
            public string RuntimeId { get; } = "fake";
            public int CurrentHP { get; private set; }
            public int MaxHP { get; }
            public bool IsDead => CurrentHP <= 0;
            public int LastDamageTaken { get; private set; } = -1;
            public int TakeDamageCallCount { get; private set; }

            public event Action<int, int> OnHPChanged;
            public event Action OnDeath;

            public FakeCombatant(int hp) { MaxHP = hp; CurrentHP = hp; }

            public void TakeDamage(int amount)
            {
                TakeDamageCallCount++;
                LastDamageTaken = amount;
                if (amount <= 0 || IsDead) return;
                CurrentHP = Math.Max(0, CurrentHP - amount);
                OnHPChanged?.Invoke(CurrentHP, MaxHP);
                if (CurrentHP <= 0) OnDeath?.Invoke();
            }

            public void Heal(int amount) { }
        }

        // adds a constant to the amount
        private sealed class AddModifier : IDamageModifier
        {
            private readonly int _delta;
            public int Order { get; }
            public AddModifier(int delta, int order) { _delta = delta; Order = order; }
            public IncomingDamage Modify(IncomingDamage d) => d.WithAmount(d.Amount + _delta);
        }

        // multiplies the amount
        private sealed class MultiplyModifier : IDamageModifier
        {
            private readonly int _factor;
            public int Order { get; }
            public MultiplyModifier(int factor, int order) { _factor = factor; Order = order; }
            public IncomingDamage Modify(IncomingDamage d) => d.WithAmount(d.Amount * _factor);
        }

        [Test]
        public void IncomingDamage_ClampsNegativeToZero_AndRecordsRaw()
        {
            var dmg = new IncomingDamage(null, -5);
            Assert.AreEqual(0, dmg.Amount);
            Assert.AreEqual(0, dmg.RawAmount);

            var d2 = new IncomingDamage(null, 40);
            Assert.AreEqual(40, d2.RawAmount);
            var d3 = d2.WithAmount(10);
            Assert.AreEqual(10, d3.Amount);
            Assert.AreEqual(40, d3.RawAmount, "WithAmount preserves RawAmount");
            Assert.AreEqual(0, d2.WithAmount(-3).Amount, "WithAmount clamps to 0");
        }

        [Test]
        public void EmptyPipeline_Resolve_ReturnsUnchanged()
        {
            var p = new DamagePipeline();
            var resolved = p.Resolve(new IncomingDamage(null, 25));
            Assert.AreEqual(25, resolved.Amount);
            Assert.AreEqual(0, p.Count);
        }

        [Test]
        public void Resolve_AppliesSingleModifier()
        {
            var p = new DamagePipeline();
            p.Register(new MultiplyModifier(2, 0));
            Assert.AreEqual(60, p.Resolve(new IncomingDamage(null, 30)).Amount);
        }

        [Test]
        public void Resolve_RunsModifiersInAscendingOrder()
        {
            // (10 + 5) * 2 = 30  if Add(order 0) runs before Multiply(order 1)
            var p = new DamagePipeline();
            p.Register(new MultiplyModifier(2, 1));
            p.Register(new AddModifier(5, 0));
            Assert.AreEqual(30, p.Resolve(new IncomingDamage(null, 10)).Amount);
        }

        [Test]
        public void Resolve_OrderIndependentOfRegistrationSequence()
        {
            // Register multiply first, but Add has lower Order -> Add still runs first: (10+5)*2 = 30
            var p1 = new DamagePipeline();
            p1.Register(new AddModifier(5, 0));
            p1.Register(new MultiplyModifier(2, 1));

            var p2 = new DamagePipeline();
            p2.Register(new MultiplyModifier(2, 1));
            p2.Register(new AddModifier(5, 0));

            Assert.AreEqual(p1.Resolve(new IncomingDamage(null, 10)).Amount,
                            p2.Resolve(new IncomingDamage(null, 10)).Amount);
        }

        [Test]
        public void Resolve_EqualOrder_PreservesRegistrationOrder()
        {
            // Both order 0: Add(1) then Multiply(10) => (5+1)*10 = 60 ; reversed => 5*10+1 = 51
            var p = new DamagePipeline();
            p.Register(new AddModifier(1, 0));
            p.Register(new MultiplyModifier(10, 0));
            Assert.AreEqual(60, p.Resolve(new IncomingDamage(null, 5)).Amount);
        }

        [Test]
        public void Apply_CallsTakeDamageWithFinalAmount_AndReturnsIt()
        {
            var target = new FakeCombatant(100);
            var p = new DamagePipeline();
            p.Register(new MultiplyModifier(3, 0)); // 10 -> 30
            int dealt = p.Apply(new IncomingDamage(target, 10));
            Assert.AreEqual(30, dealt);
            Assert.AreEqual(30, target.LastDamageTaken);
            Assert.AreEqual(70, target.CurrentHP);
        }

        [Test]
        public void Apply_NullTarget_DoesNotThrow()
        {
            var p = new DamagePipeline();
            Assert.DoesNotThrow(() => p.Apply(new IncomingDamage(null, 10)));
        }

        [Test]
        public void Register_RejectsNull()
        {
            var p = new DamagePipeline();
            Assert.Throws<ArgumentNullException>(() => p.Register(null));
        }

        [Test]
        public void Unregister_And_Clear()
        {
            var p = new DamagePipeline();
            var m = new AddModifier(5, 0);
            p.Register(m);
            Assert.AreEqual(1, p.Count);
            Assert.IsTrue(p.Unregister(m));
            Assert.IsFalse(p.Unregister(m));
            Assert.AreEqual(0, p.Count);

            p.Register(new AddModifier(1, 0));
            p.Register(new AddModifier(2, 0));
            p.Clear();
            Assert.AreEqual(0, p.Count);
        }

        // Proves the seam expresses a combat game's real mitigation use case without engine changes:
        // mitigated = raw * (100 - reductionPct) / 100, floored at minDamage.
        private sealed class PercentReductionModifier : IDamageModifier
        {
            private readonly int _reductionPct;
            private readonly int _minDamage;
            public int Order { get; }
            public PercentReductionModifier(int reductionPct, int minDamage, int order)
            {
                _reductionPct = reductionPct; _minDamage = minDamage; Order = order;
            }
            public IncomingDamage Modify(IncomingDamage d)
            {
                if (d.Amount <= 0) return d.WithAmount(0);
                int mitigated = (d.Amount * (100 - _reductionPct)) / 100;
                return d.WithAmount(Math.Max(mitigated, _minDamage));
            }
        }

        [Test]
        public void Seam_ExpressesPercentMitigation_LikePercentArmor()
        {
            var target = new FakeCombatant(1000);
            var p = new DamagePipeline();
            p.Register(new PercentReductionModifier(45, 1, 0)); // 45% reduction, floor 1

            int dealt = p.Apply(new IncomingDamage(target, 200)); // 200 * 0.55 = 110
            Assert.AreEqual(110, dealt);
            Assert.AreEqual(890, target.CurrentHP);
        }

        [Test]
        public void Seam_PercentMitigation_RespectsMinDamageFloor()
        {
            var p = new DamagePipeline();
            p.Register(new PercentReductionModifier(100, 1, 0)); // 100% reduction but floor 1
            Assert.AreEqual(1, p.Resolve(new IncomingDamage(null, 50)).Amount);
        }
    }
}
