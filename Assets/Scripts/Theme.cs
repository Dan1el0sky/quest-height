using UnityEngine;

namespace QuestHeight
{
    // Design tokens. Values follow the UNSLOP graphite ramp: quiet neutral chrome,
    // one tape-measure amber accent used only for the ring, the active marker and the height line.
    public static class Theme
    {
        static Color Hex(string hex, float a = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            c.a = a;
            return c;
        }

        public static readonly Color Card = Hex("#141415", 0.90f);      // panel surface, slightly see-through
        public static readonly Color Raised = Hex("#232325", 0.95f);    // keycaps, bars
        public static readonly Color Hairline = Hex("#ededed", 0.10f);
        public static readonly Color Text = Hex("#ededed");
        public static readonly Color TextSecondary = Hex("#a1a1a6");
        public static readonly Color TextMuted = Hex("#85858b");
        public static readonly Color Accent = Hex("#f2b84b");
        public static readonly Color OnAccent = Hex("#141415");

        // Mirror is kept very light so the room stays visible through it.
        public static readonly Color GlassFill = Hex("#ededed", 0.035f);
        public static readonly Color GlassFrame = Hex("#ededed", 0.18f);
        public static readonly Color Tracked = Hex("#ededed", 0.95f);
        public static readonly Color Estimated = Hex("#ededed", 0.38f);

        public static Color With(Color c, float a) { c.a = a; return c; }

        // Sizes in metres. Text is sized by em height; at ~0.9 m, 0.024 m is about 1.5 degrees.
        public const float FontLabel = 0.018f;
        public const float FontBody = 0.024f;
        public const float FontTitle = 0.034f;
        public const float FontFigure = 0.115f;

        // Timing in seconds.
        public const float HoldSeconds = 1.5f;
        public const float Fast = 0.16f;
        public const float Enter = 0.40f;
    }

    // cubic-bezier(0.22, 1, 0.36, 1): the one easing curve used everywhere.
    public static class Ease
    {
        const float X1 = 0.22f, Y1 = 1f, X2 = 0.36f, Y2 = 1f;

        static float Bez(float a, float b, float t)
        {
            float u = 1f - t;
            return 3f * u * u * t * a + 3f * u * t * t * b + t * t * t;
        }

        static float BezDeriv(float a, float b, float t)
        {
            float u = 1f - t;
            return 3f * u * u * a + 6f * u * t * (b - a) + 3f * t * t * (1f - b);
        }

        public static float Out(float x)
        {
            x = Mathf.Clamp01(x);
            float t = x;
            for (int i = 0; i < 6; i++)
            {
                float err = Bez(X1, X2, t) - x;
                float d = BezDeriv(X1, X2, t);
                if (Mathf.Abs(d) < 1e-5f) break;
                t = Mathf.Clamp01(t - err / d);
            }
            return Bez(Y1, Y2, t);
        }

        // Frame-rate independent smoothing toward a target.
        public static float Follow(float current, float target, float seconds, float dt)
        {
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-dt / Mathf.Max(0.0001f, seconds)));
        }
    }
}
