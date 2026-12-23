using GuardianOfDawn.Audio;
using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Hồi máu toàn quân (MassHeal) as the player sees it: under every healed squad a green ring spreads on the
    // ground, a soft green glow rises from each soldier and little plus signs float up and fade. A light chime
    // plays once. Presentation only.
    public static class MassHealVisual
    {
        private static Sprite plus;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            MassHeal.Healed -= OnHealed;
            MassHeal.Healed += OnHealed;
        }

        private static void OnHealed(MassHeal heal, IReadOnlyList<Squad> squads)
        {
            Color green = MassHeal.HealColor;
            foreach (Squad squad in squads)
            {
                if (squad == null) continue;
                Vector2 at = squad.transform.position;
                FxRing.Spawn(new FxRing.Spec
                {
                    center = at, startRadius = 0.15f, endRadius = 1.3f, duration = 0.6f, width = 0.12f,
                    color = green, ripples = 8, rippleSize = 0.05f, order = SortOrder.Tracer - 1,
                });
                FxRing.Spawn(new FxRing.Spec
                {
                    center = at, startRadius = 0.1f, endRadius = 0.9f, duration = 0.5f, delay = 0.15f, width = 0.07f,
                    color = Color.white, order = SortOrder.Tracer - 1,
                });
                foreach (Soldier soldier in squad.GetComponentsInChildren<Soldier>())
                {
                    Vector2 body = (Vector2)soldier.transform.position + Vector2.up * 0.25f;
                    FxParticle.Spawn(new FxParticle.Spec
                    {
                        sprite = FxShapes.SoftDot, position = body, velocity = Vector2.up * 0.3f, lifetime = 0.8f,
                        startScale = 0.25f, endScale = 0.6f, color = new Color(green.r, green.g, green.b, 0.55f),
                        fadeIn = 0.15f, fadeOutFrom = 0.4f, order = SortOrder.Tracer,
                    });
                    for (int i = 0; i < 3; i++)
                    {
                        FxParticle.Spawn(new FxParticle.Spec
                        {
                            sprite = Plus, position = body + new Vector2(Random.Range(-0.18f, 0.18f), Random.Range(-0.05f, 0.1f)),
                            velocity = new Vector2(Random.Range(-0.15f, 0.15f), Random.Range(0.7f, 1.1f)), drag = 0.8f,
                            delay = i * 0.12f + Random.Range(0f, 0.08f), lifetime = 0.9f, startScale = 0.16f, endScale = 0.1f,
                            color = i == 1 ? Color.white : green, fadeIn = 0.1f, fadeOutFrom = 0.5f, order = SortOrder.Tracer + 2,
                        });
                    }
                }
            }
            AudioLibrary sounds = AudioLibrary.Instance;
            if (sounds != null && squads.Count > 0 && squads[0] != null)
            {
                Sfx.PlayAt(sounds.BuildDone, squads[0].transform.position, sounds.BuildVolume);
            }
        }

        // A white plus sign with soft edges, 1 world unit across. Tint it.
        private static Sprite Plus
        {
            get
            {
                if (plus != null) return plus;
                const int size = 48;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / size * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                    // Two bars, each a third of the width thick, with a soft edge.
                    float bar = Mathf.Max(Mathf.Min(1f - dx, (0.3f - dy) / 0.08f), Mathf.Min(1f - dy, (0.3f - dx) / 0.08f));
                    float a = Mathf.Clamp01(bar / 0.08f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                return plus = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            }
        }
    }
}
