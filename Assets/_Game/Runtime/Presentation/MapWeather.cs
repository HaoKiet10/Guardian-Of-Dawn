using UnityEngine;

namespace GuardianOfDawn
{
    // Ambient weather of a map, presentation only: a breeze over open ground, snow falling over the whole map and slow mist down in the
    // chasm. Three looping particle systems for the snow (far, middle, near flakes) and one per mist zone, all
    // made here at start so the scene only stores the numbers. Runs on unscaled time: the weather keeps its calm
    // pace when the game is sped up, and keeps drifting behind the pause menu.
    public class MapWeather : MonoBehaviour
    {
        [SerializeField] private Vector2 mapSize = new Vector2(20f, 12f);
        [SerializeField] private bool snow = true;
        // A gentle breeze over open ground: cloud shadows drifting by, dry leaves and pollen carried on the wind.
        [SerializeField] private bool breeze;
        // Areas of open chasm (units) the mist stays in, clear of bridges and cliff tops.
        [SerializeField] private Rect[] mistZones = new Rect[0];
        [SerializeField] private Color snowColor = Color.white;
        [SerializeField] private Color mistColor = new Color32(0xcf, 0xdc, 0xee, 0xff);
        // Opacity of a wisp at its fullest.
        [SerializeField, Range(0f, 1f)] private float mistAlpha = 0.34f;

        // Flake size (units), fall speed, drift to the left (units per second), opacity and flakes alive.
        private static readonly (float size, float fall, float drift, float alpha, int count)[] SnowLayers =
        {
            (0.05f, 0.36f, 0.10f, 0.55f, 60),
            (0.075f, 0.55f, 0.16f, 0.75f, 50),
            (0.11f, 0.82f, 0.25f, 0.9f, 40),
        };

        private Material material;

        public int AliveParticles
        {
            get
            {
                int alive = 0;
                foreach (ParticleSystem system in GetComponentsInChildren<ParticleSystem>()) alive += system.particleCount;
                return alive;
            }
        }

        private void Start()
        {
            this.material = new Material(FxShapes.LineMaterial) { mainTexture = FxShapes.SoftDot.texture };
            if (this.snow || this.breeze) BuildFrame();
            if (this.snow)
            {
                for (int i = 0; i < SnowLayers.Length; i++) BuildSnow(i);
            }
            if (this.breeze)
            {
                BuildCloudShadows();
                BuildLeaves();
                BuildPollen();
            }
            foreach (Rect zone in this.mistZones) BuildMist(zone);
        }

        private void OnDestroy()
        {
            if (this.material != null) Destroy(this.material);
        }

        // Snow shows only inside the map's frame, not over the dark margin round it.
        private void BuildFrame()
        {
            var go = new GameObject("Snow Frame");
            go.transform.SetParent(this.transform, false);
            go.transform.position = new Vector3(0f, this.mapSize.y * 0.5f, 0f);
            go.transform.localScale = new Vector3(this.mapSize.x, this.mapSize.y, 1f);
            go.AddComponent<SpriteMask>().sprite = FxShapes.Square;
        }

