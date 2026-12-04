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
        Vector4 color,
        byte containerMemberships,
        byte containerAssignment,
        int volume,
        string composition)
    {
        Id = id;
        Position = position;
        Velocity = velocity;
        Color = color;
        ContainerMemberships = containerMemberships;
        ContainerAssignment = containerAssignment;
        Volume = volume;
        Composition = composition;
    }

    internal int Id { get; }
    internal Vector2 Position { get; }
    internal Vector2 Velocity { get; }
    internal Vector4 Color { get; }
    internal byte ContainerMemberships { get; }
    internal byte ContainerAssignment { get; }
    internal int Volume { get; }
    internal string Composition { get; }
}

internal sealed partial class LiquidSimulation
{
    private int topSeededDropId;
    private float diagnosticTimer;
    private int lastOffscreenRemovedDropId;
    private Vector2 lastOffscreenRemovedPosition;
    private Vector2 lastOffscreenRemovedVelocity;
    private byte lastOffscreenRemovedMemberships;
    private byte lastOffscreenRemovedAssignment;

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
            + $"{invalidVolumeParticles} invalid).");
        SimulationProfiler.Report(count);
        diagnosticTimer %= 1f;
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
                dropColors[drop],
                containerMemberships[drop],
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

    internal bool TryGetLastOffscreenRemovedDropState(
        int id,
        out Vector2 position,
        out Vector2 velocity,
        out byte memberships,
        out byte owner)
    {
        if (lastOffscreenRemovedDropId == id)
        {
            position = lastOffscreenRemovedPosition;
            velocity = lastOffscreenRemovedVelocity;
            memberships = lastOffscreenRemovedMemberships;
            owner = lastOffscreenRemovedAssignment;
            return true;
        }

        position = Vector2.zero;
        velocity = Vector2.zero;
        memberships = 0;
        owner = 0;
        return false;
    }
}
#endif
