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
    private bool simulationFrozen;
    private bool containerAssignmentColoringEnabled;

    private static readonly Vector4[] ContainerAssignmentColors =
    {
        new Vector4(0f, 0f, 1f, 1f),
        new Vector4(1f, 0f, 0f, 1f),
        new Vector4(0f, 1f, 0f, 1f)
    };
    private static readonly Vector4 BothContainersAssignmentColor =
        new Vector4(1f, 1f, 0f, 1f);

    internal void SetContainerAssignmentColoringEnabled(bool enabled)
    {
        if (containerAssignmentColoringEnabled == enabled)
        {
            return;
        }

        containerAssignmentColoringEnabled = enabled;
        for (var drop = 0; drop < count; drop++)
        {
            dropColors[drop] = GetDropColor(drop);
        }

        UpdateSurfaceShaderMode();
    }

    internal void SetSimulationFrozen(bool frozen)
    {
        simulationFrozen = frozen;
        if (frozen)
        {
            simulationTime = 0f;
            Array.Clear(velocities, 0, velocities.Length);
        }

        DebugLog.Write($"Liquid simulation {(frozen ? "frozen" : "unfrozen")}.");
    }

    partial void ConfigureDebugForMinigame(bool frozen)
    {
        SetSimulationFrozen(frozen);
    }

    partial void ApplyDebugDropColor(int drop, ref Vector4 color)
    {
        if (!containerAssignmentColoringEnabled)
        {
            return;
        }

        if (containers.Length == 2
            && containerMemberships[drop] == BothContainerMemberships)
        {
            color = BothContainersAssignmentColor;
            return;
        }

        var assignment = GetContainerAssignment(containerMemberships[drop]);
        color = assignment < ContainerAssignmentColors.Length
            ? ContainerAssignmentColors[assignment]
            : ContainerAssignmentColors[0];
    }

    partial void RefreshDebugDropColor(int drop)
    {
        if (containerAssignmentColoringEnabled)
        {
            dropColors[drop] = GetDropColor(drop);
        }
    }

    partial void ApplyDebugSurfaceShaderOverride(ref bool enabled)
    {
        if (containerAssignmentColoringEnabled)
        {
            enabled = false;
        }
    }

    partial void ReportDebugSimulation(float deltaTime)
    {
        if (topSeededDropId != 0 && DebugLog.IsFileEnabled)
        {
            for (var i = 0; i < count; i++)
            {
                if (dropIds[i] == topSeededDropId)
                {
                    var position = positions[i];
                    DebugLog.Write(
                        $"Tracked top seeded drop: id={topSeededDropId}, "
                        + $"container={GetContainerAssignment(containerMemberships[i])}, "
                        + $"position=({position.x:F2},{position.y:F2}), "
                        + $"radius={dropRadii[i]:F2}.");
                    break;
                }
            }
        }

        ReportSimulationDiagnostics(deltaTime);
    }

    partial void RecordDebugOffscreenRemoval(
        int id,
        Vector2 position,
        Vector2 velocity,
        byte memberships,
        byte owner)
    {
        lastOffscreenRemovedDropId = id;
        lastOffscreenRemovedPosition = position;
        lastOffscreenRemovedVelocity = velocity;
        lastOffscreenRemovedMemberships = memberships;
        lastOffscreenRemovedAssignment = owner;
    }

    partial void HandleDebugFrozenTick(ref bool shouldReturn)
    {
        if (!simulationFrozen)
        {
            return;
        }

        simulationTime = 0f;
        if (graphicsDirty && !headless)
        {
            UpdateGraphics();
        }

        if (!headless)
        {
            UpdateBubbleGraphics();
        }

        shouldReturn = true;
    }

    partial void LogSimulationInitialized()
    {
        DebugLog.Write(
            $"Simulation initialized: seeded "
            + $"{GetContainerDropCount(0)} receiver and {GetContainerDropCount(1)} source drops; "
            + $"drop radius={dropRadius:F1}, screen bounds=({minimumScreenX:F1},{minimumScreenY:F1})"
            + $"-({maximumScreenX:F1},{maximumScreenY:F1}).");
    }

    partial void LogSurfaceShaderMode()
    {
        DebugLog.Write(
            $"Liquid surface shader {(surfaceShaderEnabled ? "enabled" : "disabled")}; "
            + $"individual drop rendering {(surfaceShaderEnabled ? "disabled" : "enabled")}.");
    }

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
                GetContainerAssignment(containerMemberships[drop]),
                dropVolumes[drop],
                composition.ToString());
        }

        return snapshots;
    }

    internal float GetDropDensityForDiagnostics(int id)
    {
        for (var drop = 0; drop < count; drop++)
        {
            if (dropIds[drop] == id)
            {
                return GetDropDensity(drop);
            }
        }

        throw new InvalidOperationException($"Could not find diagnostic drop id {id}.");
    }

    internal float GetDropRadiusForDiagnostics(int id)
    {
        for (var drop = 0; drop < count; drop++)
        {
            if (dropIds[drop] == id)
            {
                return dropRadii[drop];
            }
        }

        throw new InvalidOperationException($"Could not find diagnostic drop id {id}.");
    }

    internal int GetDensitySwapCancellationCountForDiagnostics()
    {
        return densitySwapCancellationCount;
    }

    internal int GetDensitySwapCollisionCountForDiagnostics()
    {
        return densitySwapCollisionCount;
    }

    internal bool TryGetDensitySwapDiagnostics(
        int id,
        out bool active,
        out int partnerId,
        out float progress,
        out float speed,
        out Vector2 visualPosition)
    {
        for (var drop = 0; drop < count; drop++)
        {
            if (dropIds[drop] != id)
            {
                continue;
            }

            active = IsDensitySwapActive(drop);
            partnerId = 0;
            if (active)
            {
                var path = densitySwapPaths[drop];
                for (var other = 0; other < count; other++)
                {
                    if (other == drop || !IsDensitySwapActive(other))
                    {
                        continue;
                    }

                    var otherPath = densitySwapPaths[other];
                    if (otherPath.x == path.z
                        && otherPath.y == path.w
                        && otherPath.z == path.x
                        && otherPath.w == path.y)
                    {
                        partnerId = dropIds[other];
                        break;
                    }
                }
            }

            progress = active ? densitySwapProgress[drop] : 0f;
            speed = active ? densitySwapSpeeds[drop] : 0f;
            visualPosition = GetDensitySwapVisualPosition(drop);
            return true;
        }

        active = false;
        partnerId = 0;
        progress = 0f;
        speed = 0f;
        visualPosition = Vector2.zero;
        return false;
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

    internal bool TryTeleportDropThroughOpeningForDiagnostics(
        int id,
        int containerIndex,
        Vector2 position)
    {
        if ((uint)containerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }

        for (var drop = 0; drop < count; drop++)
        {
            if (dropIds[drop] != id)
            {
                continue;
            }

            var start = positions[drop];
            var startingMemberships = containerMemberships[drop];
            var movement = position - start;
            if (!containers[containerIndex].TryGetOpeningCrossing(
                    start,
                    position,
                    out _,
                    out var insideDirection))
            {
                return false;
            }

            positions[drop] = position;
            previousPositions[drop] = position;
            UpdateMembershipForOpeningCrossing(
                drop,
                containerIndex,
                movement,
                insideDirection);
            ReconcileDropAssignment(drop, startingMemberships);
            graphicsDirty = true;
            return true;
        }

        return false;
    }

    internal bool SwapDropLiquidsForDiagnostics(int firstId, int secondId)
    {
        var firstDrop = -1;
        var secondDrop = -1;
        for (var drop = 0; drop < count; drop++)
        {
            if (dropIds[drop] == firstId)
            {
                firstDrop = drop;
            }
            else if (dropIds[drop] == secondId)
            {
                secondDrop = drop;
            }
        }

        if (firstDrop < 0 || secondDrop < 0)
        {
            return false;
        }

        if (dropVolumes[firstDrop] != dropVolumes[secondDrop]
            || GetContainerAssignment(containerMemberships[firstDrop])
                != GetContainerAssignment(containerMemberships[secondDrop])
            || IsDensitySwapActive(firstDrop)
            || IsDensitySwapActive(secondDrop))
        {
            throw new InvalidOperationException(
                "Diagnostic liquid swaps require equal-volume, co-owned, inactive drops.");
        }

        (dropUnitHeads[firstDrop], dropUnitHeads[secondDrop]) =
            (dropUnitHeads[secondDrop], dropUnitHeads[firstDrop]);
        (dropUnitTails[firstDrop], dropUnitTails[secondDrop]) =
            (dropUnitTails[secondDrop], dropUnitTails[firstDrop]);
        dropDensityCacheValid[firstDrop] = false;
        dropDensityCacheValid[secondDrop] = false;
        dropColors[firstDrop] = GetDropColor(firstDrop);
        dropColors[secondDrop] = GetDropColor(secondDrop);
        graphicsDirty = true;
        return true;
    }

    internal int SeedDropOutsideForDiagnostics(
        Vector2 position,
        Vector2 velocity,
        int volume = 1)
    {
        if (GetContainerMemberships(position) != 0
            || GetContainerAssignment(position, dropRadius) != 0)
        {
            throw new ArgumentException(
                "A diagnostic outside drop must start outside every container.",
                nameof(position));
        }

        var previousCount = count;
        AddDrop(position, velocity, containerAssignment: 0, volume: volume);
        if (count == previousCount)
        {
            throw new InvalidOperationException("Could not seed the diagnostic outside drop.");
        }

        return dropIds[previousCount];
    }

    internal bool SetDropMembershipsForDiagnostics(int id, byte memberships)
    {
        var validMembershipMask = (1 << containers.Length) - 1;
        if ((memberships & ~validMembershipMask) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(memberships));
        }

        for (var drop = 0; drop < count; drop++)
        {
            if (dropIds[drop] != id)
            {
                continue;
            }

            var previousAssignment = GetContainerAssignment(containerMemberships[drop]);
            var newAssignment = GetContainerAssignment(memberships);
            if (previousAssignment != newAssignment)
            {
                Array.Clear(liquidTypeDeltaBuffer, 0, liquidTypeDeltaBuffer.Length);
                var liquidAmount = AccumulateLiquidTypeAmounts(
                    dropUnitHeads[drop],
                    dropVolumes[drop],
                    liquidTypeDeltaBuffer,
                    0);

                if (previousAssignment > 0)
                {
                    containerAmountState.Update(
                        previousAssignment - 1,
                        -dropVolumes[drop],
                        -liquidAmount,
                        liquidTypeDeltaBuffer,
                        -1f);
                }

                if (newAssignment > 0)
                {
                    containerAmountState.Update(
                        newAssignment - 1,
                        dropVolumes[drop],
                        liquidAmount,
                        liquidTypeDeltaBuffer,
                        1f);
                }
            }

            containerMemberships[drop] = memberships;
            RefreshDebugDropColor(drop);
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
