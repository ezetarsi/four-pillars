using System;
using System.Collections.Generic;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using FourPillars.Vfx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static UnityEngine.ParticleSystem;

namespace FourPillars.EditorTools
{
    /// <summary>
    /// Builds the prefab of each ability effect from the pieces in Assets/VFX. The root is at the feet of the caster and
    /// looks at the target. Its children are the stages (Cast, Travel, Impact, Status), so the game can move or play one alone.
    /// Durations and areas come from balance.json: rebuild after changing it.
    /// </summary>
    public static class VfxBuilder
    {
        private const string Folder = "Assets/VFX/", SandboxPath = "Assets/Scenes/Sandbox/Sandbox_Seba.unity";
        private const int MaxParticles = 300;

        // Where the target stands in the prefab, in metres.
        private const float Ranged = 8f, Melee = 2f;
        private const float WindUp = 0.15f, Flight = 0.25f, Chest = 1.2f, Overhead = 2.5f;
        // Height of the arrow, four times longer than tall, and where its tail starts.
        private const float ArrowSize = 0.42f, ArrowTail = -0.8f;
        // Neither has a duration in the balance: stealth has no end, and the disarm is only in the text of Riposta.
        private const float StealthShown = 4f, Disarm = 3f;

        private static readonly List<(string id, float distance, float view)> built = new List<(string, float, float)>();

