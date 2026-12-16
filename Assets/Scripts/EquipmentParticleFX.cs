using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Spawns and controls URP-safe mineral dust plumes and conveyor jam friction smoke + sparks
/// driven deterministically by EquipmentNode / CrusherNode / ConveyorNode runtime states.
/// </summary>
public class EquipmentParticleFX : MonoBehaviour
{
    public enum ParticleProfile
    {
        FeederOreDust,
        CrusherOreDust,
        ConveyorDustAndJamSmoke
    }

    [Header("Equipment & Profile")]
    [SerializeField] private EquipmentNode targetEquipment;
    [SerializeField] private ParticleProfile profile = ParticleProfile.FeederOreDust;

    [Header("Local Emission Offsets")]
    [SerializeField] private bool useProfileDefaultOffsets = true;
    [SerializeField] private Vector3 dustLocalOffset = new Vector3(0f, 1.5f, 0f);
    [SerializeField] private Vector3 jamLocalOffset = new Vector3(1.8f, 1.35f, 0f);

    [Header("Optional URP Particle Materials (Auto-generated if unassigned)")]
    [SerializeField] private Material dustMaterial = null;
    [SerializeField] private Material smokeMaterial = null;
    [SerializeField] private Material sparkMaterial = null;

    private static Texture2D sharedSoftRadialTexture;
    private static Material sharedFallbackDustMat;
    private static Material sharedFallbackSmokeMat;
    private static Material sharedFallbackSparkMat;

    private ParticleSystem dustPs;
    private ParticleSystem jamSmokePs;
    private ParticleSystem jamSparksPs;

    private CrusherNode crusherNode;
    private ConveyorNode conveyorNode;

    private void Awake()
    {
        if (targetEquipment == null)
            targetEquipment = GetComponent<EquipmentNode>();

        crusherNode = targetEquipment as CrusherNode;
        conveyorNode = targetEquipment as ConveyorNode;

        ResolveDefaultOffsets();
        BuildRuntimeParticleSystems();
    }

    private void Update()
    {
        if (targetEquipment == null) return;

        UpdateDustEmission();
        UpdateJamEmission();
    }

    private void ResolveDefaultOffsets()
    {
        if (!useProfileDefaultOffsets) return;

        switch (profile)
        {
            case ParticleProfile.FeederOreDust:
                dustLocalOffset = new Vector3(0.85f, 1.65f, 0f);
                break;
            case ParticleProfile.CrusherOreDust:
                dustLocalOffset = new Vector3(0f, 2.55f, 0f);
                break;
            case ParticleProfile.ConveyorDustAndJamSmoke:
                Transform beltEnd = transform.Find("BeltEnd");
                dustLocalOffset = beltEnd != null
                    ? new Vector3(beltEnd.localPosition.x - 0.1f, 0.95f, beltEnd.localPosition.z)
                    : new Vector3(2.7f, 0.95f, 0f);

                Transform jamNode = transform.Find("JamBlockage");
                jamLocalOffset = jamNode != null
                    ? new Vector3(jamNode.localPosition.x, 1.05f, jamNode.localPosition.z)
                    : new Vector3(1.8f, 1.05f, 0f);
                break;
        }
    }

    private void BuildRuntimeParticleSystems()
    {
        EnsureFallbackMaterials();

        Material resolvedDustMat = dustMaterial != null ? dustMaterial : sharedFallbackDustMat;
        Material resolvedSmokeMat = smokeMaterial != null ? smokeMaterial : sharedFallbackSmokeMat;
        Material resolvedSparkMat = sparkMaterial != null ? sparkMaterial : sharedFallbackSparkMat;

        Transform existingRoot = transform.Find("EquipmentFX_Particles");
        if (existingRoot != null)
            Destroy(existingRoot.gameObject);

        GameObject root = new GameObject("EquipmentFX_Particles");
        root.transform.SetParent(transform, false);

        // 1. Mineral Ore Dust Plume (all three profiles)
        dustPs = CreateDustSystem(root.transform, resolvedDustMat);

        // 2. Conveyor Jam Friction Smoke + Sparks
        if (profile == ParticleProfile.ConveyorDustAndJamSmoke)
        {
            jamSmokePs = CreateJamSmokeSystem(root.transform, resolvedSmokeMat);
            jamSparksPs = CreateJamSparkSystem(root.transform, resolvedSparkMat);
        }
    }

