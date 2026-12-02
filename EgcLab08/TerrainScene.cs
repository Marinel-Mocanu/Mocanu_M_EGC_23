using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Egc.Teme;


public sealed class TerrainScene : Scene
{
    private const string JumpTimeAction = "teren: salt +6 ore (Tween)";
    private const string NewTerrainAction = "teren: generează teren nou";
    private const string ToggleBeaconAction = "teren: felinar punctiform on/off (Tween)";

    private const int GridCells = 120;
    private const float TerrainSize = 15.0f;
    private const float SunOrbitRadius = 9.8f;
    private const float DayDurationSeconds = 45.0f; // o zi completa = 45 s de joc

    private Material _terrainMaterial = null!;
    private Material _propMaterial = null!;

    private Mesh _terrainMesh = null!;
    private SceneObject _terrainObj = null!;
    private SceneObject _sunSphere = null!;
    private SceneObject _observatoryLens = null!;
    private SceneObject _observatoryPillar = null!;
    private SceneObject _beaconBulb = null!;

    private int _seed = 42;
    private float _lastWaterLevel = -0.05f;

    // Timpul zilei in [0, 1): 0.00 = 00:00, 0.25 = 06:00 (rasarit), 0.50 = 12:00 (amiaza), 0.75 = 18:00 (apus)
    private float _timeOfDay = 0.36f; // pornim dimineata (~08:38), cu soarele urcand pe cer
    private Tween _timeTween = null!;
    private float _timeTweenRemaining;

    private bool _beaconEnabled = true;
    private Tween _beaconTween = null!;

    public override string Name => "teren";

    public override IEnumerable<string> ActionNames => new[]
    {
        JumpTimeAction,
        NewTerrainAction,
        ToggleBeaconAction
    };

    public override string Status
    {
        get
        {
            float hoursFloat = (_timeOfDay * 24.0f) % 24.0f;
            if (hoursFloat < 0.0f) hoursFloat += 24.0f;
            int hh = (int)hoursFloat;
            int mm = (int)((hoursFloat - hh) * 60.0f);
            string phase = GetDayPhaseLabel(_timeOfDay);
            return $"{hh:00}:{mm:00} ({phase}) | seed #{_seed}";
        }
    }

