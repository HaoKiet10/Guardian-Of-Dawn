using UnityEngine;

namespace GuardianOfDawn
{
    // Sorting orders of a map scene, lowest first. Units and towers sort by their feet: lower on screen draws on top.
    public static class SortOrder
    {
        public const int Background = -10000;
        public const int Plots = -9990;
        // Mist down in a chasm: over the painted ground, under the wall art and the night tint.
        public const int Mist = -9985;
        // Cloud shadows sliding over the ground: over the painted plots, under the mist.
        public const int CloudShadow = -9986;
        public const int Wall = -9980;
        public const int NightTint = -9970;
        public const int GroundMarker = -9960;
        public const int Tracer = 9000;
        // Falling snow: over units and towers, under their health bars.
        public const int Weather = 9050;
        public const int HealthBar = 9100;

        public static int ForY(float y) => -Mathf.RoundToInt(y * 100f);
    }
}