    private ParticleSystem CreateDustSystem(Transform parent, Material mat)
    {
        GameObject go = new GameObject("OreDustPlume");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = dustLocalOffset;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 140;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        main.startSpeed = profile == ParticleProfile.CrusherOreDust
            ? new ParticleSystem.MinMaxCurve(0.45f, 1.25f)
            : new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
        main.startSize = profile == ParticleProfile.CrusherOreDust
            ? new ParticleSystem.MinMaxCurve(0.45f, 1.05f)
            : new ParticleSystem.MinMaxCurve(0.32f, 0.78f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.68f, 0.59f, 0.48f, 0.24f),
            new Color(0.55f, 0.49f, 0.42f, 0.34f));
        main.gravityModifier = -0.05f;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = profile == ParticleProfile.CrusherOreDust ? 34f : 26f;
        shape.radius = profile == ParticleProfile.CrusherOreDust ? 0.65f : 0.45f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.45f),
            new Keyframe(0.5f, 1.05f),
            new Keyframe(1f, 1.65f));
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.72f, 0.68f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.2f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = grad;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.28f;
        noise.frequency = 0.6f;

        ConfigureRenderer(go.GetComponent<ParticleSystemRenderer>(), mat, ParticleSystemRenderMode.Billboard);
        return ps;
    }

    private ParticleSystem CreateJamSmokeSystem(Transform parent, Material mat)
    {
        GameObject go = new GameObject("JamFrictionSmoke");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = jamLocalOffset;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.0f, 3.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.45f, 0.43f, 0.42f, 0.62f),
            new Color(0.62f, 0.60f, 0.58f, 0.45f));
        main.gravityModifier = -0.14f;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 22f;
        shape.radius = 0.35f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.4f),
            new Keyframe(0.45f, 1.25f),
            new Keyframe(1f, 2.35f));
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(0.85f, 0.82f, 0.80f), 0f), new GradientColorKey(new Color(0.45f, 0.45f, 0.48f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.18f), new GradientAlphaKey(0.6f, 0.65f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = grad;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.45f;
        noise.frequency = 0.7f;

        ConfigureRenderer(go.GetComponent<ParticleSystemRenderer>(), mat, ParticleSystemRenderMode.Billboard);
        return ps;
    }

    private ParticleSystem CreateJamSparkSystem(Transform parent, Material mat)
    {
        GameObject go = new GameObject("JamFrictionSparks");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = jamLocalOffset;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.82f, 0.25f, 1.0f),
            new Color(1.0f, 0.42f, 0.08f, 1.0f));
        main.gravityModifier = 1.15f;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.28f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.65f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = grad;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        ConfigureRenderer(psr, mat, ParticleSystemRenderMode.Stretch);
        psr.velocityScale = 0.06f;
        psr.lengthScale = 2.6f;

        return ps;
    }

    private void UpdateDustEmission()
    {
        if (dustPs == null) return;

        float rate = 0f;
        if (targetEquipment.State == EquipmentState.Running)
        {
            switch (profile)
            {
                case ParticleProfile.FeederOreDust:
                    rate = 11f;
                    break;
                case ParticleProfile.CrusherOreDust:
                    float overload = crusherNode != null
                        ? Mathf.InverseLerp(25f, 100f, crusherNode.ChuteLevelPct)
                        : 0f;
                    rate = Mathf.Lerp(16f, 44f, overload);
                    break;
                case ParticleProfile.ConveyorDustAndJamSmoke:
                    bool moving = conveyorNode == null || conveyorNode.BeltSpeedMs > 0.1f;
                    rate = moving ? 10f : 0f;
                    break;
            }
        }
        else if (targetEquipment.State == EquipmentState.Starting)
        {
            rate = 5f;
        }

        ApplyEmissionRate(dustPs, rate);
    }

    private void UpdateJamEmission()
    {
        if (profile != ParticleProfile.ConveyorDustAndJamSmoke) return;

        bool jammed = conveyorNode != null && conveyorNode.IsJammed;
        ApplyEmissionRate(jamSmokePs, jammed ? 32f : 0f);
        ApplyEmissionRate(jamSparksPs, jammed ? 34f : 0f);
    }

    private static void ApplyEmissionRate(ParticleSystem ps, float rate)
    {
        if (ps == null) return;

        var emission = ps.emission;
        emission.rateOverTime = rate;

        if (rate > 0.01f)
        {
            if (!ps.isPlaying)
                ps.Play(false);
        }
        else if (ps.isPlaying)
        {
            ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private static void ConfigureRenderer(ParticleSystemRenderer psr, Material mat, ParticleSystemRenderMode mode)
    {
        if (psr == null) return;
        psr.renderMode = mode;
        psr.sharedMaterial = mat;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
    }

    private static void EnsureFallbackMaterials()
    {
        if (sharedSoftRadialTexture == null)
            sharedSoftRadialTexture = CreateSoftRadialTexture(64);

        if (sharedFallbackDustMat == null)
            sharedFallbackDustMat = CreateUrpParticleMaterial(
                "Runtime_URP_OreDust",
                sharedSoftRadialTexture,
                new Color(1f, 0.96f, 0.90f, 1f),
                additive: false);

        if (sharedFallbackSmokeMat == null)
            sharedFallbackSmokeMat = CreateUrpParticleMaterial(
                "Runtime_URP_JamSmoke",
                sharedSoftRadialTexture,
                new Color(0.95f, 0.95f, 0.98f, 1f),
                additive: false);

        if (sharedFallbackSparkMat == null)
            sharedFallbackSparkMat = CreateUrpParticleMaterial(
                "Runtime_URP_JamSparks",
                sharedSoftRadialTexture,
                new Color(3.8f, 1.75f, 0.45f, 1f),
                additive: true);
    }

    private static Material CreateUrpParticleMaterial(string matName, Texture2D tex, Color baseColor, bool additive)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");

        Material mat = new Material(shader) { name = matName };
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", additive ? Color.white : baseColor);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f); // 0=Alpha, 2=Additive
        if (mat.HasProperty("_BlendOp")) mat.SetFloat("_BlendOp", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f);

        if (additive)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", baseColor);
        }

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        return mat;
    }

    private static Texture2D CreateSoftRadialTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Runtime_SoftParticleDisc",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float half = (size - 1) * 0.5f;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - dist);
                alpha = alpha * alpha * (3f - 2f * alpha); // smoothstep falloff
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }
}