    protected override void Load(Input input)
    {
        // Camera incadreaza atat terenul, cat si arcul complet al soarelui de la rasarit la apus
        CameraPosition = new Vector3(0.0f, 8.8f, 16.5f);
        CameraTarget = new Vector3(0.0f, 0.6f, 0.0f);

        input.Bind(JumpTimeAction, Keys.Space);
        input.Bind(NewTerrainAction, Keys.G);
        input.Bind(ToggleBeaconAction, Keys.B);

        // Oprim rotirea automata a luminii punctiforme (felinarul ramane pe varful muntelui)
        Light.Orbiting = false;
        Light.Color = new Vector3(1.0f, 0.78f, 0.42f);

        // Materialul terenului: phong.vert + terrain.frag si 3 parametri reglabili
        _terrainMaterial = AddMaterial("teren", "phong.vert", "terrain.frag")
            .Param("uWaterLevel", -0.35f, 0.30f, _lastWaterLevel)
            .Param("uSnowHeight", 0.45f, 1.30f, 0.78f)
            .Param("uAmbientStrength", 0.05f, 0.60f, 0.25f);

        // Materialul obiectelor de pe teren (inclusiv lentila scalata neuniform)
        _propMaterial = AddMaterial("observator", "phong.vert", "prop_phong.frag")
            .Param("uKs", 0.0f, 1.0f, 0.75f)
            .Param("uShininess", 4.0f, 128.0f, 48.0f);

        // 1. Terenul 120 x 120 celule cu zgomot fBm si ComputeNormals
        _terrainMesh = BuildTerrainMesh(_lastWaterLevel);
        _terrainObj = AddObject("teren", _terrainMesh, _terrainMaterial);

        // 2. Soarele (sfera luminoasa care orbiteaza in jurul terenului odata cu lumina directionala)
        Mesh sunMesh = AddMesh(Shapes.Sphere(0.55f, 24, 16));
        _sunSphere = AddObject("soare", sunMesh, Basic);
        _sunSphere.ShowNormals = false;

        // 3. Obiect scalat neuniform (lentila de observator) -> testeaza uNormalMatrix
        Mesh sphereMesh = AddMesh(Shapes.Sphere(1.0f, 32, 16));
        Mesh cubeMesh = AddMesh(Shapes.Cube());

        _observatoryPillar = AddObject("piedestal", cubeMesh, _propMaterial);
        _observatoryPillar.Tint = new Color4(0.78f, 0.76f, 0.72f, 1.0f);

        _observatoryLens = AddObject("lentilă (scalată neuniform)", sphereMesh, _propMaterial);
        _observatoryLens.Tint = new Color4(0.88f, 0.62f, 0.28f, 1.0f);
        _observatoryLens.Transform.Scale = new Vector3(1.15f, 0.28f, 1.15f);

        // 4. Felinarul punctiform de langa observator (a doua sursa de lumina)
        Mesh bulbMesh = AddMesh(Shapes.Sphere(0.10f, 14, 10));
        _beaconBulb = AddObject("felinar", bulbMesh, Basic);
        _beaconBulb.ShowNormals = false;
        _beaconBulb.Tint = new Color4(1.0f, 0.82f, 0.40f, 1.0f);

        PlaceObservatoryOnHighestPeak();

        _timeTween = new Tween(new Vector3(_timeOfDay, 0, 0), new Vector3(_timeOfDay, 0, 0), 1.0f, Easing.EaseInOut);
        _beaconTween = new Tween(Vector3.One, Vector3.One, 0.6f, Easing.EaseInOut);

        ApplyLightingUniforms();
    }

    public override void Update(float dt, Input input)
    {
        base.Update(dt, input);

        // Tasta Space: tranzitie lina (Tween) cu +6 ore in ciclul zi-noapte
        if (input.WasPressed(JumpTimeAction))
        {
            float start = _timeOfDay;
            float target = start + 0.25f;
            _timeTween = new Tween(
                new Vector3(start, 0.0f, 0.0f),
                new Vector3(target, 0.0f, 0.0f),
                1.2f,
                Easing.EaseInOut);
            _timeTweenRemaining = 1.2f;
        }

        // Tasta G: genereaza un teren nou (seed nou + HeightField + ComputeNormals)
        if (input.WasPressed(NewTerrainAction))
        {
            _seed = unchecked(_seed * 1664525 + 1013904223) & 0x7FFFFF;
            if (_seed == 0) _seed = 1337;
            RebuildTerrain();
        }

        // Tasta B: porneste / opreste lin (Tween) felinarul punctiform
        if (input.WasPressed(ToggleBeaconAction))
        {
            _beaconEnabled = !_beaconEnabled;
            _beaconTween.GoTo(_beaconEnabled ? Vector3.One : Vector3.Zero, 0.6f);
        }

        // Actualizare nivel apa daca a fost modificat cu sagetile
        float currentWater = _terrainMaterial.Uniforms.Get<float>("uWaterLevel");
        if (MathF.Abs(currentWater - _lastWaterLevel) > 0.0005f)
        {
            _lastWaterLevel = currentWater;
            RebuildTerrain();
        }

        // Avansarea timpului folosind exclusiv dt (timpul de joc: P si [ ] functioneaza)
        if (_timeTweenRemaining > 0.0f)
        {
            _timeTween.Update(dt);
            _timeTweenRemaining -= dt;
            _timeOfDay = _timeTween.Value.X % 1.0f;
            if (_timeOfDay < 0.0f) _timeOfDay += 1.0f;
        }
        else
        {
            _timeOfDay = (_timeOfDay + dt / DayDurationSeconds) % 1.0f;
        }

        _beaconTween.Update(dt);

        _beaconBulb.Transform.Position = Light.Position;
        _beaconBulb.Visible = _beaconTween.Value.X > 0.02f;

        ApplyLightingUniforms();
    }

