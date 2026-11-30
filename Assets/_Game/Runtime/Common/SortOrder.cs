using UnityEngine;

namespace GuardianOfDawn
{
    // Sorting orders of a map scene, lowest first. Units and towers sort by their feet: lower on screen draws on top.
    public static class SortOrder
    {
        public const int Background = -10000;
        public const int Plots = -9990;
        public const int Wall = -9980;
        public const int NightTint = -9970;
        public const int GroundMarker = -9960;
        public const int Tracer = 9000;
        public const int HealthBar = 9100;

        public static int ForY(float y) => -Mathf.RoundToInt(y * 100f);
    }
}
