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
