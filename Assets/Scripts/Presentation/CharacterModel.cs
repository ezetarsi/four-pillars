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
    /// Replaces the simple shape of a fighter with the model of its class, and moves it with what happens in the fight.
    /// Every model has the same states in its animator; one that lacks a state just does not show that action.
    /// </summary>
    public sealed class CharacterModel : MonoBehaviour
    {
        [Serializable]
        private struct ClassModel
        {
            public string classId;
            [Tooltip("Only what is seen: no code and no colliders.")]
            public GameObject prefab;
        }

        /// <summary>What a fighter shows with an ability.</summary>
        private readonly struct Move
        {
            public readonly int State;
            public readonly float From, Seconds, Speed;
            /// <summary>When the blades leave a trail. Nothing if both are 0.</summary>
            public readonly float TrailFrom, TrailTo;
            /// <summary>For this long it needs the legs too, even on the run or in the air.</summary>
            public readonly float LegsSeconds;

            public Move(string state, float seconds, float trailFrom = 0f, float trailTo = 0f, float legs = 0f, float from = 0f, float speed = 1f)
            {
                State = Animator.StringToHash(state);
                From = from;
                Speed = speed;
                Seconds = seconds / speed;
                TrailFrom = trailFrom;
                TrailTo = trailTo;
                LegsSeconds = legs;
            }
        }

        // Seconds of each clip, which were made for the game.
        private static readonly Move CutRight = new Move("CutRight", 0.44f, 0.08f, 0.25f), CutLeft = new Move("CutLeft", 0.44f, 0.08f, 0.25f);
        private static readonly Move Hit = new Move("Hit", 0.7f, from: 0.1f, speed: 1.6f);

        // Every ability has its own, except the shots of the bow: those are different ways of shooting.
        private static readonly Dictionary<string, Move> Moves = new Dictionary<string, Move>
        {
            [RogueKit.Stab] = new Move("Stab", 0.5f, 0.08f, 0.24f),
            [RogueKit.FinalBlow] = new Move("FinalBlow", 0.74f, 0.17f, 0.36f),
            [RogueKit.LaceratingCut] = new Move("Lacerate", 0.62f, 0.1f, 0.32f),
            [RogueKit.BlindKnuckle] = new Move("Knuckle", 0.5f),
            [RogueKit.DryKick] = new Move("Kick", 0.58f, legs: 0.42f),
            [RogueKit.BehindTheCurtain] = new Move("Curtain", 0.52f, 0.13f, 0.28f),
            [RogueKit.Stealth] = new Move("Stealth", 0.68f),
            [RogueKit.ActOfAbsence] = new Move("Absence", 0.68f),
            [RogueKit.MistCloak] = new Move("Cloak", 0.74f),
            [RogueKit.Sprint] = new Move("Dash", 0.56f),
            [RogueKit.PoisonedDart] = new Move("Dart", 0.42f),
            [RogueKit.SilentNoose] = new Move("Noose", 0.72f),
            [RogueKit.DeathBloom] = new Move("Bloom", 0.8f, 0.1f, 0.42f),
            [RogueKit.Riposte] = new Move("Riposte", 0.86f),
            [RogueKit.SteelFlurry] = new Move("Flurry", 0.6f, 0.16f, 0.32f),
            [RogueKit.BladeWaltz] = new Move("Waltz", 0.5f, 0.02f, 0.46f, legs: 0.5f),
            [RogueKit.BlindingPowder] = new Move("Powder", 0.58f),
            [RogueKit.Sleeper] = new Move("Sleeper", 0.78f),
            [RogueKit.MidnightVeil] = new Move("Veil", 0.84f, 0.16f, 0.6f),
            [HunterKit.AttackOrder] = new Move("Command", 0.66f),
            [HunterKit.Pounce] = new Move("Pounce", 0.68f),
            [HunterKit.Protector] = new Move("Protect", 0.74f),
            [HunterKit.Stampede] = new Move("Howl", 1.02f),
            [HunterKit.HuntingNet] = new Move("Net", 0.58f),
            [HunterKit.Harpoon] = new Move("Harpoon", 0.85f),
            [HunterKit.FrostTrap] = new Move("FrostTrap", 0.7f),
            [HunterKit.SpikeTrap] = new Move("SpikeTrap", 0.64f),
            [HunterKit.HuntingGround] = new Move("Territory", 0.82f),
            [HunterKit.Retreat] = new Move("Backflip", 0.8f, legs: 0.62f),
            [HunterKit.SurvivalInstinct] = new Move("Instinct", 0.88f),
            [HunterKit.HawkEye] = new Move("HawkEye", 0.76f)
        };

        // Seconds of the legs of each shot. The rest of the body is moved by the archer.
        private static readonly Dictionary<string, Move> Stances = new Dictionary<string, Move>
        {
            [HunterKit.SteadyShot] = new Move("ShotSteady", 2.1f),
            [HunterKit.PrecisionShot] = new Move("ShotPrecision", 3.2f),
            [HunterKit.PiercingArrow] = new Move("ShotPiercing", 0.85f),
            [HunterKit.PoisonArrow] = new Move("ShotPoison", 0.85f),
            [HunterKit.ThroatShot] = new Move("ShotThroat", 0.6f),
            [HunterKit.WhistlingArrow] = new Move("ShotWhistling", 0.95f),
            [HunterKit.ImpossibleShot] = new Move("ShotImpossible", 0.9f)
        };

        /// <summary>The animator state of an ability. For a shot, the one of its legs.</summary>
        public static int? StateOf(string abilityId) => Moves.TryGetValue(abilityId, out Move move) || Stances.TryGetValue(abilityId, out move) ? move.State : (int?)null;

        /// <summary>Seconds from the start of the move of an ability until it hits.</summary>
        public static float StrikeOf(string abilityId)
        {
            if (!Moves.TryGetValue(abilityId, out Move move)) return 0f;
            return move.TrailTo > 0f ? (move.TrailFrom + move.TrailTo) / 2f : PlainStrike;
        }

        private static readonly int Speed = Animator.StringToHash("Speed"), Pace = Animator.StringToHash("Pace"), ActionSpeed = Animator.StringToHash("ActionSpeed"), Alert = Animator.StringToHash("Alert");
        private static readonly int Locomotion = Animator.StringToHash("Move"), Dead = Animator.StringToHash("Dead");
        private static readonly int Jump = Animator.StringToHash("Jump"), JumpRun = Animator.StringToHash("JumpRun"), Land = Animator.StringToHash("Land");
        private static readonly int TurnLeft = Animator.StringToHash("TurnLeft"), TurnRight = Animator.StringToHash("TurnRight");
        private static readonly int Empty = Animator.StringToHash("Empty");
        private const float PlainStrike = 0.15f;
        private const int WholeBody = 0, UpperBody = 1;
        private const float Blend = 0.1f, StrikeBlend = 0.05f, StanceBlend = 0.08f, AfterShot = 0.45f, SpeedSmoothing = 0.06f, BackwardsAngle = 100f;
        // How fast the body catches up with where it looks, and the legs with where it goes.
        private const float FacingSharpness = 25f, LegsSharpness = 14f;
        // Meters per second of the clips at the ends of the blend tree.
        private const float TopSpeed = 7f, TopBackSpeed = 4.5f;
        // The clips of the jump and the turn last this and turn at this pace.
        private const float JumpSeconds = 0.69f, LandSeconds = 0.42f, TurnClipDegrees = 180f;
        // Degrees per second. It takes more to start stepping than to go on.
        private const float TurnStart = 60f, TurnStop = 25f, TurnRateSharpness = 14f;
        // Seconds into the run where its legs are like at the end of the running jump.
        private const float LandingStride = 0.1f;
        private const float WalkingSpeed = 0.3f;
        // Online the shot can arrive a little after the end of the cast.
        private const float ShotGrace = 0.15f;
        // After the last blow it stays in guard this long before it stands at ease.
        private const float AlertSeconds = 6f, AlertSmoothing = 0.12f;

        private static readonly Color PlainTrail = new Color(1f, 0.93f, 0.75f, 0.8f), PoisonTrail = new Color(0.45f, 1f, 0.3f, 0.9f);
        private static readonly Color PowerTrail = new Color(1f, 0.6f, 0.2f, 0.95f), SilenceTrail = new Color(0.7f, 0.55f, 1f, 0.9f);

        [SerializeField] private ClassModel[] models;

        private Fighter fighter;
        private CombatWorld world;
        private Animator animator;
        private Transform model;
        private Transform[] torso;
        private float busyUntil, stanceUntil, facing, lastYaw, legs, turnRate, landEndsAt, actedAt, lastSwingAt = float.MinValue, alertUntil = float.MinValue;
        private float shotAt = float.MinValue;
        private int body = Locomotion;
        private Move current, stance;
        private Cast lastCast;
        private bool dead, acting, leftNext;
        private Archer archer;
        private TrailRenderer[] blades;

        private void Start()
        {
            fighter = GetComponentInParent<Fighter>();
            if (fighter == null || fighter.Unit == null) return;
            GameObject prefab = Array.Find(models, m => m.classId == fighter.Unit.Class.Id).prefab;
            if (prefab == null) return;

            if (TryGetComponent(out PlaceholderModel shape)) shape.enabled = false;
            foreach (Transform part in transform) part.gameObject.SetActive(false);
            model = Instantiate(prefab, transform).transform;
            animator = model.GetComponent<Animator>();
            torso = new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head }
                .Select(bone => animator.GetBoneTransform(bone)).Where(bone => bone != null).ToArray();
            facing = lastYaw = fighter.Yaw;
            archer = model.GetComponent<Archer>();
            blades = model.GetComponentsInChildren<TrailRenderer>(true);
            world = GetComponentInParent<CombatRunner>().World;
            world.Happened += Show;
        }

        private void OnDestroy()
        {
            if (world != null) world.Happened -= Show;
        }

        private void Update()
        {
            if (animator == null) return;
            CombatUnit unit = fighter.Unit;
            if (unit.IsDead != dead)
            {
                dead = unit.IsDead;
                acting = false;
                if (archer != null) archer.Lower();
                Body(dead ? Dead : Locomotion, Blend);
                animator.CrossFadeInFixedTime(Empty, Blend, UpperBody);
            }
            Walk();
            if (dead) return;

            if (acting && Time.time >= busyUntil)
            {
                acting = false;
                animator.CrossFadeInFixedTime(Empty, Blend * 2f, UpperBody);
            }
            float since = Time.time - actedAt;
            foreach (TrailRenderer blade in blades) blade.emitting = acting && since > current.TrailFrom && since < current.TrailTo;

            Cast cast = unit.Cast;
            if (cast != null) alertUntil = Time.time + AlertSeconds;
            animator.SetFloat(Alert, Time.time < alertUntil ? 1f : 0f, AlertSmoothing, Time.deltaTime);
            bool shoots = archer != null && cast != null && cast.Ability.WeaponAttack;
            if (shoots && cast != lastCast && !cast.Ability.Channeled) Stand(cast.Ability.Id, cast.Ability.Data.Values.Get(BalanceKeys.CastTime) / Mathf.Max(0.1f, (float)(cast.EndsAt - cast.StartedAt)));
            // It moved or was interrupted: the legs do not wait for a shot that is not coming.
            if (cast == null && lastCast != null && Time.time - shotAt > ShotGrace) stanceUntil = Mathf.Min(stanceUntil, Time.time + ShotGrace);
            lastCast = cast;
            if (shoots) archer.Draw(cast.Use.Target, cast.Ability.Channeled ? 1f : (float)((world.Now - cast.StartedAt) / Math.Max(0.01, cast.EndsAt - cast.StartedAt)), Shot(cast.Ability.Id));
            else if (archer != null) archer.StopDrawing();
            if (cast != null && !shoots && !acting && Moves.TryGetValue(cast.Ability.Id, out Move move)) Play(move);
        }

        /// <summary>The legs go where the movement does. The chest and the head keep looking where the fighter does.</summary>
        private void Walk()
        {
            float yaw = fighter.Yaw;
            turnRate = Mathf.Lerp(turnRate, Mathf.DeltaAngle(lastYaw, yaw) / Mathf.Max(Time.deltaTime, 0.0001f), Ease(TurnRateSharpness));
            lastYaw = yaw;
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * fighter.Velocity;
            float speed = new Vector2(local.x, local.z).magnitude, side = 0f, pace = 1f;
            bool jumps = body == Jump || body == JumpRun;
            if (dead) speed = 0f;
            else if (speed > WalkingSpeed)
            {
                side = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(side) > BackwardsAngle)
                {
                    side -= Mathf.Sign(side) * 180f;
                    speed = -speed;
                }
                pace = Mathf.Max(1f, Mathf.Abs(speed) / (speed < 0f ? TopBackSpeed : TopSpeed));
            }
            // Turning in the air turns the whole body: the legs stay as they left the ground.
            if (jumps && fighter.Airborne) side = legs;
            animator.SetFloat(Speed, Mathf.Clamp(speed, -TopBackSpeed, TopSpeed), SpeedSmoothing, Time.deltaTime);
            if (!dead) ChooseBody(speed, ref pace);
            animator.SetFloat(Pace, pace);

            if (!dead) facing = Mathf.LerpAngle(facing, yaw, Ease(FacingSharpness));
            legs = Mathf.Lerp(legs, side, Ease(LegsSharpness));
            model.rotation = Quaternion.Euler(0f, facing + legs, 0f);
        }

        private void ChooseBody(float speed, ref float pace)
        {
            bool jumps = body == Jump || body == JumpRun, walks = Mathf.Abs(speed) > WalkingSpeed;
            if (acting && body == current.State && Time.time - actedAt < current.LegsSeconds) return;
            // A strike on the spot uses the legs too, until it ends or the fighter goes somewhere.
            if (acting && body == current.State && !walks && !fighter.Airborne) return;
            if (body == stance.State && Time.time < stanceUntil && !walks && !fighter.Airborne) return;
            if (fighter.Airborne)
            {
                if (!jumps) Body(speed > WalkingSpeed ? JumpRun : Jump, 0.06f);
                pace = fighter.AirSeconds > 0f ? JumpSeconds / fighter.AirSeconds : 1f;
            }
            else if (jumps && !walks)
            {
                Body(Land, 0.05f);
                landEndsAt = Time.time + LandSeconds;
            }
            else if (walks) Body(Locomotion, jumps ? 0.12f : Blend, body == JumpRun ? LandingStride : 0f);
            else if (body == Land && Time.time < landEndsAt) pace = 1f;
            else
            {
                bool turns = body == TurnLeft || body == TurnRight;
                if (Mathf.Abs(turnRate) > (turns ? TurnStop : TurnStart))
                {
                    Body(turnRate > 0f ? TurnRight : TurnLeft, Blend);
                    pace = Mathf.Clamp(Mathf.Abs(turnRate) / TurnClipDegrees, 0.6f, 2.5f);
                }
                else Body(Locomotion, Blend * 1.5f);
            }
        }

        /// <param name="start">Seconds into the clip to start from.</param>
        private void Body(int state, float blend, float start = 0f)
        {
            if (state == body) return;
            body = state;
            animator.CrossFadeInFixedTime(state, blend, WholeBody, start);
        }

        /// <summary>After the animation, which writes the bones every frame.</summary>
        private void LateUpdate()
        {
            if (animator == null) return;
            if (Mathf.Abs(legs) >= 0.5f)
                foreach (Transform bone in torso) bone.rotation = Quaternion.AngleAxis(-legs / torso.Length, Vector3.up) * bone.rotation;
            if (archer != null) archer.Apply(facing);
        }

        /// <summary>The part of the way to cover this frame, the same with any frame rate.</summary>
        private static float Ease(float sharpness) => 1f - Mathf.Exp(-sharpness * Time.deltaTime);

        private void Show(CombatEvent happened)
        {
            if (dead) return;
            CombatUnit unit = fighter.Unit;
            if (happened.Source == unit || happened.Target == unit) alertUntil = Time.time + AlertSeconds;
            if (happened.Source == unit)
            {
                if (happened.Id == CombatRules.AutoAttackId)
                {
                    // The same swing can tell about a shield and about the damage.
                    bool swings = happened.Type == CombatEventType.Damage || happened.Type == CombatEventType.Absorbed || happened.Type == CombatEventType.Immune;
                    if (swings && Time.time - lastSwingAt > 0.1f) Swing(happened.Target);
                    return;
                }
                if (happened.Type == CombatEventType.CastFinished || happened.Type == CombatEventType.ChannelPulse)
                {
                    AbilityDefinition ability = unit.Abilities.FirstOrDefault(a => a.Id == happened.Id);
                    // A channel shows each pulse, and nothing else when it ends.
                    if (ability != null && ability.Channeled == (happened.Type == CombatEventType.ChannelPulse)) UseAbility(ability, happened.Target);
                    return;
                }
            }
            bool hurts = happened.Type == CombatEventType.Damage && happened.Target == unit && happened.Critical && !happened.Periodic;
            if (hurts && !acting && (archer == null || !archer.IsBusy)) Play(Hit);
        }

        private void Swing(CombatUnit target)
        {
            lastSwingAt = Time.time;
            if (archer != null)
            {
                // An ability in progress is more important than the arrow of the automatic attack.
                if (!acting && fighter.Unit.Cast == null) archer.Shoot(target, PlainTrail, 0.7f, Archer.Plain);
            }
            else if (!acting) Cut();
        }

        /// <summary>One hand and then the other.</summary>
        private void Cut()
        {
            Play(leftNext ? CutLeft : CutRight);
            leftNext = !leftNext;
        }

        private void UseAbility(AbilityDefinition ability, CombatUnit target)
        {
            if (archer != null && ability.WeaponAttack)
            {
                (Color color, float width) = Trail(ability.Id);
                bool drew = body == Stances[ability.Id].State && Time.time < stanceUntil && !ability.Channeled && ability.Data.Values.Has(BalanceKeys.CastTime);
                archer.Shoot(target, color, width, Shot(ability.Id));
                shotAt = Time.time;
                // After a cast the legs are already in their place, and they rest after the shot.
                if (ability.Channeled || !drew) Stand(ability.Id);
                else stanceUntil = Time.time + AfterShot;
            }
            else if (Moves.TryGetValue(ability.Id, out Move move)) Play(move);
        }

        /// <summary>Takes the stance of a shot, unless it is going somewhere.</summary>
        /// <param name="speed">Faster if the cast is faster than its base time, which is the one of the clip.</param>
        private void Stand(string id, float speed = 1f)
        {
            if (!Stances.TryGetValue(id, out Move move) || acting || fighter.Airborne || fighter.Velocity.sqrMagnitude >= WalkingSpeed * WalkingSpeed) return;
            stance = move;
            stanceUntil = Time.time + move.Seconds / speed;
            body = move.State;
            animator.SetFloat(ActionSpeed, speed);
            animator.CrossFadeInFixedTime(move.State, StanceBlend, WholeBody, 0f);
        }

        private static (Color, float) Trail(string id) => id switch
        {
            HunterKit.PoisonArrow => (PoisonTrail, 1.2f),
            HunterKit.PiercingArrow => (PowerTrail, 1.5f),
            HunterKit.PrecisionShot => (PowerTrail, 2f),
            HunterKit.ImpossibleShot => (PowerTrail, 1.2f),
            HunterKit.ThroatShot => (SilenceTrail, 1f),
            HunterKit.WhistlingArrow => (SilenceTrail, 1.4f),
            _ => (PlainTrail, 1f)
        };

        /// <summary>Every shot has its own way of holding the bow.</summary>
        private static Archer.Style Shot(string id) => id switch
        {
            HunterKit.SteadyShot => new Archer.Style(0.2f, 4f, kick: 1f),
            HunterKit.PrecisionShot => new Archer.Style(0.3f, 0f, kick: 1.8f, lean: 6f),
            HunterKit.PiercingArrow => new Archer.Style(0.26f, 18f, kick: 2f, lean: -7f),
            HunterKit.PoisonArrow => new Archer.Style(0.22f, 78f, kick: 0.8f, lean: 10f),
            HunterKit.ThroatShot => new Archer.Style(0.1f, 42f, kick: 0.7f, lean: 8f),
            HunterKit.WhistlingArrow => new Archer.Style(0.26f, 0f, rise: 34f, lean: 0f),
            HunterKit.ImpossibleShot => new Archer.Style(0.12f, 30f, kick: 0.9f, lean: 5f),
            _ => Archer.Plain
        };

        private void Play(Move move)
        {
            if (!animator.HasState(UpperBody, move.State)) return;
            if (archer != null) archer.Lower();
            acting = true;
            current = move;
            actedAt = Time.time;
            busyUntil = Time.time + move.Seconds;
            animator.SetFloat(ActionSpeed, move.Speed);
            animator.CrossFadeInFixedTime(move.State, StrikeBlend, UpperBody, move.From);

            bool stands = fighter.Velocity.sqrMagnitude < WalkingSpeed * WalkingSpeed && !fighter.Airborne;
            if (!animator.HasState(WholeBody, move.State) || (!stands && move.LegsSeconds <= 0f)) return;
            body = move.State;
            animator.CrossFadeInFixedTime(move.State, StrikeBlend, WholeBody, move.From);
        }
    }
}
