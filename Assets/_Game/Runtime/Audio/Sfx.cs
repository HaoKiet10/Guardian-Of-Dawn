using UnityEngine;

namespace GuardianOfDawn.Audio
{
    // Plays short game sounds (structures, impacts) from a small pool of 2D sources, made on first use
    // in each scene. A world position pans the sound left or right by where it is on screen.
    // Rapid repeats of one clip are kept in check: a clip can't restart within minInterval, and only
    // maxVoicesPerClip copies of it ring at once, so ten machine guns don't turn into noise. Each play
    // shifts the pitch slightly so repeated shots don't sound identical.
    public static class Sfx
    {
        public static void Play(AudioClip clip, float volume = 1f)
        {
            if (clip == null || !Application.isPlaying) return;
            SfxPlayer.Get().Play(clip, volume, 0f);
        }

        public static void PlayAt(AudioClip clip, Vector3 worldPosition, float volume = 1f)
        {
            if (clip == null || !Application.isPlaying) return;
            SfxPlayer.Get().Play(clip, volume, PanFor(worldPosition));
        }

        // -0.6 at the left edge of the screen, +0.6 at the right; centred when there is no camera.
        private static float PanFor(Vector3 worldPosition)
        {
            Camera camera = Camera.main;
            if (camera == null) return 0f;
            float x = camera.WorldToViewportPoint(worldPosition).x;
            return Mathf.Clamp(x * 2f - 1f, -1f, 1f) * 0.6f;
        }
    }
}
