using System;
using System.Collections.Generic;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>
    /// Plays the prefabs of Assets/VFX with what happens in the fight. A prefab shows a whole ability on its own, and its children
    /// are the stages. Here each stage starts with its event and goes where that event is, whatever the prefab waits for.
    /// </summary>
    public sealed class AbilityEffects : MonoBehaviour
    {
        private const string Cast = "Cast", Travel = "Travel", Impact = "Impact", Status = "Status";
        private const float FadeSeconds = 0.3f, NetFlight = 0.3f, CutSeconds = 0.1f;

        private static readonly int Ramp = Shader.PropertyToID("_Ramp");

        // The game already draws the arrows in flight, with their trail.
        private static readonly string[] ArrowPieces = { "flecha", "linea_velocidad", "estela_filo", "estela_suave", "estela_luz", "estela_sonido" };
        private const string BrokenRune = "runa_rota";
        // In the stage of a zone, what goes on each one inside and not on the ground.
        private static readonly string[] OnVictims = { "est_marcado", "est_lento", "est_sangrado", "est_sigilo" };
        private static readonly string[] AreaPieces = { "area_relleno", "area_circulo" };

        private static readonly HashSet<string> Zones = new HashSet<string> { HunterKit.FrostTrap, HunterKit.SpikeTrap, HunterKit.HuntingGround, RogueKit.MidnightVeil };
        /// <summary>Their last stage is part of the blow: nothing stays on anybody.</summary>
        private static readonly HashSet<string> StatusWithTheBlow = new HashSet<string> { HunterKit.Harpoon, HunterKit.Retreat, RogueKit.BehindTheCurtain };
        private static readonly HashSet<string> AimsWithStatus = new HashSet<string> { HunterKit.PrecisionShot, HunterKit.ImpossibleShot };
        private static readonly HashSet<string> Interrupts = new HashSet<string> { HunterKit.ThroatShot, RogueKit.DryKick };
        /// <summary>Everybody sees the smoke of the one who disappears.</summary>
        private static readonly HashSet<string> Vanishes = new HashSet<string> { RogueKit.Stealth, RogueKit.ActOfAbsence, RogueKit.MidnightVeil };

        /// <summary>A stage that follows somebody until something ends it.</summary>
        private sealed class Held
        {
            public string Id, Stage;
            public CombatUnit On;
            public GameObject Instance;
            public Renderer[] Parts;
            public bool Shown = true;
            /// <summary>It has been seen with the effect of its ability, so it ends without it. A new round takes it away without a word.</summary>
            public bool HadEffect;
        }

        [Tooltip("The prefabs of Assets/VFX. Each one has the key of its ability as its name.")]
        [SerializeField] private GameObject[] effects;
        [SerializeField] private Texture2D allyRamp, enemyRamp;

        private readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        private readonly List<Held> held = new List<Held>();
        // Not by the zone itself: the guest of an online match makes them again with every message.
        private readonly Dictionary<(string Id, Vector3 Position), GameObject> zones = new Dictionary<(string, Vector3), GameObject>();
        private readonly List<(string, Vector3)> gone = new List<(string, Vector3)>();
        private Fighter fighter;
        private CombatWorld world;
        // Online, nobody is told where a hidden enemy is.
        private Vector3 before, lastSeen;
        private MaterialPropertyBlock block;

        private void Start()
        {
            fighter = GetComponent<Fighter>();
            if (fighter.Unit == null) return;
            foreach (GameObject effect in effects) prefabs[effect.name] = effect;
            block = new MaterialPropertyBlock();
            before = lastSeen = fighter.Unit.Position;
            world = GetComponentInParent<CombatRunner>().World;
            world.Happened += Show;
        }

        private void OnDestroy()
        {
            if (world != null) world.Happened -= Show;
            foreach (Held one in held) Destroy(one.Instance);
            foreach (GameObject zone in zones.Values) Destroy(zone);
        }

        private void LateUpdate()
        {
            if (world == null) return;
            before = fighter.Unit.Position;
            if (IsSeen(fighter.Unit)) lastSeen = before;
            ShowZones();
            for (int i = held.Count - 1; i >= 0; i--)
            {
                Held one = held[i];
                if (one.Instance == null) held.RemoveAt(i);
                else if (one.On.IsDead || LostEffect(one)) End(one);
                else Follow(one);
            }
        }

        private static bool LostEffect(Held one)
        {
            foreach (Effect effect in one.On.Effects)
                if (effect.Id == one.Id) return !(one.HadEffect = true);
            return one.HadEffect;
        }

        private static void Follow(Held one)
        {
            one.Instance.transform.position = one.On.Position;
            bool see = IsSeen(one.On);
            if (see == one.Shown) return;
            one.Shown = see;
            foreach (Renderer part in one.Parts) part.forceRenderingOff = !see;
        }

        private static bool IsSeen(CombatUnit unit)
        {
            PlayerController local = PlayerController.Local;
            return local == null || local.Fighter == null || local.Fighter.Unit == null || CombatWorld.CanSee(local.Fighter.Unit, unit);
        }

        // ---------------------------------------------------------------- What happens

        private void Show(CombatEvent e)
        {
            CombatUnit me = fighter.Unit;
            // An interrupted cast ends for the one who was casting, and the source is the other one.
            if (e.Type == CombatEventType.Interrupted && e.Target == me) EndAll(e.Id, null, Cast, Status);
            if (e.Source != me) return;
            if (e.Type == CombatEventType.Interrupted)
            {
                foreach (string id in Interrupts.Where(id => prefabs.ContainsKey(id) && me.Abilities.Any(a => a.Id == id)))
                {
                    Play(id, Impact, e.Target.Position, Facing(e.Target), piece => piece == BrokenRune);
                    Hold(id, Status, e.Target);
                }
                return;
            }
            if (!prefabs.ContainsKey(e.Id)) return;
            AbilityDefinition ability = me.Abilities.FirstOrDefault(a => a.Id == e.Id);
            switch (e.Type)
            {
                case CombatEventType.CastStarted:
                    Hold(e.Id, Cast, me);
                    if (AimsWithStatus.Contains(e.Id) && e.Target != null) Hold(e.Id, Status, e.Target);
                    break;
                case CombatEventType.CastCancelled:
                    EndAll(e.Id, null, Cast, Status);
                    break;
                case CombatEventType.ChannelPulse:
                    if (e.Id != RogueKit.BladeWaltz && e.Target != null) Blow(e.Id, e.Target, Flight(e.Target), first: true);
                    break;
                case CombatEventType.CastFinished:
                    if (ability != null && ability.Channeled) EndAll(e.Id, null, Cast, Status);
                    else if (ability != null) Finish(ability, e.Target ?? me);
                    break;
                case CombatEventType.Damage:
                    // Each blow of the waltz can be for a different one.
                    if (e.Id == RogueKit.BladeWaltz) Blow(e.Id, e.Target, CharacterModel.StrikeOf(e.Id), first: true);
                    break;
                case CombatEventType.EffectApplied:
                    Apply(e);
                    break;
                case CombatEventType.EffectRemoved:
                    EndAll(e.Id, e.Target, Status);
                    if (e.Id == RogueKit.Riposte && e.Target == me) EndAll(e.Id, me, Cast);
                    break;
            }
        }

        private void Finish(AbilityDefinition ability, CombatUnit target)
        {
            string id = ability.Id;
            CombatUnit me = fighter.Unit;
            bool casts = ability.Data.Values.Has(BalanceKeys.CastTime);
            if (casts) EndAll(id, null, Cast, Status);
            else if (IsSeen(me)) Hold(id, Cast, me);
            // The rest of a parry comes with the blow it stops, and the one of a zone with the zone.
            if (id == RogueKit.Riposte || Zones.Contains(id)) return;

            Quaternion facing = Facing(target);
            // It may have already moved: it leaves from where it was.
            if (IsSeen(me) || Vanishes.Contains(id)) Play(id, Travel, Vanishes.Contains(id) ? lastSeen : before, facing, Flies(id), Swing(ability, target));
            Blow(id, target, Wait(ability, target));
        }

        /// <summary>Seconds until it gets there: what the arrow flies, or what the arm takes.</summary>
        private float Wait(AbilityDefinition ability, CombatUnit target)
        {
            if (ability.WeaponAttack && fighter.Unit.Class.Id == HunterKit.ClassId) return Flight(target);
            if (ability.Id == HunterKit.HuntingNet) return NetFlight;
            return target == fighter.Unit ? 0f : CharacterModel.StrikeOf(ability.Id);
        }

        /// <summary>Seconds until the cut of a blade shows, a little before it hits.</summary>
        private float Swing(AbilityDefinition ability, CombatUnit target) =>
            ability.WeaponAttack && fighter.Unit.Class.Id == RogueKit.ClassId ? Mathf.Max(0f, Wait(ability, target) - CutSeconds) : 0f;

        private void Blow(string id, CombatUnit target, float wait, bool first = false)
        {
            if (!IsSeen(target) && !Vanishes.Contains(id)) return;
            Vector3 place = id == HunterKit.Retreat ? before : id == RogueKit.BehindTheCurtain ? fighter.Unit.Position : Vanishes.Contains(id) ? lastSeen : target.Position;
            Quaternion facing = Facing(target);
            Play(id, Impact, place, facing, piece => piece != BrokenRune, wait, first);
            if (StatusWithTheBlow.Contains(id)) Play(id, Status, place, facing, null, wait);
        }

        private void Apply(CombatEvent e)
        {
            CombatUnit me = fighter.Unit;
            if (e.Id == RogueKit.Riposte)
            {
                if (e.Target == me) return;
                EndAll(e.Id, me, Cast);
                Play(e.Id, Travel, me.Position, Facing(e.Target), null);
                Blow(e.Id, e.Target, 0f);
            }
            else if (e.Id == HunterKit.FrostTrap) Blow(e.Id, e.Target, 0f);
            if (!StatusWithTheBlow.Contains(e.Id)) Hold(e.Id, Status, e.Target, Zones.Contains(e.Id) && e.Id != HunterKit.FrostTrap ? (Predicate<string>)IsOnVictim : null);
        }

        private static bool IsOnVictim(string piece) => Array.IndexOf(OnVictims, piece) >= 0;

        private Predicate<string> Flies(string id) => fighter.Unit.Class.Id == HunterKit.ClassId ? piece => Array.IndexOf(ArrowPieces, piece) < 0 : (Predicate<string>)null;

        private float Flight(CombatUnit target) => ArrowFlight.Seconds(Vector3.Distance(fighter.Unit.Position, target.Position));

        private Quaternion Facing(CombatUnit target)
        {
            Vector3 line = target == fighter.Unit ? fighter.Unit.Forward : target.Position - fighter.Unit.Position;
            line.y = 0f;
            return line.sqrMagnitude < 0.01f ? Quaternion.identity : Quaternion.LookRotation(line);
        }

        // ---------------------------------------------------------------- Zones

        private void ShowZones()
        {
            foreach (Zone zone in world.Zones)
                if (zone.Owner == fighter.Unit && !zones.ContainsKey(KeyOf(zone)) && prefabs.ContainsKey(zone.Id)) zones[KeyOf(zone)] = Open(zone);
            foreach ((string, Vector3) key in zones.Keys)
                if (!world.Zones.Any(zone => zone.Owner == fighter.Unit && KeyOf(zone) == key)) gone.Add(key);
            foreach ((string, Vector3) key in gone)
            {
                Fade(zones[key]);
                zones.Remove(key);
            }
            gone.Clear();
        }

        private static (string, Vector3) KeyOf(Zone zone) => (zone.Id, zone.Position);

        private GameObject Open(Zone zone)
        {
            bool trap = zone.Id == HunterKit.FrostTrap;
            if (!trap) Play(zone.Id, Impact, zone.Position, Quaternion.identity, null);
            // The trap waits for somebody longer than the prefab shows it.
            GameObject area = Play(zone.Id, trap ? Travel : Status, zone.Position, Quaternion.identity, piece => !IsOnVictim(piece), lasts: trap ? zone.Duration + zone.ArmTime : 0f);
            if (area == null) return null;
            PlayerController local = PlayerController.Local;
            bool friend = local == null || local.Fighter.Unit.Team == zone.Owner.Team;
            foreach (ParticleSystemRenderer part in area.GetComponentsInChildren<ParticleSystemRenderer>())
            {
                if (Array.IndexOf(AreaPieces, part.name) < 0) continue;
                part.GetPropertyBlock(block);
                block.SetTexture(Ramp, friend ? allyRamp : enemyRamp);
                part.SetPropertyBlock(block);
            }
            return area;
        }

        // ---------------------------------------------------------------- Stages

        private void Hold(string id, string stage, CombatUnit on, Predicate<string> pieces = null)
        {
            Held old = held.Find(one => one.Id == id && one.Stage == stage && one.On == on && one.Instance != null);
            // The pulses of a zone renew it before it ends.
            if (old != null && pieces != null) return;
            if (old != null) End(old);
            GameObject instance = Play(id, stage, on.Position, stage == Cast ? Facing(on) : Quaternion.identity, pieces);
            if (instance == null) return;
            var next = new Held { Id = id, Stage = stage, On = on, Instance = instance, Parts = instance.GetComponentsInChildren<Renderer>() };
            held.Add(next);
            Follow(next);
        }

        private void EndAll(string id, CombatUnit on, params string[] stages)
        {
            for (int i = held.Count - 1; i >= 0; i--)
                if (held[i].Id == id && (on == null || held[i].On == on) && Array.IndexOf(stages, held[i].Stage) >= 0) End(held[i]);
        }

        private void End(Held one)
        {
            held.Remove(one);
            Fade(one.Instance);
        }

        /// <summary>Plays one stage alone, from its first piece and without what the prefab waits before it.</summary>
        /// <param name="pieces">Which ones. All of them if it is null.</param>
        /// <param name="first">Only what comes first and once: a prefab that shows several blows has them all.</param>
        /// <param name="lasts">Seconds that its pieces stay. Zero for the ones of the prefab.</param>
        private GameObject Play(string id, string stage, Vector3 position, Quaternion rotation, Predicate<string> pieces, float wait = 0f, bool first = false, float lasts = 0f)
        {
            Transform source = prefabs[id].transform.Find(stage);
            if (source == null) return null;
            var root = new GameObject(id + " " + stage);
            root.SetActive(false);
            root.transform.SetPositionAndRotation(position, rotation);
            Transform copy = Instantiate(source, root.transform);
            copy.name = stage;
            // The stages of the target are away from the caster in the prefab.
            copy.localPosition = Vector3.zero;

            ParticleSystem clock = copy.GetComponent<ParticleSystem>();
            ParticleSystem[] all = copy.GetComponentsInChildren<ParticleSystem>().Where(s => s != clock).ToArray();
            ParticleSystem[] kept = all.Where(s => pieces == null || pieces(Name(s))).ToArray();
            foreach (ParticleSystem other in all.Except(kept)) DestroyImmediate(other.gameObject);
            if (kept.Length == 0)
            {
                Destroy(root);
                return null;
            }

            float start = kept.Min(s => s.main.startDelay.constant), end = 0f;
            foreach (ParticleSystem system in kept)
            {
                ParticleSystem.MainModule main = system.main;
                float delay = main.startDelay.constant - start;
                if (first && delay > 0.001f)
                {
                    system.gameObject.SetActive(false);
                    continue;
                }
                if (first) Once(system);
                if (lasts > 0f) main.startLifetime = main.duration = lasts;
                main.startDelay = delay + wait;
                main.playOnAwake = true;
                end = Mathf.Max(end, delay + wait + main.duration + main.startLifetime.constantMax);
            }
            // On the ground of the zone, or around the one it follows.
            if (stage == Travel && id == HunterKit.FrostTrap) Center(kept);
            if (clock != null) DestroyImmediate(clock);
            root.SetActive(true);
            Destroy(root, end + 0.1f);
            return root;
        }

        private static string Name(ParticleSystem system) => system.name.Replace("(Clone)", "");

        private static void Once(ParticleSystem system)
        {
            ParticleSystem.EmissionModule emission = system.emission;
            for (int i = 0; i < emission.burstCount; i++)
            {
                ParticleSystem.Burst burst = emission.GetBurst(i);
                burst.cycleCount = 1;
                emission.SetBurst(i, burst);
            }
            Center(system);
        }

        private static void Center(params ParticleSystem[] systems)
        {
            foreach (ParticleSystem system in systems) system.transform.localPosition = new Vector3(0f, system.transform.localPosition.y, 0f);
        }

        /// <summary>Ends what is left of a stage, without cutting it.</summary>
        private static void Fade(GameObject stage)
        {
            if (stage == null) return;
            foreach (ParticleSystem system in stage.GetComponentsInChildren<ParticleSystem>())
            {
                system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                var particles = new ParticleSystem.Particle[system.particleCount];
                int count = system.GetParticles(particles);
                for (int i = 0; i < count; i++)
                {
                    if (particles[i].remainingLifetime <= FadeSeconds) continue;
                    // The last part of its life is where its color fades.
                    particles[i].startLifetime = FadeSeconds * 2f;
                    particles[i].remainingLifetime = FadeSeconds;
                }
                system.SetParticles(particles, count);
            }
            Destroy(stage, FadeSeconds + 0.1f);
        }
    }
}
