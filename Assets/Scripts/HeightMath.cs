using UnityEngine;

namespace QuestHeight
{
    public static class HeightMath
    {
        // Height is purely vertical. X and Z are ignored, so it does not matter how far from
        // the user the floor sample was taken, as long as the ground is level.
        public static float Height(float floorY, float headY) { return headY - floorY; }

        public static bool Plausible(float meters) { return meters >= 0.5f && meters <= 2.4f; }

        public static string Centimeters(float meters)
        {
            return (meters * 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        public static string FeetInches(float meters)
        {
            // One format: feet and inches to one decimal, carrying 12.0 into the next foot.
            float totalInches = Mathf.Round(meters / 0.0254f * 10f) / 10f;
            int feet = Mathf.FloorToInt(totalInches / 12f);
            float inches = totalInches - feet * 12f;
            return feet + " ft " + inches.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " in";
        }
    }
}