    private void RebuildTerrain()
    {
        Mesh updated = BuildTerrainMesh(_lastWaterLevel);
        _terrainMesh = ReplaceMesh(_terrainMesh, updated);
        PlaceObservatoryOnHighestPeak();
    }

    private Mesh BuildTerrainMesh(float waterLevel)
    {
        return AddMesh(Shapes.HeightField(TerrainSize, GridCells, (x, z) =>
        {
            float h = SampleTerrainHeight(x, z);
            return MathF.Max(h, waterLevel);
        }));
    }

    private void PlaceObservatoryOnHighestPeak()
    {
        float bestH = float.MinValue;
        float bestX = 0.0f;
        float bestZ = 0.0f;

        for (float z = -TerrainSize * 0.35f; z <= TerrainSize * 0.35f; z += 0.35f)
        {
            for (float x = -TerrainSize * 0.35f; x <= TerrainSize * 0.35f; x += 0.35f)
            {
                float h = MathF.Max(SampleTerrainHeight(x, z), _lastWaterLevel);
                if (h > bestH)
                {
                    bestH = h;
                    bestX = x;
                    bestZ = z;
                }
            }
        }

        _observatoryPillar.Transform.Position = new Vector3(bestX, bestH + 0.25f, bestZ);
        _observatoryPillar.Transform.Scale = new Vector3(0.45f, 0.55f, 0.45f);

        _observatoryLens.Transform.Position = new Vector3(bestX, bestH + 0.68f, bestZ);

        // Felinarul punctiform sta pe varf langa observator
        Light.Position = new Vector3(bestX + 0.55f, bestH + 0.42f, bestZ + 0.35f);
        _beaconBulb.Transform.Position = Light.Position;
    }

    private void ApplyLightingUniforms()
    {
        // 06:00 (0.25) -> 0 rad (Est, la orizont)
        // 12:00 (0.50) -> PI/2 rad (sus pe cer)
        // 18:00 (0.75) -> PI rad (Vest, la orizont)
        // 00:00 (0.00) -> -PI/2 rad (sub teren)
        float sunAngle = (_timeOfDay - 0.25f) * MathF.Tau;
        float sinEl = MathF.Sin(sunAngle);
        float cosEl = MathF.Cos(sunAngle);

        // Directia exacta catre soare; sfera soarelui se plaseaza pe aceeasi directie
        Vector3 sunDir = Vector3.Normalize(new Vector3(cosEl, sinEl, 0.22f));
        _sunSphere.Transform.Position = sunDir * SunOrbitRadius;

        // Cand soarele coboara sub orizont (sunDir.Y < 0), lumina lui scade lin la 0 (intuneric)
        float sunVisibility = Math.Clamp((sunDir.Y + 0.04f) / 0.18f, 0.0f, 1.0f);

        // Culoare calda (portocaliu-rosu) la rasarit/apus si alb-aurie la amiaza
        float horizonFactor = Math.Clamp(1.0f - MathF.Max(sunDir.Y, 0.0f) / 0.42f, 0.0f, 1.0f);
        Vector3 noonColor = new(1.00f, 0.97f, 0.90f);
        Vector3 horizonColor = new(1.00f, 0.42f, 0.14f);
        Vector3 activeSunColor = Vector3.Lerp(noonColor, horizonColor, horizonFactor);

        // Sfera soarelui isi schimba culoarea odata cu lumina si se ascunde cand e mult sub scena
        _sunSphere.Tint = new Color4(activeSunColor.X, activeSunColor.Y, activeSunColor.Z, 1.0f);
        _sunSphere.Visible = sunDir.Y > -0.18f;

        Vector3 sunColor = activeSunColor * sunVisibility;

        // Lumina ambientala a cerului scade puternic noaptea
        Vector3 nightSky = new(0.05f, 0.08f, 0.16f);
        Vector3 twilightSky = new(0.72f, 0.44f, 0.34f);
        Vector3 daySky = new(0.80f, 0.89f, 1.00f);
        Vector3 dayOrTwilight = Vector3.Lerp(daySky, twilightSky, horizonFactor * 0.75f);
        Vector3 skyAmbient = Vector3.Lerp(nightSky, dayOrTwilight, sunVisibility);

        // Noaptea felinarul punctiform de pe deal lumineaza mai vizibil imprejurimile
        float pointIntensity = _beaconTween.Value.X * MathHelper.Lerp(2.8f, 0.9f, sunVisibility);

        _terrainMaterial.Uniforms.Set("uSunDir", sunDir);
        _terrainMaterial.Uniforms.Set("uSunColor", sunColor);
        _terrainMaterial.Uniforms.Set("uSkyAmbient", skyAmbient);
        _terrainMaterial.Uniforms.Set("uPointIntensity", pointIntensity);

        _propMaterial.Uniforms.Set("uSunDir", sunDir);
        _propMaterial.Uniforms.Set("uSunColor", sunColor);
        _propMaterial.Uniforms.Set("uSkyAmbient", skyAmbient);
        _propMaterial.Uniforms.Set("uPointIntensity", pointIntensity);
    }

