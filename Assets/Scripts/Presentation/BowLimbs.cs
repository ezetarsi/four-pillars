using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>
    /// Bends the limbs of a bow when its string goes back. The string never gets longer, so the tips come back and closer.
    /// The mesh has the bow along its y axis and shoots to +z.
    /// </summary>
    public sealed class BowLimbs
    {
        private const int Steps = 16, Guesses = 14;
        // The handle does not bend. The rest of the limb does, up to this at the tip.
        private const float Riser = 0.09f, MaxBend = 100f;
        // After the shot the limbs tremble a moment.
        private const float TrembleSeconds = 0.25f, TrembleTurns = 3f, TrembleSize = 0.02f;

        private readonly Mesh mesh;
        private readonly LineRenderer bowstring;
        private readonly Vector3[] restPoints, restNormals, points, normals;
        private readonly float top, rest, handle;
        // Up and forward of the limb, from the riser to the tip.
        private readonly Vector2[] line = new Vector2[Steps + 1];
        private float drawn = float.NaN, bend, releasedAt = float.MinValue;

        public BowLimbs(MeshFilter bow, LineRenderer bowstring)
        {
            this.bowstring = bowstring;
            // A copy of its own: the other bows do not bend with this one.
            mesh = bow.mesh;
            mesh.MarkDynamic();
            restPoints = mesh.vertices;
            restNormals = mesh.normals;
            points = new Vector3[restPoints.Length];
            normals = new Vector3[restPoints.Length];
            Vector3 tip = bowstring.GetPosition(0);
            top = tip.y;
            rest = -tip.z;
            handle = mesh.bounds.max.z / 2f;
        }

        public void Destroy() => Object.Destroy(mesh);

        public void Release() => releasedAt = Time.time;

        /// <param name="back">Meters from the handle to the middle of the string.</param>
        public void Draw(float back)
        {
            float since = (Time.time - releasedAt) / TrembleSeconds;
            if (since < 1f && back <= rest) back = rest + TrembleSize * (1f - since) * Mathf.Sin(since * TrembleTurns * 2f * Mathf.PI);
            if (Mathf.Approximately(back, drawn)) return;
            drawn = back;

            // More bend brings the tip closer to the hand: looks for the one that keeps the length of the string.
            float least = 0f, most = MaxBend;
            for (int i = 0; i < Guesses; i++)
            {
                bend = (least + most) / 2f;
                Trace();
                if (Vector2.Distance(line[Steps], new Vector2(0f, -back)) > top) least = bend;
                else most = bend;
            }
            if (back <= rest)
            {
                bend = 0f;
                Trace();
            }

            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = restPoints[i], n = restNormals[i];
                float half = p.y < 0f ? -1f : 1f, along = Mathf.Clamp01((p.y * half - Riser) / (top - Riser));
                float turn = along * bend * Mathf.Deg2Rad, sin = Mathf.Sin(turn), cos = Mathf.Cos(turn);
                float step = along * Steps;
                int from = Mathf.Min((int)step, Steps - 1);
                Vector2 center = Vector2.Lerp(line[from], line[from + 1], step - from);
                float up = p.y * half - Mathf.Lerp(Riser, top, along), front = p.z - Middle(along);
                points[i] = new Vector3(p.x, half * (center.x + up * cos + front * sin), center.y - up * sin + front * cos);
                float normalUp = n.y * half;
                normals[i] = new Vector3(n.x, half * (normalUp * cos + n.z * sin), -normalUp * sin + n.z * cos);
            }
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            Vector2 end = line[Steps];
            bowstring.SetPosition(0, new Vector3(0f, end.x, end.y));
            bowstring.SetPosition(1, new Vector3(0f, 0f, -back));
            bowstring.SetPosition(2, new Vector3(0f, -end.x, end.y));
        }

        /// <summary>Where the limb is at rest, from the riser (0) to the tip (1), where the string goes.</summary>
        private float Middle(float along) => Mathf.Lerp(handle, -rest, along * along);

        private void Trace()
        {
            line[0] = new Vector2(Riser, Middle(0f));
            for (int i = 1; i <= Steps; i++)
            {
                float before = (i - 1f) / Steps, now = (float)i / Steps, turn = (before + now) / 2f * bend * Mathf.Deg2Rad;
                float up = (top - Riser) / Steps, front = Middle(now) - Middle(before);
                line[i] = line[i - 1] + new Vector2(up * Mathf.Cos(turn) + front * Mathf.Sin(turn), front * Mathf.Cos(turn) - up * Mathf.Sin(turn));
            }
        }
    }
}
