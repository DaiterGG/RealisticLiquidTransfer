using System;
using System.Collections.Generic;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed class LiquidTransferAudioController
{
    private const float MinimumFillAudioSpeed = 0f;
    private const float MaximumFillAudioSpeed = 1000f;
    private const float DefaultMaximumFillAudioSpeed = 100f;
    private const float FillAudioWindowDuration = 1f;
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

    private readonly struct FillRateSample
    {
        internal FillRateSample(int containerIndex, float time, float amount)
        {
            ContainerIndex = containerIndex;
            Time = time;
            Amount = amount;
        }

        internal int ContainerIndex { get; }
        internal float Time { get; }
        internal float Amount { get; }
    }

    private readonly WaterContainerItem receivingContainer;
    private readonly WaterContainerItem sourceContainer;
    private readonly float[] capacities;
    private readonly float[] lastContainerInflowTotals = new float[2];
    private readonly float[] fillRateWindowAmounts = new float[2];
    private readonly List<FillRateSample> fillRateSamples = new();
    private readonly AudioSource impactAudioSource;
    private readonly AudioSource fillAudioSource;
    private readonly AudioLowPassFilter fillAudioLowPassFilter;
    private readonly AudioClip fillAudioClip;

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
    private bool containerImpactContact;
    private bool funnelImpactContact;

    internal LiquidTransferAudioController(
        RectTransform parent,
        WaterContainerItem receivingContainer,
        WaterContainerItem sourceContainer,
        float receivingCapacity,
        float sourceCapacity)
    {
        this.receivingContainer = receivingContainer;
        this.sourceContainer = sourceContainer;
        capacities = new[] { receivingCapacity, sourceCapacity };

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

    internal void InitializeInflow(float[] inflowTotals)
    {
        Array.Copy(inflowTotals, lastContainerInflowTotals,
            Mathf.Min(inflowTotals.Length, lastContainerInflowTotals.Length));
        fillRateSamples.Clear();
        Array.Clear(fillRateWindowAmounts, 0, fillRateWindowAmounts.Length);
    }

    internal void UpdateFill(float currentTime, float[] inflowTotals, float[] liquidAmounts)
    {
        for (var containerIndex = 0;
            containerIndex < fillRateWindowAmounts.Length;
            containerIndex++)
        {
            var enteredAmount = inflowTotals[containerIndex]
                - lastContainerInflowTotals[containerIndex];
            if (enteredAmount > 0.001f)
            {
                fillRateSamples.Add(
                    new FillRateSample(containerIndex, currentTime, enteredAmount));
                fillRateWindowAmounts[containerIndex] += enteredAmount;
            }
        }

        var cutoffTime = currentTime - FillAudioWindowDuration;
        while (fillRateSamples.Count > 0 && fillRateSamples[0].Time < cutoffTime)
        {
            var sample = fillRateSamples[0];
            fillRateWindowAmounts[sample.ContainerIndex] -= sample.Amount;
            fillRateSamples.RemoveAt(0);
        }

        for (var containerIndex = 0;
            containerIndex < fillRateWindowAmounts.Length;
            containerIndex++)
        {
            fillRateWindowAmounts[containerIndex] =
                Mathf.Max(0f, fillRateWindowAmounts[containerIndex]);
        }

        Array.Copy(inflowTotals, lastContainerInflowTotals,
            Mathf.Min(inflowTotals.Length, lastContainerInflowTotals.Length));

        if (!fillAudioSource || !fillAudioClip)
        {
            return;
        }

        var volume = Mathf.Max(
            GetFillAudioVolume(0, liquidAmounts),
            GetFillAudioVolume(1, liquidAmounts));
        fillAudioSource.volume = volume;
        if (volume > 0f)
        {
            if (!fillAudioSource.isPlaying)
            {
                fillAudioSource.Play();
            }

            var effectProgress = GetFillAudioEffectProgress(liquidAmounts);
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

    private float GetFillAudioEffectProgress(float[] liquidAmounts)
    {
        var loudestContainer = -1;
        var loudestVolume = 0f;
        for (var containerIndex = 0;
            containerIndex < fillRateWindowAmounts.Length;
            containerIndex++)
        {
            var containerVolume = GetFillAudioVolume(containerIndex, liquidAmounts);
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

    private float GetFillAudioVolume(int containerIndex, float[] liquidAmounts)
    {
        if (fillRateWindowAmounts[containerIndex] <= minimumFillAudioSpeed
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
            fillRateWindowAmounts[containerIndex]);
        return Mathf.Clamp01(speedMultiplier * fillAudioVolumeMultiplier)
            * fullnessMultiplier;
    }

    private bool IsMiniBarrelContainer(int containerIndex)
    {
        var container = containerIndex == 0
            ? receivingContainer
            : sourceContainer;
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
            containerImpactMasterVolumeMultiplier,
            containerImpactPitchVariation,
            forceWeak,
            impactAudioSource);
    }
}
