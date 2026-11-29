#if LIQUID_TRANSFER_DEBUG_SUPPORT || LIQUID_TRANSFER_DIAGNOSTICS
using System;
using System.Text;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal readonly struct LiquidDropSnapshot
{
    internal LiquidDropSnapshot(
        int id,
        Vector2 position,
        Vector2 velocity,
        byte containerAssignment,
        int volume,
        string composition)
    {
        Id = id;
        Position = position;
        Velocity = velocity;
        ContainerAssignment = containerAssignment;
        Volume = volume;
        Composition = composition;
    }

    internal int Id { get; }
    internal Vector2 Position { get; }
    internal Vector2 Velocity { get; }
    internal byte ContainerAssignment { get; }
    internal int Volume { get; }
    internal string Composition { get; }
}

internal sealed partial class LiquidSimulation
{
    private int topSeededDropId;
    private float diagnosticTimer;
    private long assignmentCorrections;
    private int offscreenDeleted;
    private int offscreenDeletedThisInterval;
    private int offscreenUnitsDeletedThisInterval;
    private int offscreenSamplesThisInterval;
    private int mergedAggregatesThisInterval;
    private int splitAggregatesThisInterval;
    private int largestSplitBatchThisInterval;
    private float densitySwapDiagnosticsTimer;
    private int densitySwapScansSinceDiagnostic;
    private int densitySwapCandidatesSinceDiagnostic;
    private int densitySwapUnqualifiedSinceDiagnostic;
    private int densitySwapEligibleSinceDiagnostic;
    private int densitySwapOutsideContainerSinceDiagnostic;
    private int densitySwapNoHigherDensitySinceDiagnostic;
    private int densitySwapStartedSinceDiagnostic;
    private int densitySwapCompletedSinceDiagnostic;

    internal event Action<int, int, float> DensitySwapStarted;

    private int CountParticleUnits(
        out int singleParticles,
        out int aggregateParticles,
        out int invalidVolumeParticles)
    {
        var units = 0;
        singleParticles = 0;
        aggregateParticles = 0;
        invalidVolumeParticles = 0;
        for (var i = 0; i < count; i++)
        {
            var volume = dropVolumes[i];
            units += volume;
            if (volume == 1)
            {
                singleParticles++;
            }
            else if (volume > 1)
            {
                aggregateParticles++;
            }
            else
            {
                invalidVolumeParticles++;
            }
        }

        return units;
    }

    private void ReportSimulationDiagnostics(float deltaTime)
    {
        diagnosticTimer += deltaTime;
        if (diagnosticTimer < 1f)
        {
            return;
        }

        var particleUnits = CountParticleUnits(
            out var singleParticles,
            out var aggregateParticles,
            out var invalidVolumeParticles);
        DebugLog.Write(
            $"Simulation: particles={count}, tracked units={totalLiquidUnits}/{MaximumDrops}, "
            + $"particle units={particleUnits} ({singleParticles} singles, {aggregateParticles} aggregates, "
            + $"{invalidVolumeParticles} invalid), merged/split this interval="
            + $"{mergedAggregatesThisInterval}/{splitAggregatesThisInterval} "
            + $"(largest split batch={largestSplitBatchThisInterval}), "
            + $"off-screen deleted this interval={offscreenDeletedThisInterval} particles/"
            + $"{offscreenUnitsDeletedThisInterval} units (total={offscreenDeleted}), "
            + $"assignment corrections={assignmentCorrections}.");
        SimulationProfiler.Report(count);
        offscreenDeletedThisInterval = 0;
        offscreenUnitsDeletedThisInterval = 0;
        offscreenSamplesThisInterval = 0;
        mergedAggregatesThisInterval = 0;
        splitAggregatesThisInterval = 0;
        largestSplitBatchThisInterval = 0;
        diagnosticTimer %= 1f;
    }

    private void UpdateDensitySwapDiagnostics(float deltaTime)
    {
        if (!DebugLog.IsFileEnabled)
        {
            return;
        }

        densitySwapDiagnosticsTimer += deltaTime;
        if (densitySwapDiagnosticsTimer < 1f)
        {
            return;
        }

        densitySwapDiagnosticsTimer %= 1f;
        DebugLog.Write(
            $"Density swap diagnostics: drops={count}, collisionActiveDrops={activeDropCount}, "
            + $"activeSwapDrops={activeDensitySwapCount}, "
            + $"scans={densitySwapScansSinceDiagnostic}, candidates={densitySwapCandidatesSinceDiagnostic}, "
            + $"unqualified={densitySwapUnqualifiedSinceDiagnostic}, "
            + $"outsideContainer={densitySwapOutsideContainerSinceDiagnostic}, "
            + $"eligible={densitySwapEligibleSinceDiagnostic}, "
            + $"noHigherDensity={densitySwapNoHigherDensitySinceDiagnostic}, "
            + $"started={densitySwapStartedSinceDiagnostic}, "
            + $"completed={densitySwapCompletedSinceDiagnostic}.");
        densitySwapScansSinceDiagnostic = 0;
        densitySwapCandidatesSinceDiagnostic = 0;
        densitySwapUnqualifiedSinceDiagnostic = 0;
        densitySwapEligibleSinceDiagnostic = 0;
        densitySwapOutsideContainerSinceDiagnostic = 0;
        densitySwapNoHigherDensitySinceDiagnostic = 0;
        densitySwapStartedSinceDiagnostic = 0;
        densitySwapCompletedSinceDiagnostic = 0;
    }

    internal int GetInitialContainerDropCount(int containerIndex)
    {
        if ((uint)containerIndex >= initialContainerDropCounts.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }

        return initialContainerDropCounts[containerIndex];
    }

    internal LiquidDropSnapshot[] CaptureDropSnapshots()
    {
        var snapshots = new LiquidDropSnapshot[count];
        for (var drop = 0; drop < count; drop++)
        {
            var composition = new StringBuilder();
            for (var unit = dropUnitHeads[drop]; unit >= 0; unit = unitNext[unit])
            {
                for (var component = unitComponentHeads[unit];
                    component >= 0;
                    component = componentNext[component])
                {
                    if (composition.Length > 0)
                    {
                        composition.Append(", ");
                    }

                    composition.Append(liquidIds[componentTypeIndices[component]]);
                    composition.Append(':');
                    composition.Append(componentAmounts[component].ToString("F3"));
                }
            }

            snapshots[drop] = new LiquidDropSnapshot(
                dropIds[drop],
                positions[drop],
                velocities[drop],
                containerAssignments[drop],
                dropVolumes[drop],
                composition.ToString());
        }

        return snapshots;
    }

    internal bool SetDropKinematicsForDiagnostics(
        int id,
        Vector2 position,
        Vector2 velocity)
    {
        for (var drop = 0; drop < count; drop++)
        {
            if (dropIds[drop] != id)
            {
                continue;
            }

            positions[drop] = position;
            previousPositions[drop] = position;
            velocities[drop] = velocity;
            graphicsDirty = true;
            return true;
        }

        return false;
    }
}
#endif