        [MenuItem("Four Pillars/VFX/Rebuild Ability Effects")]
        private static void Ask()
        {
            if (EditorUtility.DisplayDialog("Rebuild Ability Effects",
                    "Rewrites the ability prefabs in Assets/VFX and the showcase in Sandbox_Seba. Changes made by hand to them are lost.", "Rebuild", "Cancel")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
        }

        public static void Build()
        {
            built.Clear();
            HunterBase();
            RogueBase();
            HunterTrees();
            RogueTrees();
            BuildShowcase();
            AssetDatabase.SaveAssets();
        }

        // ---------------------------------------------------------------- Cazador

        private static void HunterBase()
        {
            const string c = HunterKit.ClassId;

            using (var fx = new Effect(c, HunterKit.SteadyShot, Ranged))
            {
                Charge(fx, "fisico", fx.CastTime);
                Arrow(fx, "linea_velocidad", "fisico");
                Hit(fx, "fisico");
            }
            using (var fx = new Effect(c, HunterKit.ThroatShot, Ranged))
            {
                Glow(fx, "fisico");
                Arrow(fx, "linea_velocidad", "fisico");
                Hit(fx, "fisico");
                BrokenRune(fx);
                Overhead1(fx, "est_bloqueado", "neutro", fx.Duration);
            }
            using (var fx = new Effect(c, HunterKit.PiercingArrow, Ranged))
            {
                Glow(fx, "fisico");
                // It goes through the target.
                Arrow(fx, "estela_filo", "fisico", 3f);
                Hit(fx, "fisico", 1.8f);
                fx.Add("esquirlas_metal", "fisico", 0.45f, 0.5f).Burst(7).Cone(35f, 5f).Gravity(1.2f).RandomTurn().Fade(0f, 0.4f);
            }
            using (var fx = new Effect(c, HunterKit.PoisonArrow, Ranged))
            {
                Glow(fx, "naturaleza");
                Arrow(fx, null, null);
                fx.Add("gotas", "naturaleza", 0.3f, 0.45f).Burst(6).Speed(10f, 28f).Gravity(1f).RandomTurn().Fade(0f, 0.3f);
                fx.At(Stage.Impact, Chest);
                Splash(fx, "naturaleza");
                fx.At(Stage.Status, 1.1f);
                fx.Add("est_veneno", "naturaleza", 1.7f, fx.Duration).Fade(0.2f, 0.4f);
            }
            using (var fx = new Effect(c, HunterKit.SurvivalInstinct, 0f))
            {
                Glow(fx, "naturaleza");
                fx.At(Stage.Impact, 1.4f, -Flight);
                fx.Add("estallido_natural", "naturaleza", 3f, Fx.Once);
                fx.At(Stage.Status, 0.95f, -Flight);
                fx.Add("enredadera", "color", 1f, fx.Duration).Cylinder(1.25f, 0.95f).Spin(35f).Fade(0.35f, 0.5f);
                fx.Add("motas_curacion", "curacion", 0.32f, 1.3f).Rate(5f, fx.Duration - 1.3f).Ring(0.7f).Rise(1.1f).Fade(0.2f, 0.4f);
            }
            using (var fx = new Effect(c, HunterKit.HawkEye, 0f))
            {
                Glow(fx, "luz");
                fx.At(Stage.Impact, 0.05f, -Flight);
                fx.Add("anillo_fino", "luz", 4f, 0.5f).Flat().Grow(0.2f, 1f).Fade(0f, 0.3f);
                fx.At(Stage.Status, Overhead + 0.2f, -Flight);
                fx.Add("ojo", "luz", 0.75f, fx.Duration).Grow(0f, 1f, 0.04f).Fade(0.1f, 0.4f);
                fx.Add("mira", "luz", 1.25f, fx.Duration).Spin(25f).Tint(0.7f).Fade(0.2f, 0.4f);
                fx.Add("flechas_mejora", "luz", 0.35f, 1.1f).Offset(0f, -2.2f, 0f).Rate(2.5f, fx.Duration - 1.1f).Ring(0.65f).Rise(1.3f).Fade(0.2f, 0.4f);
            }
            using (var fx = new Effect(c, HunterKit.AttackOrder, Ranged))
            {
                Glow(fx, "fisico");
                fx.At(Stage.Travel, 0.45f);
                fx.Add("polvo_paso", "polvo", 1.3f, Fx.Once).OnFloor();
                fx.Add("estela_filo", "fisico", 0.6f, Flight).Offset(0f, 0f, -1.2f).Along((Ranged - 1.2f) / Flight).Fade(0f, 0.2f);
                fx.At(Stage.Impact, Chest);
                fx.Add("zarpa", "fisico", 1.9f, 0.3f).Grow(0.6f, 1f, 0.3f).Fade(0f, 0.5f);
                fx.Add("mordida", "fisico", 1.3f, 0.28f).Delay(0.18f).Grow(1.4f, 0.8f, 0.5f).Fade(0f, 0.4f);
                fx.At(Stage.Status, Overhead);
                fx.Add("est_marcado", "luz", 0.9f, fx.Duration).Pulse().Fade(0.15f, 0.3f);
                Slow(fx, "neutro", fx.Duration);
            }
            using (var fx = new Effect(c, HunterKit.HuntingNet, Ranged))
            {
                Glow(fx, "fisico");
                fx.At(Stage.Travel, Chest);
                fx.Add("red", "color", 2f, Flight * 1.4f).Speed(Ranged / (Flight * 1.4f)).Grow(0.25f, 1f).Turn(180f);
                fx.At(Stage.Impact, 0.7f, Flight * 0.4f);
                fx.Add("polvo_suelo", "polvo", 3f, Fx.Once).OnFloor();
                fx.At(Stage.Status, 1f);
                fx.Add("red", "color", 2.3f, fx.Duration).Grow(1.15f, 1f, 0.03f).Fade(0f, 0.3f);
            }
            using (var fx = new Effect(c, HunterKit.Retreat, 0f))
            {
                Glow(fx, "naturaleza");
                fx.At(Stage.Travel, 0.45f);
                fx.Add("polvo_paso", "polvo", 1.8f, Fx.Once).OnFloor();
                fx.At(Stage.Impact, 0.9f, -Flight);
                fx.Add("hojas", "color", 0.45f, 0.9f).Burst(12).Sphere(0.4f, 3f).Drag(2.5f).Gravity(0.35f).RandomTurn().Tumble(180f).Fade(0f, 0.35f);
                fx.At(Stage.Status, 0.04f, -Flight);
                // The leap goes backwards, away from the target.
                for (int i = 0; i < 6; i++)
                    fx.Add("huellas", "polvo", 0.5f, 1.6f).Variant(0).Flat().Offset(i % 2 == 0 ? -0.2f : 0.2f, 0f, -1f - i * 0.9f).Delay(i * 0.05f).Fade(0.03f, 0.5f);
            }
            using (var fx = new Effect(c, HunterKit.FrostTrap, Ranged))
            {
                float radius = HunterKit.FrostTrapRadius, arm = HunterKit.FrostTrapArmTime;
                Glow(fx, "escarcha");
                // On the ground until it is armed; here somebody steps on it right then.
                fx.At(Stage.Travel, 0.04f, 0f, Ranged);
                fx.Add("trampa", "color", Fx.Area(radius), arm + 0.4f).Flat().Grow(0.4f, 1f, 0.12f).Fade(0.05f, 0.25f);
                fx.At(Stage.Impact, 1.1f, arm - Flight);
                fx.Add("estallido_hielo", "escarcha", 3.6f, Fx.Once);
                fx.At(Stage.Status, 1.15f, arm - Flight + 0.15f);
                fx.Add("est_hielo", "escarcha", 2.7f, fx.Duration).Tint(0.5f).Grow(0.7f, 1f, 0.04f).Fade(0.1f, 0.4f);
                fx.Add("est_incapacitado", "escarcha", 0.9f, fx.Duration).Offset(0f, Overhead - 0.85f, 0f).Fade(0.2f, 0.4f);
            }
        }

        private static void HunterTrees()
        {
            const string c = HunterKit.ClassId;

            using (var fx = new Effect(c, HunterKit.PrecisionShot, Ranged))
            {
                float cast = fx.CastTime;
                Charge(fx, "fisico", cast);
                fx.At(Stage.Status, Chest, -cast - Flight);
                fx.Add("mira", "fisico", 2f, cast + Flight).Grow(1.7f, 0.8f).Spin(40f).Fade(0.3f, 0.1f);
                Arrow(fx, "estela_suave", "fisico");
                Hit(fx, "fisico", 2f);
                fx.Add("anillo_fino", "fisico", 2.6f, 0.35f).Grow(0.2f, 1f).Fade(0f, 0.3f);
                fx.Add("chispas_metal", "fisico", 0.6f, 0.4f).Burst(8).Cone(50f, 7f).Drag(3f).RandomTurn().Fade(0f, 0.3f);
            }
            using (var fx = new Effect(c, HunterKit.WhistlingArrow, Ranged))
            {
                Glow(fx, "sonido");
                Arrow(fx, "estela_sonido", "sonido");
                fx.At(Stage.Impact, Chest);
                fx.Add("ondas_sonido", "sonido", 2.8f, 0.55f).Grow(0.15f, 1f).Fade(0f, 0.4f);
                Overhead1(fx, "est_silencio", "neutro", fx.Duration);
            }
            using (var fx = new Effect(c, HunterKit.ImpossibleShot, Ranged))
            {
                float channel = fx.Duration, every = fx.Interval, speed = ArrowSpeed(fx);
                int shots = Mathf.RoundToInt(channel / every);
                Charge(fx, "luz", channel, WindUp);
                fx.At(Stage.Travel, Chest);
                fx.Add("def_tiro_imposible", "luz", 3.6f, 0.6f).Offset(0f, 0f, 1.6f).FlatForward().Grow(0.4f, 1f, 0.3f).Fade(0f, 0.4f);
                fx.Add("estela_luz", "luz", 0.6f, Flight).Along(speed).Offset(0f, 0f, ArrowTail - 1.8f).Repeat(shots, every);
                fx.Add("flecha", "color", ArrowSize, Flight).Along(speed).Offset(0f, 0f, ArrowTail).Repeat(shots, every);
                fx.At(Stage.Impact, Chest);
                fx.Add("destello_golpe", "luz", 1.4f, 0.22f).Repeat(shots, every).RandomTurn().Grow(0.5f, 1f, 0.4f).Fade(0f, 0.4f);
                fx.Add("anillo_fino", "luz", 2f, 0.35f).Repeat(shots, every).Grow(0.2f, 1f).Fade(0f, 0.4f);
                fx.At(Stage.Status, Chest);
                fx.Add("mira", "luz", 2f, channel).Tint(0.7f).Spin(40f).Fade(0.1f, 0.2f);
            }
            using (var fx = new Effect(c, HunterKit.Harpoon, Ranged))
            {
                const int links = 5;
                const float pull = 0.5f, length = Ranged / links;
                Glow(fx, "fisico");
                Arrow(fx, "linea_velocidad", "fisico");
                for (int i = 0; i < links; i++)
                {
                    // It unrolls with the arrow and shortens from the far end while it pulls.
                    float appears = Flight * i / links, leaves = Flight + pull * (links - i) / links;
                    fx.Add("cadena", "neutro", length / 4f, leaves - appears).Offset(0f, 0f, length * i).Along(0.01f).Delay(appears);
                }
                Hit(fx, "fisico");
                fx.Add("chispas_metal", "fisico", 0.5f, 0.4f).Burst(6).Cone(50f, 6f).Drag(3f).RandomTurn().Fade(0f, 0.3f);
                fx.At(Stage.Status, 0.4f);
                for (int i = 0; i < 4; i++) fx.Add("polvo_paso", "polvo", 1.2f, Fx.Once).OnFloor().Offset(0f, 0f, -1.7f * i).Delay(pull * i / 4f);
            }
            using (var fx = new Effect(c, HunterKit.HuntingGround, 0f))
            {
                float area = Fx.Area(fx.Radius), lasts = fx.Duration;
                fx.View = fx.Radius * 2.1f;
                Glow(fx, "naturaleza");
                fx.At(Stage.Impact, 1.5f, -Flight);
                fx.Add("estallido_natural", "naturaleza", 3.4f, Fx.Once);
                fx.At(Stage.Status, 0.04f, -Flight);
                fx.Add("area_relleno", "naturaleza", area, lasts).Flat().Tint(0.45f).Grow(0.1f, 1f, 0.05f).Fade(0.3f, 0.5f).Order(-3);
                fx.Add("area_circulo", "naturaleza", area, lasts).Flat().Grow(0.1f, 1f, 0.05f).Fade(0.1f, 0.5f).Order(-2);
                fx.Add("def_coto_de_caza", "color", area, lasts).Flat().Grow(0.1f, 1f, 0.05f).Fade(0.2f, 0.5f).Order(-1);
                fx.Add("ojo", "naturaleza", 0.8f, 1.6f).Offset(0f, 1.5f, 0f).Rate(4f, lasts - 1.6f).Ring(fx.Radius * 0.92f).Fade(0.3f, 0.3f);
                // On each enemy inside.
                fx.Add("est_marcado", "luz", 0.9f, lasts).Offset(0f, Overhead, Melee * 2f).Pulse().Fade(0.15f, 0.3f);
                fx.Add("est_lento", "naturaleza", 0.6f, 0.9f).Offset(0f, 0.9f, Melee * 2f).Rate(1.4f, lasts - 0.9f).Sink(0.5f).Fade(0.25f, 0.4f);
            }
            using (var fx = new Effect(c, HunterKit.SpikeTrap, Ranged))
            {
                float area = Fx.Area(fx.Radius), lasts = fx.Duration;
                fx.View = fx.Radius * 2.1f;
                Glow(fx, "tierra");
                fx.At(Stage.Impact, 0.8f, -Flight);
                fx.Add("polvo_suelo", "polvo", 5f, Fx.Once).OnFloor();
                fx.Add("espinas", "tierra", 0.6f, 0.6f).Burst(12).Ring(1.5f).Rise(5f).Gravity(1.5f).RandomTurn().Fade(0f, 0.3f);
                fx.At(Stage.Status, 0.04f, -Flight);
                fx.Add("area_relleno", "tierra", area, lasts).Flat().Tint(0.5f).Fade(0.2f, 0.5f).Order(-3);
                fx.Add("area_circulo", "tierra", area, lasts).Flat().Fade(0.1f, 0.5f).Order(-2);
                fx.Add("suelo_puas", "color", 2.6f, lasts).Offset(0f, 0.8f, 0f).Grow(0.2f, 1f, 0.03f).Fade(0f, 0.4f);
                fx.Spikes(44, fx.Radius, lasts);
                fx.Add("est_sangrado", "sangre", 1.6f, lasts).Offset(0f, 1.1f, 0f).Fade(0.2f, 0.4f);
            }
        }

        // ---------------------------------------------------------------- Pícaro

        private static void RogueBase()
        {
            const string c = RogueKit.ClassId;

            using (var fx = new Effect(c, RogueKit.Stab, Melee))
            {
                Glow(fx, "fisico");
                Thrust(fx);
                Hit(fx, "fisico", 1.2f);
                Splash(fx, "sangre");
            }
            using (var fx = new Effect(c, RogueKit.FinalBlow, Melee))
            {
                Glow(fx, "fisico");
                fx.At(Stage.Travel, Chest, 0f, Melee * 0.8f);
                // Two daggers that cross.
                fx.Add("corte_arco", "sangre", 2.4f, 0.28f).Turn(55f).Grow(0.7f, 1f, 0.3f).Fade(0f, 0.5f);
                fx.Add("corte_arco", "sangre", 2.4f, 0.28f).Turn(-55f).Delay(0.12f).Grow(0.7f, 1f, 0.3f).Fade(0f, 0.5f);
                fx.At(Stage.Impact, Chest);
                fx.Add("destello_cruz", "fisico", 2.4f, 0.25f).Turn(45f).Grow(0.4f, 1f, 0.3f).Fade(0f, 0.5f);
                Splash(fx, "sangre");
            }
            using (var fx = new Effect(c, RogueKit.LaceratingCut, Melee))
            {
                Glow(fx, "fisico");
                fx.At(Stage.Travel, Chest - 0.1f, 0f, 0.3f);
                fx.Add("corte_barrido", "fisico", 4.4f, Fx.Sweep).Flat();
                fx.At(Stage.Impact, Chest);
                Splash(fx, "sangre");
                fx.At(Stage.Status, 1.1f);
                fx.Add("est_sangrado", "sangre", 1.6f, fx.Duration).Fade(0.2f, 0.4f);
            }
            using (var fx = new Effect(c, RogueKit.BlindKnuckle, Melee))
            {
                Glow(fx, "fisico");
                fx.At(Stage.Impact, 1.6f, -Flight);
                fx.Add("golpe_puno", "fisico", 1.8f, 0.28f).Grow(0.3f, 1f, 0.35f).Fade(0f, 0.4f);
                fx.Add("destello_golpe", "fisico", 1.2f, 0.18f).RandomTurn().Grow(0.5f, 1f, 0.4f).Fade(0f, 0.4f);
                Overhead1(fx, "est_aturdido", "luz", fx.Duration, 0, -Flight);
            }
            using (var fx = new Effect(c, RogueKit.DryKick, Melee))
            {
                Glow(fx, "fisico");
                fx.At(Stage.Travel, 0.9f, 0f, 0.2f);
                fx.Add("corte_arco", "fisico", 3.4f, 0.3f).Flat().Grow(0.7f, 1f, 0.3f).Fade(0f, 0.5f);
                fx.At(Stage.Impact, Chest);
                fx.Add("golpe_puno", "fisico", 1.4f, 0.25f).Grow(0.3f, 1f, 0.35f).Fade(0f, 0.4f);
                BrokenRune(fx);
                Overhead1(fx, "est_bloqueado", "neutro", fx.Duration);
            }
            using (var fx = new Effect(c, RogueKit.BehindTheCurtain, Ranged))
            {
                Glow(fx, "sombra");
                fx.At(Stage.Travel, 1.2f);
                fx.Add("humo_pies", "sombra", 2.8f, Fx.Once);
                // Comes out behind the target.
                fx.At(Stage.Impact, 1.2f, 0f, Ranged + 1.4f);
                fx.Add("humo_pies", "sombra", 2.8f, Fx.Once);
                fx.At(Stage.Status, 1.1f, 0.1f, Ranged + 1.4f);
                fx.Add("jirones", "sombra", 0.8f, 0.9f).Burst(6).Ring(0.6f).Rise(1f).RandomTurn().Tumble(60f).Fade(0.1f, 0.5f);
            }
            using (var fx = new Effect(c, RogueKit.Stealth, 0f))
            {
                Glow(fx, "sombra");
                Vanish(fx, StealthShown);
            }
            using (var fx = new Effect(c, RogueKit.ActOfAbsence, 0f))
            {
                Glow(fx, "sombra");
                Vanish(fx, fx.Duration);
                fx.At(Stage.Impact, 1.1f, -Flight);
                fx.Add("jirones", "sombra", 0.9f, 0.8f).Burst(9).Sphere(0.3f, 3.5f).Drag(2f).RandomTurn().Tumble(120f).Fade(0f, 0.5f);
            }
            using (var fx = new Effect(c, RogueKit.MistCloak, 0f))
            {
                Glow(fx, "neutro");
                fx.At(Stage.Impact, 1.2f, -Flight);
                fx.Add("humo_pies", "neutro", 2.8f, Fx.Once);
                fx.At(Stage.Status, 1.1f, -Flight);
                fx.Add("humo_denso", "neutro", 1.1f, 1.4f).Offset(0f, -0.6f, 0f).Rate(5f, fx.Duration - 1.4f).Ring(0.75f).Rise(0.4f).Tint(0.45f).Fade(0.3f, 0.4f);
                fx.Add("est_inmune", "neutro", 3f, fx.Duration).Tint(0.22f).Pulse().Fade(0.2f, 0.4f);
            }
            using (var fx = new Effect(c, RogueKit.Sprint, 0f))
            {
                Glow(fx, "neutro");
                fx.At(Stage.Travel, 1f);
                fx.Add("linea_velocidad", "neutro", 0.16f, 0.3f).Offset(0f, 0f, -0.6f).Rate(12f, fx.Duration).Box(1.1f, 1.6f, 0.6f).Along(-6f).Fade(0.2f, 0.4f);
                fx.At(Stage.Impact, 0.4f, -Flight, 0f);
                fx.Add("polvo_paso", "polvo", 1f, Fx.Once).OnFloor().Offset(0f, 0f, -0.4f).Rate(3f, fx.Duration - 0.6f);
                fx.At(Stage.Status, 0.05f, -Flight);
                fx.Add("aura_pies", "neutro", 1.9f, fx.Duration).Flat().Spin(160f).Fade(0.15f, 0.4f);
            }
        }

        private static void RogueTrees()
        {
            const string c = RogueKit.ClassId;

            using (var fx = new Effect(c, RogueKit.Riposte, Melee))
            {
                Glow(fx, "fisico");
                fx.At(Stage.Cast, 1.1f, WindUp, 0.7f);
                fx.Add("est_reflejo", "fisico", 2.1f, fx.Duration).Tint(0.55f).Grow(0.6f, 1f, 0.08f).Fade(0.1f, 0.2f);
                // The answer; the game plays it when the blow arrives.
                Thrust(fx, fx.Duration);
                fx.At(Stage.Impact, Chest, fx.Duration);
                fx.Add("destello_cruz", "fisico", 1.8f, 0.25f).Turn(45f).Grow(0.4f, 1f, 0.3f).Fade(0f, 0.5f);
                fx.Add("chispas_metal", "fisico", 0.6f, 0.4f).Burst(8).Cone(60f, 6f).Drag(3f).RandomTurn().Fade(0f, 0.3f);
                Overhead1(fx, "est_desarmado", "neutro", Disarm, 0, fx.Duration);
            }
            using (var fx = new Effect(c, RogueKit.SteelFlurry, 0f))
            {
                Glow(fx, "fisico");
                fx.At(Stage.Impact, Chest, -Flight);
                fx.Add("chispas_metal", "fisico", 0.6f, 0.45f).Burst(10).Sphere(0.4f, 5f).Drag(3f).RandomTurn().Fade(0f, 0.3f);
                fx.At(Stage.Status, Chest, -Flight);
                fx.Add("estocada", "fisico", 0.55f, 0.22f).Offset(0f, 0f, 0.2f).Rate(8f, fx.Duration).Box(0.9f, 0.8f, 0.2f).Along(5f).Fade(0f, 0.5f);
                fx.Add("flechas_mejora", "fisico", 0.35f, 1.1f).Offset(0f, -0.9f, 0f).Rate(3f, fx.Duration - 1.1f).Ring(0.7f).Rise(1.4f).Fade(0.2f, 0.4f);
            }
            using (var fx = new Effect(c, RogueKit.BladeWaltz, 0f))
            {
                const float ring = 3f;
                float every = fx.Interval;
                int leaps = Mathf.RoundToInt(fx.Duration / every);
                Glow(fx, "fisico");
                for (int i = 0; i < leaps; i++)
                {
                    // From one point of the star to the second next, as the blades of the piece are joined.
                    Vector3 from = Around(i * 2, leaps, ring), to = Around(i * 2 + 2, leaps, ring);
                    fx.At(Stage.Travel, Chest, i * every, 0f);
                    fx.Add("estela_filo", "fisico", 0.5f, 0.2f).Offset(from).Toward(to - from).Along(((to - from).magnitude - 2f) / 0.2f).Fade(0f, 0.3f);
                    fx.Add("corte_arco", "fisico", 2.6f, 0.28f).Offset(to).Toward(to - from).Flat().Delay(0.15f).Grow(0.7f, 1f, 0.3f).Fade(0f, 0.5f);
                    fx.At(Stage.Impact, Chest, i * every + 0.2f - Flight, 0f);
                    fx.Add("destello_cruz", "fisico", 1.6f, 0.2f).Offset(to).Turn(45f).Grow(0.4f, 1f, 0.3f).Fade(0f, 0.5f);
                    fx.Add("chispas_metal", "fisico", 0.5f, 0.35f).Offset(to).Burst(5).Sphere(0.2f, 5f).Drag(3f).RandomTurn().Fade(0f, 0.3f);
                }
                fx.At(Stage.Status, 0.06f, -Flight, 0f);
                fx.Add("def_vals_de_cuchillas", "fisico", Fx.Area(ring), fx.Duration).Flat().Tint(0.7f).Spin(140f).Fade(0.1f, 0.3f);
                fx.Add("est_inmune", "fisico", 2.8f, fx.Duration).Offset(0f, 1.1f, 0f).Tint(0.3f).Fade(0.1f, 0.3f);
            }
            using (var fx = new Effect(c, RogueKit.BlindingPowder, Melee * 2f))
            {
                Glow(fx, "luz");
                fx.At(Stage.Travel, Chest + 0.2f, 0f, 0.4f);
                fx.Add("granos", "luz", 0.2f, 0.4f).Burst(26).Cone(14f, 7f, 13f).Drag(1.5f).RandomTurn().Fade(0f, 0.3f);
                fx.At(Stage.Impact, 1.6f);
                fx.Add("humo_bocanada", "polvo", 2f, Fx.Once);
                Overhead1(fx, "est_confuso", "luz", fx.Duration);
                fx.Add("polvo_aire", "luz", 0.22f, 1.5f).Offset(0f, -0.9f, 0f).Rate(5f, fx.Duration - 1.5f).Sphere(0.7f, 0.15f).Fade(0.3f, 0.4f);
            }
            using (var fx = new Effect(c, RogueKit.Sleeper, Melee))
            {
                Glow(fx, "sombra");
                fx.At(Stage.Impact, 1.6f, -Flight);
                fx.Add("humo_bocanada", "sombra", 1.7f, Fx.Once);
                fx.Add("nube_gas", "sombra", 2.4f, 1.6f).Offset(0f, -0.5f, 0f).Tint(0.6f).Grow(0.5f, 1f, 0.3f).Fade(0.2f, 0.5f);
                Overhead1(fx, "est_incapacitado", "sombra", fx.Duration, 0, -Flight);
            }
            using (var fx = new Effect(c, RogueKit.MidnightVeil, 0f))
            {
                float radius = fx.Radius, lasts = fx.Duration;
                fx.View = radius * 2.1f;
                Glow(fx, "sombra");
                fx.At(Stage.Impact, 1.4f, -Flight);
                fx.Add("estallido_sombra", "sombra", 3.2f, Fx.Once);
                fx.Add("onda_suelo", "sombra", Fx.Area(radius), 0.5f).Offset(0f, -1.34f, 0f).Flat().Grow(0.1f, 1f).Fade(0f, 0.4f);
                fx.Add("def_velo_de_medianoche", "sombra", 5f, 1.3f).Offset(0f, 3.5f, 0f).Grow(0.4f, 1f, 0.3f).Fade(0.15f, 0.5f);
                fx.At(Stage.Status, 0.04f, 0.1f - Flight);
                fx.Add("area_relleno", "aliado", Fx.Area(radius), lasts).Flat().Tint(0.4f).Fade(0.2f, 0.5f).Order(-3);
                fx.Add("area_circulo", "aliado", Fx.Area(radius), lasts).Flat().Fade(0.1f, 0.5f).Order(-2);
                fx.Dome(radius, lasts);
                fx.Add("humo_denso", "sombra", 1.8f, 1.5f).Offset(0f, 0.5f, 0f).Rate(9f, lasts - 1.5f).Ring(radius * 0.97f).Rise(0.3f).Tint(0.5f).Fade(0.3f, 0.4f);
                fx.Add("est_sigilo", "sombra", 2.2f, lasts).Offset(0f, 0.5f, 0f).Fade(0.2f, 0.4f);
            }
        }

        private static Vector3 Around(int step, int count, float radius) =>
            Quaternion.Euler(0f, 360f * step / count, 0f) * Vector3.forward * radius;

        // ---------------------------------------------------------------- Shared pieces

        private static void Glow(Effect fx, string ramp)
        {
            fx.Impact = WindUp + Flight;
            fx.At(Stage.Cast, Chest, 0f, 0.4f);
            fx.Add("circulo_suave", ramp, 1.3f, WindUp + 0.1f).Grow(0.2f, 1f).Fade(0.3f, 0.3f);
        }

        /// <summary>For abilities with a cast or a channel. A channel starts to shoot at once.</summary>
        private static void Charge(Effect fx, string ramp, float seconds, float release = -1f)
        {
            fx.Impact = (release < 0f ? seconds : release) + Flight;
            fx.At(Stage.Cast, Chest, 0f, 0.5f);
            fx.Add("espiral_carga", ramp, 1.2f, seconds).Spin(-300f).Grow(0.3f, 1f).Tint(0.8f).Fade(0.15f, 0.08f);
            fx.Add("lineas_carga", ramp, 1.9f, seconds).Fade(0.1f, 0.1f);
        }

        /// <summary>So the tip, and not the tail, reaches the target at the moment of the hit.</summary>
        private static float ArrowSpeed(Effect fx) => (fx.Distance - ArrowTail - ArrowSize * 4f) / Flight;

        private static void Arrow(Effect fx, string trail, string ramp, float beyond = 0f)
        {
            float speed = ArrowSpeed(fx), life = Flight + beyond / speed;
            fx.At(Stage.Travel, Chest);
            if (trail != null) fx.Add(trail, ramp, 0.45f, life).Along(speed).Offset(0f, 0f, ArrowTail - 1.3f).Fade(0.15f, 0.15f);
            fx.Add("flecha", "color", ArrowSize, life).Along(speed).Offset(0f, 0f, ArrowTail);
        }

        private static void Thrust(Effect fx, float wait = 0f)
        {
            fx.At(Stage.Travel, Chest, wait + 0.08f, 0f);
            fx.Add("estocada", "fisico", 0.6f, 0.24f).Along(4f).Fade(0f, 0.4f);
        }

        private static void Hit(Effect fx, string ramp, float size = 1.5f)
        {
            fx.At(Stage.Impact, Chest);
            fx.Add("destello_golpe", ramp, size, 0.22f).RandomTurn().Grow(0.5f, 1f, 0.4f).Fade(0f, 0.4f);
        }

        /// <summary>The common sign of an interrupted cast.</summary>
        private static void BrokenRune(Effect fx) =>
            fx.Add("runa_rota", "arcano", 1.3f, 0.6f).Offset(0f, 0.5f, 0f).Grow(0.7f, 1f, 0.2f).Rise(0.4f).Fade(0f, 0.4f);

        private static void Splash(Effect fx, string ramp)
        {
            fx.Add("salpicadura_gotas", ramp, 1.7f, Fx.Once).Turn(20f);
            fx.Add("salpicadura_gotas", ramp, 1.5f, Fx.Once).Turn(160f);
        }

        private static void Overhead1(Effect fx, string piece, string ramp, float seconds, int variant = 0, float wait = 0f)
        {
            fx.At(Stage.Status, Overhead, wait);
            fx.Add(piece, ramp, 0.9f, seconds).Variant(variant).Grow(0.4f, 1f, 0.05f).Fade(0.1f, 0.3f);
        }

        private static void Slow(Effect fx, string ramp, float seconds) =>
            fx.Add("est_lento", ramp, 0.6f, 0.9f).Offset(0f, 0.8f - Overhead, 0f).Rate(1.4f, seconds - 0.9f).Sink(0.5f).Fade(0.25f, 0.4f);

        private static void Vanish(Effect fx, float seconds)
        {
            fx.At(Stage.Impact, 1.2f, -Flight);
            fx.Add("humo_pies", "sombra", 2.8f, Fx.Once);
            fx.At(Stage.Status, 0.6f, 0.2f - Flight);
            fx.Add("est_sigilo", "sombra", 2.2f, seconds).Fade(0.3f, 0.5f);
        }

        // ---------------------------------------------------------------- Showcase

        private static void BuildShowcase()
        {
            Scene scene = EditorSceneManager.OpenScene(SandboxPath, OpenSceneMode.Single);
            GameObject old = GameObject.Find("VfxShowcase");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            var showcase = new GameObject("VfxShowcase").AddComponent<VfxShowcase>();
            Primitive(PrimitiveType.Plane, "Floor", showcase.transform, new Vector3(0f, 0f, 4f), new Vector3(4f, 1f, 4f), Solid("M_showcase_piso", new Color(0.2f, 0.21f, 0.25f)));
            Material body = Solid("M_showcase_cuerpo", new Color(0.45f, 0.47f, 0.52f));
            Primitive(PrimitiveType.Capsule, "Caster", showcase.transform, Vector3.up, new Vector3(0.7f, 1f, 0.7f), body);
            GameObject target = Primitive(PrimitiveType.Capsule, "Target", showcase.transform, new Vector3(0f, 1f, Ranged), new Vector3(0.7f, 1f, 0.7f), body);

            var data = new SerializedObject(showcase);
            data.FindProperty("target").objectReferenceValue = target.transform;
            SerializedProperty entries = data.FindProperty("entries");
            entries.arraySize = built.Count;
            for (int i = 0; i < built.Count; i++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("effect").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + built[i].id + ".prefab");
                // Without a target, the other body stands where the statuses of an area are shown.
                entry.FindPropertyRelative("targetDistance").floatValue = built[i].distance > 0f ? built[i].distance : Melee * 2f;
                entry.FindPropertyRelative("viewDistance").floatValue = built[i].view;
            }
            Camera camera = UnityEngine.Object.FindFirstObjectByType<Camera>();
            data.FindProperty("view").objectReferenceValue = camera.transform;
            data.ApplyModifiedPropertiesWithoutUndo();
            camera.fieldOfView = 50f;
            showcase.Frame(0);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject body = GameObject.CreatePrimitive(type);
            body.name = name;
            body.transform.SetParent(parent);
            body.transform.localPosition = position;
            body.transform.localScale = scale;
            body.GetComponent<Renderer>().sharedMaterial = material;
            return body;
        }

