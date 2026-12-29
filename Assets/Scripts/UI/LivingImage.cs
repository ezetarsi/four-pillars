using System;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Picture that breathes and whose loose parts, like a cape or a tail, sway in the wind.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LivingImage : MaskableGraphic
    {
        private const int Columns = 24, Rows = 32;
        private const float BreathSpeed = 1.7f, BreathSize = 0.007f;

        /// <summary>Loose part, in the coordinates of the picture: from 0 to 1, and Y goes up.</summary>
        [Serializable]
        public struct Loose
        {
            public Vector2 Center;
            public float Radius;
            /// <summary>How far it goes, as a part of the height of the picture.</summary>
            public Vector2 Sway;
            public float Speed;
        }

        private Sprite sprite;
        private Loose[] parts = new Loose[0];

        public override Texture mainTexture => sprite != null ? sprite.texture : s_WhiteTexture;

        public void Show(Sprite picture, Loose[] looseParts)
        {
            sprite = picture;
            parts = looseParts;
            SetAllDirty();
        }

        private void Update() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            for (int row = 0; row <= Rows; row++)
            {
                for (int column = 0; column <= Columns; column++)
                {
                    var at = new Vector2(column / (float)Columns, row / (float)Rows);
                    Vector2 moved = Vector2.Scale(at, rect.size) + MoveAt(at) * rect.height;
                    mesh.AddVert(rect.min + moved, color, at);
                }
            }
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    int corner = row * (Columns + 1) + column, above = corner + Columns + 1;
                    mesh.AddTriangle(corner, above, above + 1);
                    mesh.AddTriangle(above + 1, corner + 1, corner);
                }
            }
        }

        private Vector2 MoveAt(Vector2 at)
        {
            float time = Time.unscaledTime;
            // The feet stay on the ground.
            Vector2 move = Vector2.up * (Mathf.Sin(time * BreathSpeed) * BreathSize * Mathf.SmoothStep(0f, 1f, at.y * 1.6f));
            foreach (Loose part in parts)
            {
                float distance = Vector2.Distance(at, part.Center) / part.Radius;
                if (distance >= 1f) continue;
                // The far side of the cloth goes a little late, so it waves instead of sliding.
                float wave = Mathf.Sin(time * part.Speed - distance * 1.5f + part.Center.x * 9f);
                move += part.Sway * (wave * Mathf.SmoothStep(1f, 0f, distance));
            }
            return move;
        }
    }
}