    // --- Zgomot fBm 2D in C# (ca in laboratorul 7) ------------------------------------------

    private float SampleTerrainHeight(float x, float z)
    {
        float n = Fbm(x, z);
        float shaped = n * 1.45f + 0.12f;
        if (shaped > 0.35f)
        {
            float extra = shaped - 0.35f;
            shaped += extra * extra * 0.65f;
        }
        return shaped;
    }

    private float Fbm(float x, float z)
    {
        float sum = 0.0f;
        float amplitude = 0.55f;
        float frequency = 0.25f;

        for (int octave = 0; octave < 6; octave++)
        {
            sum += amplitude * ValueNoise2D(x * frequency, z * frequency, _seed + octave * 1013);
            frequency *= 2.02f;
            amplitude *= 0.48f;
        }
        return sum;
    }

    private static float ValueNoise2D(float x, float z, int seed)
    {
        int ix = (int)MathF.Floor(x);
        int iz = (int)MathF.Floor(z);
        float fx = x - ix;
        float fz = z - iz;

        float ux = fx * fx * (3.0f - 2.0f * fx);
        float uz = fz * fz * (3.0f - 2.0f * fz);

        float v00 = Hash2D(ix, iz, seed);
        float v10 = Hash2D(ix + 1, iz, seed);
        float v01 = Hash2D(ix, iz + 1, seed);
        float v11 = Hash2D(ix + 1, iz + 1, seed);

        float nx0 = v00 + (v10 - v00) * ux;
        float nx1 = v01 + (v11 - v01) * ux;
        return nx0 + (nx1 - nx0) * uz;
    }

    private static float Hash2D(int x, int z, int seed)
    {
        uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1442695041);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h / (float)uint.MaxValue) * 2.0f - 1.0f;
    }

    private static string GetDayPhaseLabel(float t)
    {
        if (t < 0.22f || t >= 0.80f) return "noapte";
        if (t < 0.33f) return "răsărit";
        if (t < 0.68f) return "zi";
        return "apus";
    }

    public override IEnumerable<string> Describe()
    {
        foreach (string line in base.Describe()) yield return line;
        yield return $"Teren          : {GridCells}×{GridCells} celule, seed #{_seed}";
        yield return $"Ora simulată   : {Status}";
        yield return $"Nivel apă/zăp. : apă = {_lastWaterLevel:0.00}, zăpadă = {_terrainMaterial.Uniforms.Get<float>("uSnowHeight"):0.00}";
        yield return $"Felinar        : {(_beaconEnabled ? "pornit" : "oprit")} (tasta B)";
    }
}