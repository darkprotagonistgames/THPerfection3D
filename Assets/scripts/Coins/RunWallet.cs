using System;
using UnityEngine;

/// <summary>Coins the player holds this run. Spent in the store; emptied when a run starts.</summary>
public static class RunWallet
{
    public static int Coins { get; private set; }

    public static void Add(int amount) => Coins += Math.Max(0, amount);

    /// <summary>Takes <paramref name="amount"/> coins. False, and nothing is taken, when there are too few.</summary>
    public static bool TrySpend(int amount)
    {
        if (amount < 0 || amount > Coins)
            return false;

        Coins -= amount;
        return true;
    }

    // Statics survive Play mode when domain reload is disabled.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset() => Coins = 0;
}
