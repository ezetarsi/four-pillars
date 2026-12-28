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

        /// <summary>A piece of a clip. The clips have long pauses before and after what matters.</summary>
        private readonly struct Move
        {
            public readonly int State;
            public readonly float From, Seconds, Speed;

            public Move(string state, float from, float to, float speed)
            {
                State = Animator.StringToHash(state);
                From = from;
                Speed = speed;
                Seconds = (to - from) / speed;
            }
        }

        private static Move Strike(string state, float seconds) => new Move(state, 0f, seconds, 1f);

        // Seconds of each clip. The strikes were made for the game, so they go whole and at their own speed.
        private static readonly Move CutRight = Strike("CutRight", 0.46f), CutLeft = Strike("CutLeft", 0.46f), Thrust = Strike("Thrust", 0.52f);
        private static readonly Move Heavy = Strike("Heavy", 0.68f), Punch = Strike("Punch", 0.5f), Kick = Strike("Kick", 0.55f);
        private static readonly Move Throw = Strike("Throw", 0.56f), Command = Strike("Command", 0.7f), Place = Strike("Place", 0.62f);
        private static readonly Move Spin = new Move("Combo", 1.1f, 2.2f, 1.6f);
        private static readonly Move Block = new Move("Block", 0.9f, 1.8f, 1.2f);
        private static readonly Move Hit = new Move("Hit", 0.1f, 0.8f, 1.6f);

        // After the moves: static fields get their value in order.
        // An ability that is not here and has no cast shows the thrust, or nothing if it is not on an enemy.
        private static readonly Dictionary<string, Move> Moves = new Dictionary<string, Move>
        {
            [RogueKit.FinalBlow] = Heavy, [RogueKit.DeathBloom] = Heavy, [RogueKit.LaceratingCut] = CutLeft,
            [RogueKit.BlindKnuckle] = Punch, [RogueKit.Sleeper] = Punch, [RogueKit.DryKick] = Kick, [RogueKit.Riposte] = Block,
            [RogueKit.PoisonedDart] = Throw, [RogueKit.SilentNoose] = Throw, [RogueKit.BlindingPowder] = Throw,
            [HunterKit.HuntingNet] = Throw, [HunterKit.Harpoon] = Throw,
            [HunterKit.AttackOrder] = Command, [HunterKit.Pounce] = Command, [HunterKit.Stampede] = Command,
            [HunterKit.FrostTrap] = Place, [HunterKit.SpikeTrap] = Place, [HunterKit.HuntingGround] = Place
        };

        private static readonly int Speed = Animator.StringToHash("Speed"), Pace = Animator.StringToHash("Pace"), ActionSpeed = Animator.StringToHash("ActionSpeed"), Alert = Animator.StringToHash("Alert");
        private static readonly int Locomotion = Animator.StringToHash("Move"), Dead = Animator.StringToHash("Dead");
        private static readonly int Jump = Animator.StringToHash("Jump"), JumpRun = Animator.StringToHash("JumpRun"), Land = Animator.StringToHash("Land");
        private static readonly int TurnLeft = Animator.StringToHash("TurnLeft"), TurnRight = Animator.StringToHash("TurnRight");
        private static readonly int Empty = Animator.StringToHash("Empty");
        private const int WholeBody = 0, UpperBody = 1;
        private const float Blend = 0.1f, StrikeBlend = 0.05f, SpeedSmoothing = 0.06f, BackwardsAngle = 100f;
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
        // After the last blow it stays in guard this long before it stands at ease.
        private const float AlertSeconds = 6f, AlertSmoothing = 0.12f;
        // Of a strike, when the blades leave a trail.
        private const float TrailFrom = 0.06f, TrailTo = 0.27f;
        // A kick cannot be shown without the legs. On the run it ends when the foot comes back.
        private const float KickSeconds = 0.33f;

        private static readonly Color PlainTrail = new Color(1f, 0.93f, 0.75f, 0.8f), PoisonTrail = new Color(0.45f, 1f, 0.3f, 0.9f);
        private static readonly Color PowerTrail = new Color(1f, 0.6f, 0.2f, 0.95f), SilenceTrail = new Color(0.7f, 0.55f, 1f, 0.9f);

        [SerializeField] private ClassModel[] models;

        private Fighter fighter;
        private CombatWorld world;
        private Animator animator;
        private Transform model;
        private Transform[] torso;
        private float busyUntil, facing, lastYaw, legs, turnRate, landEndsAt, actedAt, lastSwingAt = float.MinValue, alertUntil = float.MinValue;
        private int body = Locomotion, strike;
        private bool dead, acting, striking, leftNext;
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
                acting = striking = false;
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
            foreach (TrailRenderer blade in blades) blade.emitting = acting && striking && since > TrailFrom && since < TrailTo;

            Cast cast = unit.Cast;
            if (cast != null) alertUntil = Time.time + AlertSeconds;
            animator.SetFloat(Alert, Time.time < alertUntil ? 1f : 0f, AlertSmoothing, Time.deltaTime);
            bool shoots = archer != null && cast != null && cast.Ability.WeaponAttack;
            if (shoots) archer.Draw(cast.Use.Target, cast.Ability.Channeled ? 1f : (float)((world.Now - cast.StartedAt) / Math.Max(0.01, cast.EndsAt - cast.StartedAt)));
            else if (archer != null) archer.StopDrawing();
            if (cast != null && !shoots && !acting) Play(Spin);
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
            if (acting && body == Kick.State && Time.time - actedAt < KickSeconds) return;
            // A strike on the spot uses the legs too, until it ends or the fighter goes somewhere.
            if (acting && body == strike && !walks && !fighter.Airborne) return;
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
                if (!acting && fighter.Unit.Cast == null) archer.Shoot(target, PlainTrail, 0.7f);
            }
            else if (!acting) Cut();
        }

        /// <summary>One hand and then the other.</summary>
        private void Cut()
        {
            Play(leftNext ? CutLeft : CutRight, isStrike: true);
            leftNext = !leftNext;
        }

        private void UseAbility(AbilityDefinition ability, CombatUnit target)
        {
            if (archer != null && ability.WeaponAttack)
            {
                (Color color, float width) = Trail(ability.Id);
                archer.Shoot(target, color, width);
            }
            else if (Moves.TryGetValue(ability.Id, out Move move)) Play(move, isStrike: archer == null && !move.Equals(Block) && !move.Equals(Throw));
            else if (archer == null && !ability.Channeled && ability.Target == TargetKind.Enemy) Play(Thrust, isStrike: true);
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

        private void Play(Move move, bool isStrike = false)
        {
            if (!animator.HasState(UpperBody, move.State)) return;
            if (archer != null) archer.Lower();
            acting = true;
            striking = isStrike;
            strike = move.State;
            actedAt = Time.time;
            busyUntil = Time.time + move.Seconds;
            animator.SetFloat(ActionSpeed, move.Speed);
            animator.CrossFadeInFixedTime(move.State, StrikeBlend, UpperBody, move.From);

            bool stands = fighter.Velocity.sqrMagnitude < WalkingSpeed * WalkingSpeed && !fighter.Airborne;
            if (!animator.HasState(WholeBody, move.State) || (!stands && move.State != Kick.State)) return;
            body = move.State;
            animator.CrossFadeInFixedTime(move.State, StrikeBlend, WholeBody, move.From);
        }
    }
}
