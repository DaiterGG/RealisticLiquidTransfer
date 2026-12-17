using System;
using System.Reflection;
using UnityEngine;

namespace ContainerPushDiagnostics
{
    internal static class Runner
    {
        private static int Main(string[] args)
        {
            if (args.Length != 1)
            {
                Console.Error.WriteLine("Usage: ContainerPushDiagnostics.exe <mod-dll>");
                return 2;
            }

            try
            {
                var assembly = Assembly.LoadFrom(args[0]);
                var movementType = assembly.GetType(
                    "RealisticLiquidTransfer.ContainerMovementSystem",
                    throwOnError: true);
                var advanceMethod = movementType.GetMethod(
                    "TryAdvance",
                    BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (advanceMethod == null)
                {
                    throw new InvalidOperationException(
                        "ContainerMovementSystem.TryAdvance was not found.");
                }

                var movedA = 0f;
                var movedB = 10f;
                var movedC = 20f;
                var receiver = 30f;
                var receiverStart = receiver;
                const float bodyRadius = 2f;

                var start = new Vector2(movedA, 0f);
                var target = new Vector2(20f, 0f);
                var final = (Vector2)advanceMethod.Invoke(
                    null,
                    new object[]
                    {
                        start,
                        target,
                        1f,
                        new Func<Vector2, bool>(candidate =>
                        {
                            if (candidate.x + bodyRadius >= receiver)
                            {
                                return false;
                            }

                            if (candidate.x + bodyRadius >= movedB)
                            {
                                movedB = candidate.x + bodyRadius + 2f;
                            }
                            if (movedB + bodyRadius >= movedC)
                            {
                                movedC = movedB + bodyRadius + 2f;
                            }

                            movedA = candidate.x;
                            return candidate.x + bodyRadius < receiver
                                && movedC + bodyRadius < receiver;
                        })
                    });

                if (receiver != receiverStart)
                {
                    throw new InvalidOperationException(
                        "The receiver was pushed.");
                }

                if (final.x <= start.x)
                {
                    throw new InvalidOperationException(
                        "The first glowfruit did not move.");
                }

                if (movedB <= 10f)
                {
                    throw new InvalidOperationException(
                        "The second glowfruit was not pushed.");
                }

                if (movedC <= 20f)
                {
                    throw new InvalidOperationException(
                        "The third glowfruit was not pushed.");
                }

                Console.WriteLine(
                    $"Glowfruit push test passed: A={movedA:F1}, B={movedB:F1}, "
                    + $"C={movedC:F1}, receiver={receiver:F1}.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }
    }
}
