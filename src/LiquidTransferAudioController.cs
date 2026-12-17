using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed class LiquidTransferAudioController
{
    private const float MinimumFillAudioSpeed = 0f;
    private const float MaximumFillAudioSpeed = 1000f;
    private const float DefaultMaximumFillAudioSpeed = 100f;
    private const float SplashCollisionSpeedThreshold = 400f;
    private const float SplashPlaybackChance = 0.01f;
    private const int MaxConcurrentSplashSounds = 1;
    private const int SplashAudioClipCount = 8;
    private const string SplashAudioAddressPrefix = "Liquid.Splash";
    private const int FruitAudioClipCount = 3;
    private const string FruitAudioAddressPrefix = "Liquid.Fruit";
    private const float FillAudioFadeStartFillPercent = 0.95f;
    private const float FillAudioEffectStartFillPercent = 0f;
    private const float DefaultFillAudioSpeedAtFull = 0.5f;
    private const float MinimumFillAudioSpeedAtFull = 0.1f;
    private const float MaximumFillAudioSpeedAtFull = 1f;
    private const float DefaultFillAudioLowPassCutoff = 22000f;
    private const float DefaultFillAudioLowPassCutoffAtFull = 1200f;
    private const float MinimumFillAudioLowPassCutoff = 10f;
    private const float MaximumFillAudioLowPassCutoff = 22000f;
    private const string FillAudioAddress = "Liquid.DrippingLoop";

    private const float MinimumContainerImpactThreshold = 1f;
    private const float MaximumContainerImpactThreshold = 1500f;
    private const float DefaultContainerImpactThreshold = 900f;
    private const float DefaultContainerImpactPitchVariation = 10f;
    private const string ContainerImpactThresholdPref =
        "realliquidtransfer.containerimpactthreshold";
    private const string ContainerImpactWeakVolumeMultiplierPref =
        "realliquidtransfer.containerimpactweakvolumemultiplier";
    private const string ContainerImpactStrongVolumeMultiplierPref =
        "realliquidtransfer.containerimpactstrongvolumemultiplier";
    private const string ContainerImpactStrongMinimumVolumePref =
        "realliquidtransfer.containerimpactstrongminimumvolume";
    private const string ContainerImpactFullVolumeVelocityPref =
        "realliquidtransfer.containerimpactfullvolumevelocity";
    private const string ContainerImpactMasterVolumeMultiplierPref =
        "realliquidtransfer.containerimpactmastervolumemultiplier";
    private const string ContainerImpactPitchVariationPref =
        "realliquidtransfer.containerimpactpitchvariation";
    private const string MinimumFillAudioSpeedPref =
        "realliquidtransfer.minimumfillaudiospeed";
    private const string MaximumFillAudioSpeedPref =
        "realliquidtransfer.maximumfillaudiospeed";
    private const string FillAudioVolumeMultiplierPref =
        "realliquidtransfer.fillaudiovolumemultiplier";
    private const string FillAudioSpeedAtFullPref =
        "realliquidtransfer.fillaudiospeedatfull";
    private const string FillAudioLowPassCutoffAtFullPref =
        "realliquidtransfer.fillaudiolowpasscutoffatfull";

    private readonly WaterContainerItem receivingContainer;
    private readonly WaterContainerItem sourceContainer;
    private readonly float[] capacities;
    private readonly RectTransform parent;
    private readonly System.Random fruitAudioRandom = new System.Random();
    private readonly int[] fruitAudioClipOrder = new int[FruitAudioClipCount];
    private int nextFruitAudioClipIndex = FruitAudioClipCount;
    private readonly AudioSource impactAudioSource;
    private readonly AudioSource fillAudioSource;
    private AudioSource fruitAudioSource;
    private readonly AudioLowPassFilter fillAudioLowPassFilter;
    private readonly AudioClip fillAudioClip;
    private readonly AudioSource[] splashAudioSources =
        new AudioSource[MaxConcurrentSplashSounds];

    private float liquidSoundsVolume = 1f;
    private float containerCollisionSoundsVolume = 1f;
    private float containerImpactThreshold;
    private float containerImpactPitchVariation;
    private float containerImpactWeakVolumeMultiplier;
    private float containerImpactStrongVolumeMultiplier;
    private float containerImpactStrongMinimumVolume;
    private float containerImpactFullVolumeVelocity;
    private float containerImpactMasterVolumeMultiplier;
    private float minimumFillAudioSpeed;
    private float maximumFillAudioSpeed;
    private float fillAudioVolumeMultiplier;
    private float fillAudioSpeedAtFull;
    private float fillAudioLowPassCutoffAtFull;
    private bool warnedMissingSplashAudio;
    private bool warnedMissingFruitAudio;
    private bool containerImpactContact;
    private bool funnelImpactContact;

    internal LiquidTransferAudioController(
        RectTransform parent,
        WaterContainerItem receivingContainer,
        WaterContainerItem sourceContainer,
        float receivingCapacity,
        float sourceCapacity,
        float thirdCapacity = 0f)
        : this(
            parent,
            receivingContainer,
            sourceContainer,
            thirdCapacity > 0f
                ? new[] { receivingCapacity, sourceCapacity, thirdCapacity }
                : new[] { receivingCapacity, sourceCapacity })
    {
    }

    internal LiquidTransferAudioController(
        RectTransform parent,
        WaterContainerItem receivingContainer,
        WaterContainerItem sourceContainer,
        float[] containerCapacities)
    {
        if (containerCapacities == null || containerCapacities.Length < 2)
        {
            throw new System.ArgumentException(
                "Liquid-transfer audio requires at least two container capacities.",
                nameof(containerCapacities));
        }

        this.parent = parent;
        this.receivingContainer = receivingContainer;
        this.sourceContainer = sourceContainer;
        capacities = (float[])containerCapacities.Clone();

        impactAudioSource = parent.gameObject.AddComponent<AudioSource>();
        impactAudioSource.playOnAwake = false;
        impactAudioSource.loop = false;
        impactAudioSource.spatialBlend = 0f;
        impactAudioSource.volume = 1f;
        impactAudioSource.dopplerLevel = 0f;

        var fillAudioObject = new GameObject("LiquidFillAudioSource");
        fillAudioObject.transform.SetParent(parent, false);
        fillAudioSource = fillAudioObject.AddComponent<AudioSource>();
        fillAudioSource.playOnAwake = false;
        fillAudioSource.loop = true;
        fillAudioSource.spatialBlend = 0f;
        fillAudioSource.volume = 0f;
        fillAudioSource.dopplerLevel = 0f;
        fillAudioLowPassFilter = fillAudioObject.AddComponent<AudioLowPassFilter>();
        fillAudioLowPassFilter.cutoffFrequency = DefaultFillAudioLowPassCutoff;
        if (LiquidShaderAssets.TryGetAudioClip(FillAudioAddress, out fillAudioClip))
        {
            fillAudioSource.clip = fillAudioClip;
        }

        LoadSettings();
    }

    private void LoadSettings()
    {
        containerImpactThreshold = Mathf.Clamp(
            PlayerPrefs.GetFloat(ContainerImpactThresholdPref, DefaultContainerImpactThreshold),
            MinimumContainerImpactThreshold,
            MaximumContainerImpactThreshold);
        containerImpactPitchVariation = Mathf.Clamp(
            PlayerPrefs.GetFloat(ContainerImpactPitchVariationPref, DefaultContainerImpactPitchVariation),
            0f,
            50f);
        containerImpactWeakVolumeMultiplier = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                ContainerImpactWeakVolumeMultiplierPref,
                ContainerImpactAudioCatalog.DefaultWeakVolumeMultiplier),
            0f,
            2f);
        containerImpactStrongVolumeMultiplier = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                ContainerImpactStrongVolumeMultiplierPref,
                ContainerImpactAudioCatalog.DefaultStrongVolumeMultiplier),
            0f,
            2f);
        containerImpactStrongMinimumVolume = Mathf.Clamp01(
            PlayerPrefs.GetFloat(
                ContainerImpactStrongMinimumVolumePref,
                ContainerImpactAudioCatalog.DefaultStrongMinimumVolume));
        containerImpactFullVolumeVelocity = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                ContainerImpactFullVolumeVelocityPref,
                ContainerImpactAudioCatalog.DefaultFullVolumeVelocity),
            containerImpactThreshold + 1f,
            ContainerImpactAudioCatalog.MaximumFullVolumeVelocity);
        containerImpactMasterVolumeMultiplier = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                ContainerImpactMasterVolumeMultiplierPref,
                ContainerImpactAudioCatalog.DefaultMasterVolumeMultiplier),
            0f,
            2f);
        minimumFillAudioSpeed = Mathf.Clamp(
            PlayerPrefs.GetFloat(MinimumFillAudioSpeedPref, MinimumFillAudioSpeed),
            MinimumFillAudioSpeed,
            MaximumFillAudioSpeed - 1f);
        maximumFillAudioSpeed = Mathf.Clamp(
            PlayerPrefs.GetFloat(MaximumFillAudioSpeedPref, DefaultMaximumFillAudioSpeed),
            minimumFillAudioSpeed + 1f,
            MaximumFillAudioSpeed);
        fillAudioVolumeMultiplier = Mathf.Clamp(
            PlayerPrefs.GetFloat(FillAudioVolumeMultiplierPref, 1f),
            0f,
            2f);
        fillAudioSpeedAtFull = Mathf.Clamp(
            PlayerPrefs.GetFloat(FillAudioSpeedAtFullPref, DefaultFillAudioSpeedAtFull),
            MinimumFillAudioSpeedAtFull,
            MaximumFillAudioSpeedAtFull);
        fillAudioLowPassCutoffAtFull = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                FillAudioLowPassCutoffAtFullPref,
                DefaultFillAudioLowPassCutoffAtFull),
            MinimumFillAudioLowPassCutoff,
            MaximumFillAudioLowPassCutoff);
    }

    internal void SetSoundVolumes(float liquidVolume, float collisionVolume)
    {
        liquidSoundsVolume = Mathf.Clamp01(liquidVolume);
        containerCollisionSoundsVolume = Mathf.Clamp01(collisionVolume);
    }

    internal void PlayFruitTriggerSound()
    {
        if (liquidSoundsVolume <= 0f || (fruitAudioSource && fruitAudioSource.isPlaying))
        {
            return;
        }

        if (nextFruitAudioClipIndex >= fruitAudioClipOrder.Length)
        {
            ShuffleFruitAudioClipOrder();
        }

        var addressName = FruitAudioAddressPrefix
            + fruitAudioClipOrder[nextFruitAudioClipIndex];
        if (!LiquidShaderAssets.TryGetAudioClip(addressName, out var clip))
        {
            if (!warnedMissingFruitAudio)
            {
                warnedMissingFruitAudio = true;
                Debug.LogWarning(
                    $"[RealisticLiquidTransfer] Fruit trigger audio '{addressName}' "
                    + "is missing from the asset bundle.");
            }

            return;
        }

        nextFruitAudioClipIndex++;
        fruitAudioSource = GetOrCreateFruitAudioSource();
        fruitAudioSource.clip = clip;
        fruitAudioSource.volume = liquidSoundsVolume;
        fruitAudioSource.Play();
    }

    private AudioSource GetOrCreateFruitAudioSource()
    {
        if (fruitAudioSource)
        {
            return fruitAudioSource;
        }

        var fruitAudioObject = new GameObject("FruitTriggerAudioSource");
        fruitAudioObject.transform.SetParent(parent, false);
        fruitAudioSource = fruitAudioObject.AddComponent<AudioSource>();
        fruitAudioSource.playOnAwake = false;
        fruitAudioSource.loop = false;
        fruitAudioSource.spatialBlend = 0f;
        fruitAudioSource.volume = 1f;
        fruitAudioSource.dopplerLevel = 0f;
        return fruitAudioSource;
    }

    private void ShuffleFruitAudioClipOrder()
    {
        for (var index = 0; index < fruitAudioClipOrder.Length; index++)
        {
            fruitAudioClipOrder[index] = index + 1;
        }

        for (var index = fruitAudioClipOrder.Length - 1; index > 0; index--)
        {
            var swapIndex = fruitAudioRandom.Next(index + 1);
            var clipIndex = fruitAudioClipOrder[index];
            fruitAudioClipOrder[index] = fruitAudioClipOrder[swapIndex];
            fruitAudioClipOrder[swapIndex] = clipIndex;
        }

        nextFruitAudioClipIndex = 0;
    }

    internal void UpdateFill(float[] inflowAmounts, float[] liquidAmounts)
    {
        if (!fillAudioSource || !fillAudioClip)
        {
            return;
        }

        var volume = Mathf.Max(
            GetFillAudioVolume(0, inflowAmounts, liquidAmounts),
            GetFillAudioVolume(1, inflowAmounts, liquidAmounts))
            * liquidSoundsVolume;
        fillAudioSource.volume = volume;
        if (volume > 0f)
        {
            if (!fillAudioSource.isPlaying)
            {
                fillAudioSource.Play();
            }

            var effectProgress = GetFillAudioEffectProgress(inflowAmounts, liquidAmounts);
            fillAudioSource.pitch = Mathf.Lerp(1f, fillAudioSpeedAtFull, effectProgress);
            fillAudioLowPassFilter.cutoffFrequency = Mathf.Lerp(
                DefaultFillAudioLowPassCutoff,
                fillAudioLowPassCutoffAtFull,
                effectProgress);
        }
        else if (fillAudioSource.isPlaying)
        {
            fillAudioSource.Stop();
            fillAudioSource.pitch = 1f;
            fillAudioLowPassFilter.cutoffFrequency = DefaultFillAudioLowPassCutoff;
        }
    }

    internal void PlaySplashOnDropCollision(float impactSpeed)
    {
        if (liquidSoundsVolume <= 0f
            || impactSpeed < SplashCollisionSpeedThreshold
            || UnityEngine.Random.value >= SplashPlaybackChance)
        {
            return;
        }

        AudioSource availableSource = null;
        for (var index = 0; index < MaxConcurrentSplashSounds; index++)
        {
            var source = splashAudioSources[index];
            if (source && source.isPlaying)
            {
                continue;
            }

            if (!source)
            {
                var sourceObject = new GameObject($"LiquidSplashAudioSource{index + 1}");
                sourceObject.transform.SetParent(parent, false);
                source = sourceObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                splashAudioSources[index] = source;
            }

            availableSource = source;
            break;
        }

        if (!availableSource)
        {
            return;
        }

        var clipIndex = UnityEngine.Random.Range(1, SplashAudioClipCount + 1);
        var addressName = SplashAudioAddressPrefix + clipIndex;
        if (!LiquidShaderAssets.TryGetAudioClip(addressName, out var clip))
        {
            if (!warnedMissingSplashAudio)
            {
                warnedMissingSplashAudio = true;
                Debug.LogWarning(
                    $"[RealisticLiquidTransfer] Splash audio '{addressName}' is missing from the asset bundle.");
            }

            return;
        }

        var volume = Mathf.Clamp01(impactSpeed / (SplashCollisionSpeedThreshold * 2f))
            * liquidSoundsVolume;
        availableSource.clip = clip;
        availableSource.volume = volume;
        availableSource.Play();
    }

    private float GetFillAudioEffectProgress(float[] inflowAmounts, float[] liquidAmounts)
    {
        var loudestContainer = -1;
        var loudestVolume = 0f;
        for (var containerIndex = 0;
            containerIndex < inflowAmounts.Length;
            containerIndex++)
        {
            var containerVolume = GetFillAudioVolume(
                containerIndex,
                inflowAmounts,
                liquidAmounts);
            if (containerVolume > loudestVolume)
            {
                loudestContainer = containerIndex;
                loudestVolume = containerVolume;
            }
        }

        if (loudestContainer < 0)
        {
            return 0f;
        }

        var fullness = capacities[loudestContainer] > 0f
            ? liquidAmounts[loudestContainer] / capacities[loudestContainer]
            : 0f;
        return Mathf.InverseLerp(FillAudioEffectStartFillPercent, 1f, fullness);
    }

    private float GetFillAudioVolume(
        int containerIndex,
        float[] inflowAmounts,
        float[] liquidAmounts)
    {
        if (inflowAmounts[containerIndex] <= minimumFillAudioSpeed
            || IsMiniBarrelContainer(containerIndex))
        {
            return 0f;
        }

        if (capacities[containerIndex] <= 0f)
        {
            return 0f;
        }

        var fullness = Mathf.Clamp01(
            liquidAmounts[containerIndex] / capacities[containerIndex]);
        var fullnessMultiplier = 1f - Mathf.InverseLerp(
            FillAudioFadeStartFillPercent,
            1f,
            fullness);
        var fullVolumeSpeed = Mathf.Max(
            maximumFillAudioSpeed,
            minimumFillAudioSpeed + 1f);
        var speedMultiplier = Mathf.InverseLerp(
            minimumFillAudioSpeed,
            fullVolumeSpeed,
            inflowAmounts[containerIndex]);
        return Mathf.Clamp01(speedMultiplier * fillAudioVolumeMultiplier)
            * fullnessMultiplier;
    }

    private bool IsMiniBarrelContainer(int containerIndex)
    {
        var container = containerIndex == 0
            ? receivingContainer
            : containerIndex == 1
                ? sourceContainer
                : null;
        return container
            && container.TryGetComponent<Item>(out var item)
            && string.Equals(
                item.id,
                "minibarrel",
                System.StringComparison.OrdinalIgnoreCase);
    }

    internal void ResetContainerImpactContact()
    {
        containerImpactContact = false;
    }

    internal void ResetFunnelImpactContact()
    {
        funnelImpactContact = false;
    }

    internal void PlayContainerImpact(
        ContainerMaterial movingMaterial,
        ContainerMaterial otherMaterial,
        bool movingIsSyringe,
        bool otherIsSyringe,
        float velocity)
    {
        if (containerImpactContact)
        {
            return;
        }

        containerImpactContact = true;
        TryPlayContainerImpact(movingMaterial, otherMaterial, velocity, movingIsSyringe);
        TryPlayContainerImpact(otherMaterial, movingMaterial, velocity, otherIsSyringe);
    }

    internal void PlayFunnelImpact(
        ContainerMaterial movingMaterial,
        float velocity,
        bool movingIsSyringe)
    {
        if (funnelImpactContact)
        {
            return;
        }

        funnelImpactContact = true;
        var funnelMaterial = ContainerMaterialCatalog.GetMaterial(FunnelItem.Id);
        TryPlayContainerImpact(movingMaterial, funnelMaterial, velocity, movingIsSyringe);
        TryPlayContainerImpact(funnelMaterial, movingMaterial, velocity, false);
    }

    private void TryPlayContainerImpact(
        ContainerMaterial material,
        ContainerMaterial otherMaterial,
        float velocity,
        bool forceWeak)
    {
        if (impactAudioSource.isPlaying)
        {
            return;
        }

        if (containerCollisionSoundsVolume <= 0f)
        {
            return;
        }

        if (material == ContainerMaterial.Unknown)
        {
            DebugLog.Write(
                $"Container impact ignored: unknown material, velocity={velocity:F1}px/s.");
            return;
        }

        if (otherMaterial == ContainerMaterial.Cardboard
            && material != ContainerMaterial.Cardboard)
        {
            DebugLog.Write(
                $"Container impact sound suppressed: cardboard muted material={material}, "
                + $"velocity={velocity:F1}px/s.");
            return;
        }

        ContainerImpactAudioCatalog.TryPlay(
            material,
            velocity,
            containerImpactThreshold,
            containerImpactWeakVolumeMultiplier,
            containerImpactStrongVolumeMultiplier,
            containerImpactStrongMinimumVolume,
            containerImpactFullVolumeVelocity,
            containerImpactMasterVolumeMultiplier * containerCollisionSoundsVolume,
            containerImpactPitchVariation,
            forceWeak,
            impactAudioSource);
    }
}
