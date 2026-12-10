using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;

namespace RioCharts.Blazor;

/// <summary>
/// Whether the interactive charts of this circuit (or WebAssembly app) were prerendered. The render mode can't tell:
/// on the interactive side it reports Prerender = true also for <c>prerender: false</c>. So a chart being prerendered
/// leaves a flag in Blazor's persisted component state, and charts on the interactive side read it once per circuit.
/// One flag per circuit, not per chart: a circuit that mixes prerendered and other charts counts as prerendered.
/// </summary>
internal static class PrerenderFlag
{
    private const string Key = "RioCharts.Prerendered";

    // Per state instance (scoped: one per request, circuit or WebAssembly app).
    private static readonly ConditionalWeakTable<PersistentComponentState, HashSet<Type>> Registered = new();
    private static readonly ConditionalWeakTable<PersistentComponentState, StrongBox<bool>> Restored = new();

    /// <summary>While prerendering a chart that becomes interactive: persist the flag for its render mode.</summary>
    public static void MarkPrerendered(PersistentComponentState? state, IComponentRenderMode mode)
    {
        if (state is null)
        {
            return;
        }

        var modes = Registered.GetOrCreateValue(state);
        lock (modes)
        {
            if (!modes.Add(mode.GetType()))
            {
                return;
            }
        }

        state.RegisterOnPersisting(() =>
        {
            Persist(state);
            return Task.CompletedTask;
        }, mode);
    }

    /// <summary>On the interactive side: whether the charts were prerendered.</summary>
    public static bool WasPrerendered(PersistentComponentState? state) =>
        state is not null
        && Restored.GetValue(state, s => new StrongBox<bool>(Take(s))).Value;

    // A bool goes through System.Text.Json's built-in converter: nothing to trim away. Should the serializer refuse
    // anyway, the chart still works: at worst it is blank for a moment between the prerendered and the real drawing.
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "A bool needs no reflection.")]
    private static void Persist(PersistentComponentState state)
    {
        try
        {
            state.PersistAsJson(Key, true);
        }
        catch (Exception e) when (e is InvalidOperationException or NotSupportedException)
        {
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "A bool needs no reflection.")]
    private static bool Take(PersistentComponentState state)
    {
        try
        {
            return state.TryTakeFromJson<bool>(Key, out var flag) && flag;
        }
        catch (Exception e) when (e is InvalidOperationException or NotSupportedException or System.Text.Json.JsonException)
        {
            return true; // unknown: don't risk a blank render between the prerendered chart and the real one
        }
    }
}