        private static Material Solid(string name, Color color)
        {
            Material material = Own(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.1f);
            return material;
        }

        private static Material Own(string name, string shader)
        {
            string path = Folder + "Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ---------------------------------------------------------------- Tools

        private enum Stage { Cast, Travel, Impact, Status }

        private static class Fx
        {
            // Seconds of the 16 frames of a one-shot sequence.
            public const float Once = 16f / 24f, Sweep = 16f / 30f;

            /// <summary>Side of a square piece whose drawn ring has this radius: the drawing leaves 1/16 free on each side.</summary>
            public static float Area(float radius) => radius * 2f * 8f / 7f;
        }

        private sealed class Effect : IDisposable
        {
            private readonly GameObject root;
            private readonly string id;
            private readonly Values values;
            private readonly Dictionary<Stage, Transform> stages = new Dictionary<Stage, Transform>();
            private Stage stage;
            private float start;
            private Vector3 position;

            public float Distance { get; }
            /// <summary>Second of the hit. The travel starts one flight before.</summary>
            public float Impact { get; set; }
            /// <summary>Metres from the camera of the showcase.</summary>
            public float View { get; set; } = 8.5f;
            public float Duration => values.Get(BalanceKeys.Duration);
            public float CastTime => values.Get(BalanceKeys.CastTime);
            public float Interval => values.Get(BalanceKeys.Interval);
            public float Radius => values.Get(BalanceKeys.Radius);

            public Effect(string classId, string id, float distance)
            {
                this.id = id;
                Distance = distance;
                values = GameBalance.Current.Ability(classId, id).Values;
                root = new GameObject(id);
            }

            /// <summary>Where and when the next layers go. The wait counts from the moment of that stage.</summary>
            public void At(Stage next, float height, float wait = 0f, float forward = float.NaN)
            {
                stage = next;
                start = wait + (next == Stage.Cast ? 0f : next == Stage.Travel ? Impact - Flight : Impact);
                bool onTarget = next == Stage.Impact || next == Stage.Status;
                position = new Vector3(0f, height, float.IsNaN(forward) ? (onTarget ? Distance : 0f) : forward);
            }

            public Layer Add(string piece, string ramp, float size, float life) =>
                new Layer(Parent(), piece, Load(ramp, piece), position, start, size, life);

            public void Spikes(int count, float radius, float life)
            {
                Material wood = Own("M_malla_pua", "Universal Render Pipeline/Lit");
                wood.SetColor("_BaseColor", new Color32(0x8A, 0x6B, 0x4A, 0xFF));
                wood.SetFloat("_Smoothness", 0.15f);
                new Layer(Parent(), "malla_pua", wood, position, start, 1f, life).Burst(count).Mesh("fx_malla_pua").Disc(radius * 0.92f).Sizes(0.45f, 0.95f).Grow(0f, 1f, 0.025f).Shrink();
            }

            public void Dome(float radius, float life)
            {
                Material smoke = Own("M_malla_domo__sombra", "Four Pillars/SG_FX_Rampa");
                smoke.SetTexture("_MainTex", Texture("fx_ruido_suave"));
                smoke.SetTexture("_Ramp", Texture("fx_rampa_sombra"));
                smoke.SetTexture("_Noise", Texture("fx_ruido_erosion"));
                smoke.SetTextureScale("_MainTex", new Vector2(3f, 1f));
                smoke.SetTextureScale("_Noise", new Vector2(3f, 1f));
                smoke.SetFloat("_Erode", 0.3f);
                smoke.SetFloat("_Feather", 0.3f);
                smoke.SetVector("_Scroll", new Vector4(0.03f, -0.04f, 0f, 0f));
                new Layer(Parent(), "malla_domo", smoke, position, start, radius, life).Mesh("fx_malla_domo").Tint(0.42f).Grow(0.2f, 1f, 0.06f).Fade(0.15f, 0.5f);
            }

            public void Dispose()
            {
                ParticleSystem[] layers = root.GetComponentsInChildren<ParticleSystem>();
                float total = layers.Max(layer => layer.main.startDelay.constantMax + layer.main.duration);
                int particles = layers.Sum(layer => layer.main.maxParticles);
                if (particles > MaxParticles) throw new InvalidOperationException($"{id} uses {particles} particles; the limit is {MaxParticles}.");

                foreach (Transform group in stages.Values) Clock(group.gameObject, total);
                MainModule main = Clock(root, total);
                main.stopAction = ParticleSystemStopAction.Destroy;

                PrefabUtility.SaveAsPrefabAsset(root, Folder + id + ".prefab");
                UnityEngine.Object.DestroyImmediate(root);
                built.Add((id, Distance, View));
            }

            /// <summary>A system that draws nothing: it plays its children and tells when all of them ended.</summary>
            private static MainModule Clock(GameObject owner, float seconds)
            {
                var clock = owner.AddComponent<ParticleSystem>();
                clock.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                MainModule main = clock.main;
                main.duration = seconds;
                main.loop = false;
                main.maxParticles = 0;
                EmissionModule emission = clock.emission;
                emission.enabled = false;
                ShapeModule shape = clock.shape;
                shape.enabled = false;
                owner.GetComponent<ParticleSystemRenderer>().enabled = false;
                return main;
            }

            private Transform Parent()
            {
                if (stages.TryGetValue(stage, out Transform parent)) return parent;
                parent = new GameObject(stage.ToString()).transform;
                parent.SetParent(root.transform, false);
                // On the target, so moving the stage moves what happens there.
                if (stage == Stage.Impact || stage == Stage.Status) parent.localPosition = new Vector3(0f, 0f, Distance);
                return stages[stage] = parent;
            }

            private static Material Load(string ramp, string piece)
            {
                string path = $"{Folder}Materials/{ramp}/M_{piece}__{ramp}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                return material != null ? material : throw new InvalidOperationException("Missing material: " + path);
            }

            private static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}Textures/{name}.png");
        }

