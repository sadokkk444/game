using UnityEngine;

namespace Game.Map
{
    // Small trading boats on the open sea. All parts share the prop material.
    public sealed partial class PropMesh
    {
        // The cloth and rigging are two-sided. Keep the faces flat on the planked hull.
        private void Panel(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color color)
        {
            var normal = Vector3.Cross(b - a, d - a).normalized;
            if (normal.sqrMagnitude < 0.1f) normal = Vector3.Cross(d - a, e - a).normalized;
            void Face(Vector3 x, Vector3 y, Vector3 z)
            {
                if (x == y || y == z || z == x) return;
                Tri(x, y, z, normal, normal, normal, color, color, color, normal);
                Tri(x, z, y, -normal, -normal, -normal, color, color, color, -normal);
            }
            Face(a, b, d);
            Face(a, d, e);
        }

        /// <summary>Two strips of foam that open behind a boat, lying on the water.</summary>
        public void Wake(float x, float z, float heading, float scale)
        {
            var rotation = Quaternion.Euler(0, heading, 0);
            var foam = new Color(0.62f, 0.86f, 0.92f, 0.5f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 P(float back, float side) => new Vector3(x, MapDressing.SeaLevel + 0.004f, z) + rotation * new Vector3(0.30f - back, 0, side * s) * scale;
                Tri(P(0, 0.02f), P(0.42f, 0.085f), P(0.38f, 0.125f), Vector3.up, Vector3.up, Vector3.up, foam, foam, foam, Vector3.up);
                Tri(P(0.42f, 0.085f), P(0.38f, 0.125f), P(0.95f, 0.24f), Vector3.up, Vector3.up, Vector3.up, foam, foam, foam, Vector3.up);
            }
        }

        public void Boat(float x, float z, float heading, float scale)
        {
            Color wood = new(0.39f, 0.184f, 0.093f, 0.5f), gold = new(0.92f, 0.58f, 0.22f, 0.5f);
            Color canvas = new(1f, 0.94f, 0.78f, 0.5f), red = new(0.86f, 0.13f, 0.042f, 0.5f);
            var rotation = Quaternion.Euler(0, heading, 0);
            Vector3 P(float u, float y, float v = 0) =>
                new Vector3(x, MapDressing.SeaLevel, z) + rotation * new Vector3(u, y, v) * scale;
            void Rod(Vector3 start, Vector3 end, float radius, Color tint)
            {
                var axis = Quaternion.LookRotation(end - start);
                Vector3 Edge(int i) => axis * (Quaternion.Euler(0, 0, i * 120) * Vector3.right) * (radius * scale);
                for (int i = 0; i < 3; i++)
                    Panel(start + Edge(i), end + Edge(i), end + Edge(i + 1), start + Edge(i + 1), tint);
            }

            // Taper both ends, lift the bow, and lay a brass rubbing strip under the gunwale.
            Vector3 Hull(float u, float side, float height)
            {
                float beam = (1 - u * u) * (0.095f - 0.022f * u);
                return P(u * 0.34f, -0.017f + (0.092f + 0.045f * u * u) * height, side * beam * (0.56f + height * 0.44f));
            }
            for (int i = 0; i < 8; i++)
            {
                float a = (i - 4) / 4f, b = (i - 3) / 4f;
                Panel(Hull(a, -1, 1), Hull(a, 1, 1), Hull(b, 1, 1), Hull(b, -1, 1), Tone(wood, 1.42f));
                for (int s = -1; s <= 1; s += 2)
                {
                    Panel(Hull(a, s, 0), Hull(b, s, 0), Hull(b, s, 1), Hull(a, s, 1), wood);
                    Rod(Hull(a, s, 1), Hull(b, s, 1), 0.006f, gold);
                    Rod(Hull(a, s, 0.41f), Hull(b, s, 0.41f), 0.003f, Tone(gold, 0.84f));
                    if (i >= 1 && i <= 6)
                    {
                        float x0 = Mathf.Lerp(a, b, 0.34f), x1 = Mathf.Lerp(a, b, 0.68f);
                        Panel(Hull(x0, s * 1.03f, 0.62f), Hull(x1, s * 1.03f, 0.62f),
                              Hull(x1, s * 1.03f, 0.85f), Hull(x0, s * 1.03f, 0.85f), gold);
                    }
                }
            }
            Rod(P(0, 0.07f), P(0, 0.53f), 0.010f, wood);
            Rod(P(0.21f, 0.075f), P(0.42f, 0.145f), 0.008f, wood);
            Rod(P(0.41f, 0.14f), P(0, 0.48f), 0.0028f, wood);
            Rod(P(-0.307f, 0.113f), P(0, 0.48f), 0.0028f, wood);
            Rod(P(-0.259f, 0.136f), P(0.03f, 0.132f), 0.006f, wood);
            Panel(P(0, 0.53f), P(-0.15f, 0.496f), P(-0.08f, 0.486f), P(0, 0.472f), red);
            // Billowed mainsail and jib. Shape the panels along both the leech and foot.
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 Sail(int i, int j)
                {
                    float u = i / 5f, v = j / 5f;
                    float width = s < 0 ? 0.25f : 0.285f;
                    float billow = Mathf.Sin(u * Mathf.PI) * Mathf.Sqrt(1 - v);
                    return P(s * (0.014f + width * u * (1 - v)), 0.15f + v * (s < 0 ? 0.315f : 0.271f)
                        + 0.018f * u * (1 - v) - 0.016f * billow, -0.085f * billow + s * u * (1 - v) * 0.036f);
                }
                for (int i = 0; i < 5; i++)
                for (int j = 0; j < 5; j++)
                    Panel(Sail(i, j), Sail(i + 1, j), Sail(i + 1, j + 1), Sail(i, j + 1),
                        j == 0 ? Tone(gold, 1.12f) : Tone(canvas, i % 2 == 0 ? 0.94f : 1f));
            }
        }
    }
}