        private void BuildSnow(int index)
        {
            var layer = SnowLayers[index];
            float height = this.mapSize.y + 0.6f;
            float lifetime = height / layer.fall;
            // Flakes slide left as they fall, so the line they start from reaches past the right edge.
            float reach = layer.drift * lifetime;
            float width = this.mapSize.x + reach;

            ParticleSystem system = NewSystem("Snow " + index, new Vector3(width * 0.5f, this.mapSize.y + 0.3f, 0f), SortOrder.Weather);
            var main = system.main;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(layer.size * 0.8f, layer.size * 1.2f);
            main.startColor = new Color(this.snowColor.r, this.snowColor.g, this.snowColor.b, layer.alpha);
            main.maxParticles = layer.count * 2;

            var emission = system.emission;
            emission.rateOverTime = layer.count / lifetime;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(width, 0.1f, 0f);

            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            // All three axes in the same curve mode, or Unity logs curve errors.
            velocity.x = new ParticleSystem.MinMaxCurve(-layer.drift * 1.3f, -layer.drift * 0.7f);
            velocity.y = new ParticleSystem.MinMaxCurve(-layer.fall * 1.1f, -layer.fall * 0.9f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            // A gentle sway, wider for the near flakes.
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.06f + 0.04f * index;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.2f;

            system.GetComponent<ParticleSystemRenderer>().maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            system.Play();
        }

        // Wide soft shadows of clouds sliding slowly over the ground, under units and towers.
        private void BuildCloudShadows()
        {
            const float lifetime = 48f;
            const float speed = 0.5f;
            float reach = speed * lifetime;
            ParticleSystem system = NewSystem("Cloud Shadows", new Vector3(this.mapSize.x * 0.5f - reach * 0.5f - 6f, this.mapSize.y * 0.5f, 0f), SortOrder.CloudShadow);
            var main = system.main;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSizeZ = 1f;
            main.startColor = new Color(0.04f, 0.07f, 0.1f, 0.16f);
            main.maxParticles = 12;

            var emission = system.emission;
            emission.rateOverTime = 5f / lifetime * 2f;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2f, this.mapSize.y, 0f);

            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(speed * 0.8f, speed * 1.2f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            FadeInOut(system, 0.16f, 0.2f);
            system.GetComponent<ParticleSystemRenderer>().maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            system.Play();
        }

        // A few dry leaves tumbling across on the wind, riding a slow gust that comes and goes.
        private void BuildLeaves()
        {
            const float lifetime = 16f;
            ParticleSystem system = NewSystem("Leaves", new Vector3(-0.5f, this.mapSize.y * 0.5f, 0f), SortOrder.Weather);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.8f, lifetime * 1.2f);
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.1f, 0.17f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.05f, 0.08f);
            main.startSizeZ = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color32(0x9c, 0x7a, 0x3c, 0xd0), new Color32(0x6e, 0x7a, 0x34, 0xd0));
            main.maxParticles = 20;

            var emission = system.emission;
            emission.rateOverTime = 0.45f;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.5f, this.mapSize.y, 0f);

            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(1.0f, 1.7f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.25f, 0.1f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.3f;

            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);

            FadeInOut(system, 0.1f, 0.15f);
            system.GetComponent<ParticleSystemRenderer>().maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            system.Play();
        }

        // Tiny warm specks of pollen and dust hanging in the air, wandering lazily and twinkling.
        private void BuildPollen()
        {
            const float lifetime = 9f;
            ParticleSystem system = NewSystem("Pollen", new Vector3(this.mapSize.x * 0.5f, this.mapSize.y * 0.5f, 0f), SortOrder.Weather);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime * 1.3f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.075f);
            main.startColor = new Color(1f, 0.93f, 0.62f, 0.8f);
            main.maxParticles = 70;

            var emission = system.emission;
            emission.rateOverTime = 45f / lifetime;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(this.mapSize.x, this.mapSize.y, 0f);

            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.0f, 0.1f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.5f;
            noise.scrollSpeed = 0.4f;

            FadeInOut(system, 0.3f, 0.3f);
            system.GetComponent<ParticleSystemRenderer>().maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            system.Play();
        }

        // Fades particles in over the first share of their life and out over the last, so none pops in or out.
        private static void FadeInOut(ParticleSystem system, float fadeIn, float fadeOut)
        {
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn),
                    new GradientAlphaKey(1f, 1f - fadeOut), new GradientAlphaKey(0f, 1f),
                });
            fade.color = gradient;
        }

        private void BuildMist(Rect zone)
        {
            ParticleSystem system = NewSystem("Mist", zone.center, SortOrder.Mist);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(11f, 17f);
            main.startSpeed = 0f;
            main.startSize3D = true;
            // Wide, flat wisps.
            main.startSizeX = new ParticleSystem.MinMaxCurve(1.5f, 2.4f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startSizeZ = 1f;
            main.startColor = this.mistColor;
            main.maxParticles = 32;

            // About one wisp alive per 0.8 square units, never fewer than three.
            float alive = Mathf.Max(3f, zone.width * zone.height / 0.8f);
            var emission = system.emission;
            emission.rateOverTime = alive / 14f;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(zone.width, zone.height, 0f);

            // Drifting slowly along the chasm and a little sideways.
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.05f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.04f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            // Each wisp swells in and thins out, so none pops in or out of sight.
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(this.mistAlpha, 0.3f),
                    new GradientAlphaKey(this.mistAlpha, 0.65f), new GradientAlphaKey(0f, 1f),
                });
            fade.color = gradient;

            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.25f));
            system.Play();
        }

        // A looping system that starts already filled, as if the weather had been going for a while.
        private ParticleSystem NewSystem(string name, Vector3 position, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(this.transform, false);
            go.transform.position = position;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = this.material;
            renderer.sortingOrder = order;
            return system;
        }
    }
}
