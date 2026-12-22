using UnityEngine;
using UnityEngine.Rendering;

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

    [Header("Local Offsets")]
    [SerializeField] private bool useProfileDefaultOffsets = true;
    [SerializeField] private Vector3 dustLocalOffset = new Vector3(0f, 1.5f, 0f);
    [SerializeField] private Vector3 jamLocalOffset = new Vector3(1.8f, 1.35f, 0f);

    [Header("Optional Materials")]
    [SerializeField] private Material dustMaterial = null;
    [SerializeField] private Material smokeMaterial = null;
    [SerializeField] private Material sparkMaterial = null;

    private static Texture2D sharedDiscTex;
    private static Material sharedDustMat;
    private static Material sharedSmokeMat;
    private static Material sharedSparkMat;

    private ParticleSystem dustPs;
    private ParticleSystem jamSmokePs;
    private ParticleSystem jamSparksPs;
    private ParticleSystem overheatSmokePs;
    private CrusherNode crusherNode;
    private ConveyorNode conveyorNode;

    private void Awake()
    {
        if (targetEquipment == null)
            targetEquipment = GetComponent<EquipmentNode>();

        crusherNode = targetEquipment as CrusherNode;
        conveyorNode = targetEquipment as ConveyorNode;

        ResolveDefaultOffsets();
        BuildEmitters();
    }

    private void Update()
    {
        if (targetEquipment == null) return;

        float dustRate = 0f;
        if (targetEquipment.State == EquipmentState.Running)
        {
            if (profile == ParticleProfile.FeederOreDust)
                dustRate = 11f;
            else if (profile == ParticleProfile.CrusherOreDust)
                dustRate = Mathf.Lerp(16f, 44f, crusherNode != null ? Mathf.InverseLerp(25f, 100f, crusherNode.ChuteLevelPct) : 0f);
            else if (conveyorNode == null || conveyorNode.BeltSpeedMs > 0.1f)
                dustRate = 10f;
        }
        else if (targetEquipment.State == EquipmentState.Starting)
        {
            dustRate = 5f;
        }

        SetRate(dustPs, dustRate);

        if (profile == ParticleProfile.ConveyorDustAndJamSmoke)
        {
            bool jammed = conveyorNode != null && conveyorNode.IsJammed;
            SetRate(jamSmokePs, jammed ? 32f : 0f);
            SetRate(jamSparksPs, jammed ? 34f : 0f);
        }
        else if (profile == ParticleProfile.CrusherOreDust)
        {
            bool overheated = crusherNode != null && crusherNode.IsOverheated;
            SetRate(overheatSmokePs, overheated ? 28f : 0f);
        }
    }

    private void ResolveDefaultOffsets()
    {
        if (!useProfileDefaultOffsets) return;

        if (profile == ParticleProfile.FeederOreDust)
        {
            dustLocalOffset = new Vector3(0.85f, 1.65f, 0f);
        }
        else if (profile == ParticleProfile.CrusherOreDust)
        {
            dustLocalOffset = new Vector3(0f, 2.55f, 0f);
        }
        else
        {
            Transform beltEnd = transform.Find("BeltEnd");
            dustLocalOffset = beltEnd != null
                ? new Vector3(beltEnd.localPosition.x - 0.1f, 0.95f, beltEnd.localPosition.z)
                : new Vector3(2.7f, 0.95f, 0f);

            Transform jamNode = transform.Find("JamBlockage");
            jamLocalOffset = jamNode != null
                ? new Vector3(jamNode.localPosition.x, 1.05f, jamNode.localPosition.z)
                : new Vector3(1.8f, 1.05f, 0f);
        }
    }

    private void BuildEmitters()
    {
        EnsureFallbackMaterials();

        Transform oldRoot = transform.Find("EquipmentFX_Particles");
        if (oldRoot != null)
            Destroy(oldRoot.gameObject);

        GameObject root = new GameObject("EquipmentFX_Particles");
        root.transform.SetParent(transform, false);

        bool heavyDust = profile == ParticleProfile.CrusherOreDust;
        dustPs = CreateCloudEmitter(
            root.transform,
            "OreDustPlume",
            dustLocalOffset,
            dustMaterial != null ? dustMaterial : sharedDustMat,
            140,
            new Vector2(1.4f, 2.6f),
            heavyDust ? new Vector2(0.45f, 1.25f) : new Vector2(0.25f, 0.75f),
            heavyDust ? new Vector2(0.45f, 1.05f) : new Vector2(0.32f, 0.78f),
            new Color(0.68f, 0.59f, 0.48f, 0.24f),
            new Color(0.55f, 0.49f, 0.42f, 0.34f),
            -0.05f,
            heavyDust ? 34f : 26f,
            heavyDust ? 0.65f : 0.45f,
            1.65f,
            0.28f);

        if (profile == ParticleProfile.CrusherOreDust)
        {
            overheatSmokePs = CreateCloudEmitter(
                root.transform,
                "OverheatSmoke",
                dustLocalOffset,
                smokeMaterial != null ? smokeMaterial : sharedSmokeMat,
                140,
                new Vector2(2.0f, 3.4f),
                new Vector2(0.55f, 1.30f),
                new Vector2(0.55f, 1.20f),
                new Color(0.52f, 0.50f, 0.49f, 0.58f),
                new Color(0.68f, 0.66f, 0.65f, 0.42f),
                -0.14f,
                24f,
                0.45f,
                2.25f,
                0.40f);
        }
        else if (profile == ParticleProfile.ConveyorDustAndJamSmoke)
        {
            jamSmokePs = CreateCloudEmitter(
                root.transform,
                "JamFrictionSmoke",
                jamLocalOffset,
                smokeMaterial != null ? smokeMaterial : sharedSmokeMat,
                160,
                new Vector2(2.0f, 3.6f),
                new Vector2(0.65f, 1.45f),
                new Vector2(0.55f, 1.25f),
                new Color(0.45f, 0.43f, 0.42f, 0.62f),
                new Color(0.62f, 0.60f, 0.58f, 0.45f),
                -0.14f,
                22f,
                0.35f,
                2.35f,
                0.45f);

            jamSparksPs = CreateSparkEmitter(
                root.transform,
                jamLocalOffset,
                sparkMaterial != null ? sparkMaterial : sharedSparkMat);
        }
    }

    private static ParticleSystem CreateCloudEmitter(
        Transform parent,
        string name,
        Vector3 localPos,
        Material mat,
        int maxParticles,
        Vector2 lifetime,
        Vector2 speed,
        Vector2 size,
        Color colorA,
        Color colorB,
        float gravity,
        float coneAngle,
        float radius,
        float endSizeMult,
        float noiseStrength)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
        main.gravityModifier = gravity;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = coneAngle;
        shape.radius = radius;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.45f),
            new Keyframe(0.5f, 1.15f),
            new Keyframe(1f, endSizeMult)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.65f, 0.64f, 0.64f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = noiseStrength;
        noise.frequency = 0.65f;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sharedMaterial = mat;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        return ps;
    }

    private static ParticleSystem CreateSparkEmitter(Transform parent, Vector3 localPos, Material mat)
    {
        GameObject go = new GameObject("JamFrictionSparks");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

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
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.82f, 0.25f, 1f), new Color(1.0f, 0.42f, 0.08f, 1f));
        main.gravityModifier = 1.15f;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.28f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.65f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Stretch;
        psr.sharedMaterial = mat;
        psr.velocityScale = 0.06f;
        psr.lengthScale = 2.6f;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        return ps;
    }

    private static void SetRate(ParticleSystem ps, float rate)
    {
        if (ps == null) return;
        var emission = ps.emission;
        emission.rateOverTime = rate;

        if (rate > 0.01f)
        {
            if (!ps.isPlaying) ps.Play(false);
        }
        else if (ps.isPlaying)
        {
            ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private static void EnsureFallbackMaterials()
    {
        if (sharedDiscTex == null)
            sharedDiscTex = CreateSoftDiscTexture(64);

        if (sharedDustMat == null)
            sharedDustMat = CreateParticleMaterial("Runtime_URP_OreDust", sharedDiscTex, new Color(1f, 0.96f, 0.90f, 1f), false);

        if (sharedSmokeMat == null)
            sharedSmokeMat = CreateParticleMaterial("Runtime_URP_JamSmoke", sharedDiscTex, new Color(0.95f, 0.95f, 0.98f, 1f), false);

        if (sharedSparkMat == null)
            sharedSparkMat = CreateParticleMaterial("Runtime_URP_JamSparks", sharedDiscTex, new Color(3.8f, 1.75f, 0.45f, 1f), true);
    }

    private static Material CreateParticleMaterial(string name, Texture2D tex, Color color, bool additive)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader) { name = name };

        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", additive ? Color.white : color);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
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
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color);
        }

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        return mat;
    }

    private static Texture2D CreateSoftDiscTexture(int size)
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
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }
}
