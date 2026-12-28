using System;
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

        // Seconds of each clip.
        private static readonly Move Shoot = new Move("Shoot", 3.4f, 4.5f, 1.4f);
        private static readonly Move Slash = new Move("Slash", 0.5f, 1.5f, 2f);
        private static readonly Move Overhead = new Move("Combo", 0.2f, 1f, 1.6f);
        private static readonly Move Spin = new Move("Combo", 1.1f, 2.2f, 1.6f);
        private static readonly Move Block = new Move("Block", 0.9f, 1.8f, 1.2f);
        private static readonly Move Hit = new Move("Hit", 0.1f, 0.8f, 1.6f);

        private static readonly int Speed = Animator.StringToHash("Speed"), Pace = Animator.StringToHash("Pace"), ActionSpeed = Animator.StringToHash("ActionSpeed");
        private static readonly int Locomotion = Animator.StringToHash("Move"), Dead = Animator.StringToHash("Dead");
        private static readonly int Empty = Animator.StringToHash("Empty"), Aim = Animator.StringToHash("Aim");
        private const int WholeBody = 0, UpperBody = 1;
        private const float Blend = 0.1f, SpeedSmoothing = 0.06f, BackwardsAngle = 100f;
        // How fast the body catches up with where it looks, and the legs with where it goes.
        private const float FacingSharpness = 25f, LegsSharpness = 14f;
        // Meters per second of the clips at the ends of the blend tree.
        private const float TopSpeed = 7f, TopBackSpeed = 4.5f;
        // Without clips for these: small steps to turn in place, and a frozen stride in the air.
        private const float TurnInPlaceDegrees = 60f, TurnInPlaceSpeed = 1.2f, AirSpeed = 3.5f, AirPace = 0.12f;

        [SerializeField] private ClassModel[] models;

        private Fighter fighter;
        private CombatWorld world;
        private Animator animator;
        private Transform model;
        private Transform[] torso;
        private float busyUntil, facing, lastYaw, legs;
        private bool dead, aiming, acting;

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
                acting = aiming = false;
                animator.CrossFadeInFixedTime(dead ? Dead : Locomotion, Blend, WholeBody);
                animator.CrossFadeInFixedTime(Empty, Blend, UpperBody);
            }
            Walk();
            if (dead) return;

            if (acting && Time.time >= busyUntil)
            {
                acting = false;
                animator.CrossFadeInFixedTime(Empty, Blend * 2f, UpperBody);
            }
            bool casts = unit.Cast != null;
            if (casts && !acting)
            {
                if (animator.HasState(UpperBody, Aim))
                {
                    if (!aiming) animator.CrossFadeInFixedTime(Aim, Blend, UpperBody);
                    aiming = true;
                }
                else Play(Spin);
            }
            else if (!casts && aiming)
            {
                aiming = false;
                if (!acting) animator.CrossFadeInFixedTime(Empty, Blend, UpperBody);
            }
        }

        /// <summary>The legs go where the movement does. The chest and the head keep looking where the fighter does.</summary>
        private void Walk()
        {
            float yaw = fighter.Yaw, turned = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / Mathf.Max(Time.deltaTime, 0.0001f);
            lastYaw = yaw;
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * fighter.Velocity;
            float speed = new Vector2(local.x, local.z).magnitude, side = 0f, pace = 1f;
            if (dead) speed = 0f;
            else if (speed > 0.3f)
            {
                side = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(side) > BackwardsAngle)
                {
                    side -= Mathf.Sign(side) * 180f;
                    speed = -speed;
                }
                pace = Mathf.Max(1f, Mathf.Abs(speed) / (speed < 0f ? TopBackSpeed : TopSpeed));
            }
            else if (turned > TurnInPlaceDegrees) speed = TurnInPlaceSpeed;
            if (fighter.Airborne && !dead)
            {
                if (Mathf.Abs(speed) < AirSpeed) speed = AirSpeed;
                pace = AirPace;
            }
            animator.SetFloat(Speed, Mathf.Clamp(speed, -TopBackSpeed, TopSpeed), SpeedSmoothing, Time.deltaTime);
            animator.SetFloat(Pace, pace);

            if (!dead) facing = Mathf.LerpAngle(facing, yaw, Ease(FacingSharpness));
            legs = Mathf.Lerp(legs, side, Ease(LegsSharpness));
            model.rotation = Quaternion.Euler(0f, facing + legs, 0f);
        }

        /// <summary>After the animation, which writes the bones every frame.</summary>
        private void LateUpdate()
        {
            if (animator == null) return;
            if (Mathf.Abs(legs) < 0.5f) return;
            foreach (Transform bone in torso) bone.rotation = Quaternion.AngleAxis(-legs / torso.Length, Vector3.up) * bone.rotation;
        }

        /// <summary>The part of the way to cover this frame, the same with any frame rate.</summary>
        private static float Ease(float sharpness) => 1f - Mathf.Exp(-sharpness * Time.deltaTime);

        private void Show(CombatEvent happened)
        {
            if (dead) return;
            CombatUnit unit = fighter.Unit;
            if (happened.Type == CombatEventType.CastFinished && happened.Source == unit)
            {
                AbilityDefinition ability = unit.Abilities.FirstOrDefault(a => a.Id == happened.Id);
                if (happened.Id == RogueKit.Riposte) Play(Block);
                else if (ability != null && ability.Target == TargetKind.Enemy) Attack(happened.Id == RogueKit.FinalBlow || happened.Id == RogueKit.LaceratingCut);
            }
            else if (happened.Type == CombatEventType.Damage && happened.Source == unit && happened.Id == CombatRules.AutoAttackId)
            {
                if (!acting && !aiming) Attack(strong: false);
            }
            else if (happened.Type == CombatEventType.Damage && happened.Target == unit && happened.Critical && !happened.Periodic && !acting && !aiming) Play(Hit);
        }

        private void Attack(bool strong)
        {
            if (animator.HasState(UpperBody, Shoot.State)) Play(Shoot);
            else Play(strong ? Overhead : Slash);
        }

        private void Play(Move move)
        {
            if (!animator.HasState(UpperBody, move.State)) return;
            acting = true;
            aiming = false;
            busyUntil = Time.time + move.Seconds;
            animator.SetFloat(ActionSpeed, move.Speed);
            animator.CrossFadeInFixedTime(move.State, Blend, UpperBody, move.From);
        }
    }
}