        /// <summary>One particle system. By default a single particle that faces the camera and stays still.</summary>
        private sealed class Layer
        {
            // Metres that a piece facing the camera comes forward, so the body it is centred on does not hide it.
            private const float InFront = 0.5f;

            private readonly ParticleSystem system;
            private readonly ParticleSystemRenderer renderer;
            private readonly float life, size, aspect;
            private float grid;
            private float from = 1f, to = 1f, growTime = 1f;
            private MainModule main;

            public Layer(Transform parent, string name, Material material, Vector3 position, float start, float size, float life)
            {
                this.life = life;
                this.size = size;
                var owner = new GameObject(name);
                owner.transform.SetParent(parent, false);
                owner.transform.localPosition = position - parent.localPosition;
                system = owner.AddComponent<ParticleSystem>();
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                renderer = owner.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.maxParticleSize = 10f;
                renderer.pivot = new Vector3(0f, 0f, InFront / size);

                main = system.main;
                main.loop = false;
                main.duration = life;
                main.startDelay = Mathf.Max(0f, start);
                main.startLifetime = life;
                main.startSpeed = 0f;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                ShapeModule shape = system.shape;
                shape.enabled = false;
                Burst(1);

                Texture texture = material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
                aspect = texture == null ? 1f : (float)texture.width / texture.height;
                main.startSize3D = true;
                main.startSizeX = aspect >= 1f ? size : size * aspect;
                main.startSizeY = aspect >= 1f ? size / aspect : size;
                main.startSizeZ = size;
                if (texture != null) Frames(texture.name);
            }

