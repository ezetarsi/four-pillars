using System.Collections.Generic;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>Discs for the traps on the floor and for the ability being aimed. Seba's effects replace them.</summary>
    public sealed class GroundMarkers : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color Own = new Color32(0x1F, 0x8A, 0x8C, 0xFF), Enemy = new Color32(0xFF, 0x7A, 0x5C, 0xFF), Blocked = new Color32(0x3A, 0x40, 0x58, 0xFF);

        [SerializeField] private PracticeSetup match;
        [SerializeField] private Renderer discPrefab;

        private readonly List<Renderer> discs = new List<Renderer>();
        private MaterialPropertyBlock block;

        private void Awake() => block = new MaterialPropertyBlock();

        private void LateUpdate()
        {
            if (match.Player == null) return;
            int used = 0;
            CombatUnit me = match.Player.Fighter.Unit;
            foreach (Zone zone in match.World.Zones)
                Show(used++, zone.Position, zone.Radius, zone.Owner.Team == me.Team ? Own : Enemy);

            AbilityDefinition aiming = match.Player.Aiming;
            if (aiming != null)
            {
                float radius = me.Number(aiming, BalanceKeys.Radius);
                bool reaches = match.World.CanUse(me, aiming, point: match.Player.AimPoint) != CastResult.OutOfRange;
                Show(used++, match.Player.AimPoint, radius > 0f ? radius : HunterKit.FrostTrapRadius, reaches ? Own : Blocked);
            }
            for (int i = used; i < discs.Count; i++) discs[i].enabled = false;
        }

        private void Show(int index, Vector3 position, float radius, Color color)
        {
            if (index == discs.Count) discs.Add(Instantiate(discPrefab, transform));
            Renderer disc = discs[index];
            disc.enabled = true;
            disc.transform.position = position + Vector3.up * 0.02f;
            disc.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            block.SetColor(BaseColor, color);
            disc.SetPropertyBlock(block);
        }
    }
}
