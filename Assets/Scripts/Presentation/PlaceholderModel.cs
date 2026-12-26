using FourPillars.Match;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>Capsule with the color of its class. It goes away with the real models.</summary>
    public sealed class PlaceholderModel : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private void Start()
        {
            Fighter fighter = GetComponentInParent<Fighter>();
            if (fighter == null || fighter.Unit == null) return;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, ColorOf(fighter.Unit.Class.Id));
            foreach (Renderer part in GetComponentsInChildren<Renderer>()) part.SetPropertyBlock(block);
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