            private void Frames(string texture)
            {
                bool sequence = texture.Contains("_fb4x4"), variants = texture.Contains("_at2x2");
                if (!sequence && !variants) return;
                TextureSheetAnimationModule sheet = system.textureSheetAnimation;
                sheet.enabled = true;
                grid = sequence ? 4 : 2;
                sheet.numTilesX = sheet.numTilesY = (int)grid;
                if (variants)
                {
                    sheet.frameOverTime = 0f;
                    sheet.startFrame = new MinMaxCurve(0f, 0.999f);
                    return;
                }
                // The loops turn at 12 frames a second, except the charge lines; the rest play once along their life.
                bool loops = texture.Contains("_est_") || texture.Contains("humo_denso") || texture.Contains("nube_gas") || texture.Contains("lineas_carga");
                float fps = texture.Contains("lineas_carga") ? 24f : 12f;
                float turns = loops ? life * fps / 16f : 1f;
                sheet.cycleCount = Mathf.Max(1, Mathf.CeilToInt(turns));
                sheet.frameOverTime = new MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, turns / sheet.cycleCount));
            }

            public Layer Variant(int index)
            {
                if (grid != 2f) return this;
                TextureSheetAnimationModule sheet = system.textureSheetAnimation;
                sheet.startFrame = (index + 0.5f) / 4f;
                return this;
            }

