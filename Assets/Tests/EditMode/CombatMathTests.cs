using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;

namespace FourPillars.Tests
{
    /// <summary>Formulas, against made-up numbers so a balance change does not break them.</summary>
    public sealed class CombatMathTests
    {
        private const string Json = @"{""formato"":1,""version"":1,
            ""general"":[
                {""clave"":""enfriamiento_global"",""valor"":1.5},{""clave"":""enfriamiento_global_minimo"",""valor"":1},
                {""clave"":""multiplicador_critico"",""valor"":150},{""clave"":""reduccion_maxima_armadura"",""valor"":60},
                {""clave"":""velocidad_minima"",""valor"":30},
                {""clave"":""control_segunda_vez"",""valor"":50},{""clave"":""control_tercera_vez"",""valor"":25},{""clave"":""control_reinicio"",""valor"":18},
                {""clave"":""arena_menos_curacion_inicio"",""valor"":100},{""clave"":""arena_menos_curacion"",""valor"":6},
                {""clave"":""arena_menos_curacion_inicio_1v1"",""valor"":45},{""clave"":""arena_menos_curacion_1v1"",""valor"":20}],
            ""clases"":[],""talentos"":[],
            ""habilidades"":[
                {""clave"":""mixed"",""clase"":""test"",""valores"":[{""clave"":""dano"",""valor"":100},{""clave"":""dano_poder"",""valor"":1.5}]},
                {""clave"":""none"",""clase"":""test"",""valores"":[]}]}";

        private Balance balance;
        private CombatMath math;

        [SetUp]
        public void SetUp()
        {
            balance = GameBalance.Parse(Json);
            math = new CombatMath(balance);
        }

        private static void AreClose(float actual, float expected) => Assert.That(actual, Is.EqualTo(expected).Within(0.001f));

        [Test]
        public void FlatAndPowerAmountsAdd() =>
            AreClose(CombatMath.BaseAmount(balance.Ability("test", "mixed"), BalanceKeys.Damage, 280f), 520f);

        [Test]
        public void AbilityWithoutDamageIsAnError() =>
            Assert.Throws<System.InvalidOperationException>(() => CombatMath.BaseAmount(balance.Ability("test", "none"), BalanceKeys.Damage, 280f));

        [Test]
        public void DamageMultipliesEveryStep()
        {
            var hit = new DamageModifiers { Bonus = 0.2f, ConditionalTalentBonus = 0.1f, Mitigation = 0.25f, Reduction = 0.3f, Critical = true };
            AreClose(math.Damage(1000f, hit), 1000f * 1.3f * 1.5f * 0.75f * 0.7f);
        }

        [Test]
        public void DamageLimitsHold()
        {
            AreClose(math.Damage(1000f, new DamageModifiers { Mitigation = 0.9f }), 400f);
            AreClose(math.Damage(1000f, new DamageModifiers { Reduction = 0.95f }), 250f);
            AreClose(math.Damage(1000f, new DamageModifiers { ConditionalTalentBonus = 0.5f }), 1300f);
            AreClose(math.Damage(1000f, new DamageModifiers { Bonus = 0.5f }), 1500f);
        }

        [Test]
        public void IgnoringArmorRemovesMitigation()
        {
            AreClose(math.Damage(1000f, new DamageModifiers { Mitigation = 0.2f, MitigationIgnored = 1f }), 1000f);
            AreClose(math.Damage(1000f, new DamageModifiers { Mitigation = 0.2f, MitigationIgnored = 0.5f }), 900f);
        }

        [Test]
        public void HealingLosesTideAndWound() =>
            AreClose(math.Healing(1000f, 0.1f, true, 0.2f, 0.5f), 1000f * 1.1f * 1.5f * 0.8f * 0.5f);

        [Test]
        public void HasteShortensCastsAndGlobalCooldownStopsAtItsMinimum()
        {
            AreClose(CombatMath.WithHaste(2.2f, 0.1f), 2f);
            AreClose(math.GlobalCooldown(0.25f), 1.2f);
            AreClose(math.GlobalCooldown(1f), 1f);
        }

        [Test]
        public void SlowsStopAtTheMinimumSpeed()
        {
            AreClose(math.MoveSpeed(7f, 0.4f), 4.2f);
            AreClose(math.MoveSpeed(7f, 0.9f), 2.1f);
        }

        [Test]
        public void TideGrowsInStepsAndUsesTheModeNumbers()
        {
            AreClose(math.Tide("1v1", 45f), 0f);
            AreClose(math.Tide("1v1", 47f), 0f);
            AreClose(math.Tide("1v1", 48.1f), 0.01f);
            AreClose(math.Tide("1v1", 105.1f), 0.2f);
            AreClose(math.Tide("1v1", 9999f), 1f);
            AreClose(math.Tide("5v5", 160.1f), 0.06f);
        }

        [Test]
        public void ControlsLastLessEachTimeAndThenFail()
        {
            var control = new DiminishingReturns(balance);
            AreClose(control.Apply(ControlCategory.Stun, 4f, 0), 4f);
            AreClose(control.Apply(ControlCategory.Stun, 4f, 5), 2f);
            AreClose(control.Apply(ControlCategory.Stun, 4f, 10), 1f);
            AreClose(control.Apply(ControlCategory.Stun, 4f, 15), 0f);
            AreClose(control.Apply(ControlCategory.Root, 4f, 15), 4f);
        }

        [Test]
        public void ControlsResetAfterTheLastOneEnds()
        {
            var control = new DiminishingReturns(balance);
            control.Apply(ControlCategory.Stun, 4f, 0);
            AreClose(control.NextFactor(ControlCategory.Stun, 21.9), 0.5f);
            AreClose(control.Apply(ControlCategory.Stun, 4f, 22), 4f);
            AreClose(control.NextFactor(ControlCategory.Stun, 26), 0.5f);
        }

        [Test]
        public void BrokenControlResetsFromTheMomentItBroke()
        {
            var control = new DiminishingReturns(balance);
            control.Apply(ControlCategory.Incapacitate, 6f, 0);
            control.EndedEarly(ControlCategory.Incapacitate, 1);
            AreClose(control.NextFactor(ControlCategory.Incapacitate, 18.9), 0.5f);
            AreClose(control.NextFactor(ControlCategory.Incapacitate, 19), 1f);
        }
    }
}
