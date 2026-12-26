using FourPillars.Match;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>Simple shape with the color of its class, or of the hound. It goes away with the real models.</summary>
    public sealed class PlaceholderModel : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private Fighter fighter;
        private Vector3 standing;

        private void Start()
        {
            standing = transform.localPosition;
            fighter = GetComponentInParent<Fighter>();
            if (fighter == null || fighter.Unit == null) return;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, fighter.Unit.Owner != null ? (Color)new Color32(0x7C, 0x8C, 0x7E, 0xFF) : ColorOf(fighter.Unit.Class.Id));
            foreach (Renderer part in GetComponentsInChildren<Renderer>()) part.SetPropertyBlock(block);
        }

        /// <summary>The dead lie down.</summary>
        private void LateUpdate()
        {
            if (fighter == null || fighter.Unit == null) return;
            bool dead = fighter.Unit.IsDead;
            transform.localRotation = dead ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            transform.localPosition = dead ? standing + Vector3.up * 0.4f : standing;
        }

        // From each class page.
        private static Color ColorOf(string classId)
        {
            switch (classId)
            {
                case "cazador": return new Color32(0x6F, 0xA8, 0x5B, 0xFF);
                case "picaro": return new Color32(0x5B, 0x4B, 0x8A, 0xFF);
                default: return Color.gray;
            }
        }
    }
}