            /// <summary>For the pieces drawn with their base on the lower margin.</summary>
            public Layer OnFloor()
            {
                Vector3 place = system.transform.localPosition;
                system.transform.localPosition = new Vector3(place.x, size * 7f / 16f, place.z);
                return this;
            }

            public Layer Offset(float x, float y, float z) => Offset(new Vector3(x, y, z));
            public Layer Offset(Vector3 offset) { system.transform.localPosition += offset; return this; }
            public Layer Delay(float seconds) { main.startDelay = main.startDelay.constant + seconds; return this; }
            public Layer Toward(Vector3 direction) { system.transform.localRotation = Quaternion.LookRotation(direction); return this; }
            public Layer Order(int order) { renderer.sortingOrder = order; return this; }
            public Layer Tint(float alpha) { main.startColor = new Color(1f, 1f, 1f, alpha); return this; }
            public Layer Turn(float degrees) { SetTurn(degrees * Mathf.Deg2Rad); return this; }
            public Layer RandomTurn() { SetTurn(new MinMaxCurve(0f, Mathf.PI * 2f)); return this; }
            public Layer Gravity(float amount) { main.gravityModifier = amount; return this; }
            public Layer Speed(float speed) { main.startSpeed = speed; return this; }
            public Layer Speed(float min, float max) { main.startSpeed = new MinMaxCurve(min, max); return this; }

