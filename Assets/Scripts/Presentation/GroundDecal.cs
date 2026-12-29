using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>A drawing of GroundDecal.shader on the floor. It opens with a small jump when it appears.</summary>
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class GroundDecal : MonoBehaviour
    {
        // Enough for the steps of the arena, not for the knees of whoever stands on it.
        private const float Height = 0.7f;
        private const float OpenSeconds = 0.18f, OpenScale = 1.35f;

        private static readonly int ColorId = Shader.PropertyToID("_Color"), AccentId = Shader.PropertyToID("_Accent"), AlphaId = Shader.PropertyToID("_Alpha");

        [Tooltip("Where the texture has its outer ring, from the center (0) to the edge (1).")]
        [SerializeField] private float ringAt = 0.9f;

        private MeshRenderer view;
        private MaterialPropertyBlock block;
        private float openedAt;

        public bool IsShown => view != null && view.enabled;

        private void Awake()
        {
            view = GetComponent<MeshRenderer>();
            view.enabled = false;
            block = new MaterialPropertyBlock();
        }

        /// <summary>Call it every frame while it is there.</summary>
        /// <param name="radius">Of the outer ring, in meters.</param>
        public void Show(Vector3 position, float radius)
        {
            if (!view.enabled) Open();
            float open = Mathf.SmoothStep(0f, 1f, (Time.time - openedAt) / OpenSeconds);
            float size = 2f * radius / ringAt * Mathf.Lerp(OpenScale, 1f, open);
            transform.SetPositionAndRotation(position, Quaternion.identity);
            transform.localScale = new Vector3(size, Height, size);
            block.SetFloat(AlphaId, open);
            view.SetPropertyBlock(block);
        }

        /// <summary>Opens again, for something else.</summary>
        public void Open()
        {
            openedAt = Time.time;
            view.enabled = true;
        }

        public void Tint(Color color, Color accent)
        {
            block.SetColor(ColorId, color);
            block.SetColor(AccentId, accent);
        }

        public void Hide() => view.enabled = false;
    }
}