            private void SetTurn(MinMaxCurve angle)
            {
                main.startRotation3D = true;
                main.startRotationX = 0f;
                main.startRotationY = 0f;
                main.startRotationZ = angle;
            }

            public Layer Sizes(float min, float max)
            {
                main.startSizeX = main.startSizeY = main.startSizeZ = new MinMaxCurve(size * min, size * max);
                main.startSize3D = false;
                main.startSize = new MinMaxCurve(size * min, size * max);
                return this;
            }

            public Layer Burst(int count) { Emit(count, 1, 0.01f); return this; }

            /// <summary>The same shot several times.</summary>
            public Layer Repeat(int times, float every)
            {
                Emit(1, times, every);
                main.duration = times * every + life;
                return this;
            }

            private void Emit(int count, int times, float every)
            {
                EmissionModule emission = system.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new Burst(0f, (short)count, (short)count, times, every) });
                main.maxParticles = count * times;
            }

            public Layer Rate(float perSecond, float seconds)
            {
                EmissionModule emission = system.emission;
                emission.SetBursts(Array.Empty<Burst>());
                emission.rateOverTime = perSecond;
                main.duration = Mathf.Max(0.1f, seconds);
                main.maxParticles = Mathf.CeilToInt(perSecond * life) + 1;
                return this;
            }

            // Shapes. The particle keeps facing the camera; the shape only says where it starts and where it goes.
            private ShapeModule Shape(ParticleSystemShapeType type, float radius)
            {
                ShapeModule shape = system.shape;
                shape.enabled = true;
                shape.shapeType = type;
                shape.radius = radius;
                return shape;
            }

            public Layer Cone(float angle, float speed, float maxSpeed = 0f)
            {
                ShapeModule shape = Shape(ParticleSystemShapeType.Cone, 0.1f);
                shape.angle = angle;
                return maxSpeed > 0f ? Speed(speed, maxSpeed) : Speed(speed * 0.5f, speed);
            }

            public Layer Sphere(float radius, float speed) { Shape(ParticleSystemShapeType.Sphere, radius); return Speed(speed * 0.5f, speed); }

            public Layer Ring(float radius)
            {
                ShapeModule shape = Shape(ParticleSystemShapeType.Circle, radius);
                shape.radiusThickness = 0f;
                shape.rotation = new Vector3(90f, 0f, 0f);
                return this;
            }

            public Layer Disc(float radius)
            {
                ShapeModule shape = Shape(ParticleSystemShapeType.Circle, radius);
                shape.rotation = new Vector3(90f, 0f, 0f);
                return this;
            }

            public Layer Box(float x, float y, float z)
            {
                ShapeModule shape = Shape(ParticleSystemShapeType.Box, 1f);
                shape.scale = new Vector3(x, y, z);
                return this;
            }

            public Layer Rise(float speed) => Vertical(speed);
            public Layer Sink(float speed) => Vertical(-speed);

            private Layer Vertical(float speed)
            {
                VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.Local;
                velocity.x = 0f;
                velocity.y = speed;
                velocity.z = 0f;
                return this;
            }

            public Layer Drag(float drag)
            {
                LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 1000f;
                limit.drag = drag;
                return this;
            }

            /// <summary>Travels forward with the long side of the piece on its path. The size is the height of the piece.</summary>
            public Layer Along(float speed)
            {
                main.startSize3D = false;
                main.startSize = size;
                main.startSpeed = speed;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.pivot = Vector3.zero;
                renderer.velocityScale = 0f;
                renderer.cameraVelocityScale = 0f;
                // Negative, because Unity puts the left side of the texture ahead.
                renderer.lengthScale = -aspect;
                return this;
            }

            /// <summary>Lies on the ground, with the top of the piece looking forward.</summary>
            public Layer Flat() => Lie(Quaternion.Euler(90f, 0f, 0f));

            /// <summary>Lies on the ground, with the right side of the piece looking forward.</summary>
            public Layer FlatForward() => Lie(Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f));

            private Layer Lie(Quaternion rotation)
            {
                system.transform.localRotation *= rotation;
                renderer.alignment = ParticleSystemRenderSpace.Local;
                renderer.pivot = Vector3.zero;
                return this;
            }

            public Layer Mesh(string mesh)
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}Meshes/{mesh}.fbx");
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.pivot = Vector3.zero;
                renderer.alignment = ParticleSystemRenderSpace.Local;
                renderer.mesh = source.GetComponentInChildren<MeshFilter>().sharedMesh;
                return this;
            }

            public Layer Cylinder(float width, float height)
            {
                Mesh("fx_malla_cilindro");
                main.startSizeX = width;
                main.startSizeY = height;
                main.startSizeZ = width;
                return this;
            }

            public Layer Spin(float degrees)
            {
                RotationOverLifetimeModule rotation = system.rotationOverLifetime;
                rotation.enabled = true;
                rotation.separateAxes = true;
                bool mesh = renderer.renderMode == ParticleSystemRenderMode.Mesh;
                rotation.x = 0f;
                rotation.y = mesh ? degrees * Mathf.Deg2Rad : 0f;
                rotation.z = mesh ? 0f : degrees * Mathf.Deg2Rad;
                return this;
            }

            public Layer Tumble(float degrees)
            {
                RotationOverLifetimeModule rotation = system.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new MinMaxCurve(-degrees * Mathf.Deg2Rad, degrees * Mathf.Deg2Rad);
                return this;
            }

            /// <summary>Size at the start and at the end, as a fraction. It gets there at that fraction of its life.</summary>
            public Layer Grow(float start, float end, float at = 1f)
            {
                (from, to, growTime) = (start, end, at);
                var curve = new AnimationCurve(new Keyframe(0f, from, 0f, (to - from) * 2f / at), new Keyframe(at, to, 0f, 0f));
                if (at < 1f) curve.AddKey(new Keyframe(1f, to, 0f, 0f));
                return Size(curve);
            }

            /// <summary>Goes back into the ground at the end.</summary>
            public Layer Shrink() => Size(new AnimationCurve(new Keyframe(0f, from), new Keyframe(growTime, to, 0f, 0f), new Keyframe(0.95f, to, 0f, 0f), new Keyframe(1f, 0f)));

            public Layer Pulse()
            {
                var curve = new AnimationCurve();
                int beats = Mathf.Max(1, Mathf.RoundToInt(life / 1.2f));
                for (int i = 0; i <= beats * 2; i++) curve.AddKey(new Keyframe(i / (beats * 2f), i % 2 == 0 ? 1f : 0.88f, 0f, 0f));
                return Size(curve);
            }

            private Layer Size(AnimationCurve curve)
            {
                SizeOverLifetimeModule module = system.sizeOverLifetime;
                module.enabled = true;
                float peak = curve.keys.Max(key => key.value);
                Keyframe[] keys = curve.keys;
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].value /= peak;
                    keys[i].inTangent /= peak;
                    keys[i].outTangent /= peak;
                }
                module.size = new MinMaxCurve(peak, new AnimationCurve(keys));
                return this;
            }

            /// <summary>Fades in and out. Up to one second they are fractions of the life; above it, seconds.</summary>
            public Layer Fade(float fadeIn, float fadeOut)
            {
                float unit = Mathf.Max(1f, life);
                ColorOverLifetimeModule color = system.colorOverLifetime;
                color.enabled = true;
                var gradient = new Gradient();
                var alpha = new List<GradientAlphaKey>();
                if (fadeIn > 0f) alpha.Add(new GradientAlphaKey(0f, 0f));
                alpha.Add(new GradientAlphaKey(1f, fadeIn / unit));
                alpha.Add(new GradientAlphaKey(1f, 1f - fadeOut / unit));
                alpha.Add(new GradientAlphaKey(0f, 1f));
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alpha.ToArray());
                color.color = gradient;
                return this;
            }
        }
    }
}
