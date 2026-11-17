using System.Reflection;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Core.Measurements;

/// <summary>
/// Resolves <see cref="IMeasurement"/> implementations by <see cref="MeasurementFunction"/>.
/// DI-friendly: pass all registered implementations in the constructor.
/// </summary>
public sealed class MeasurementRegistry
{
    private readonly Dictionary<MeasurementFunction, IMeasurement> _byFunction = new();

    public MeasurementRegistry(IEnumerable<IMeasurement> measurements)
    {
        ArgumentNullException.ThrowIfNull(measurements);
        foreach (var m in measurements)
        {
            if (_byFunction.ContainsKey(m.Function))
                throw new InvalidOperationException($"Duplicate measurement registered for {m.Function}.");
            _byFunction[m.Function] = m;
        }
    }

    /// <summary>Returns the measurement for <paramref name="function"/>; throws if none is registered.</summary>
    public IMeasurement Get(MeasurementFunction function) =>
        TryGet(function) ?? throw new KeyNotFoundException($"No IMeasurement registered for {function}.");

    /// <summary>Returns the measurement for <paramref name="function"/>, or null when it is engine-handled or missing.</summary>
    public IMeasurement? TryGet(MeasurementFunction function) =>
        _byFunction.TryGetValue(function, out var m) ? m : null;

    /// <summary>Functions that have a registered IMeasurement.</summary>
    public IReadOnlyCollection<MeasurementFunction> RegisteredFunctions => _byFunction.Keys;

    /// <summary>
    /// Creates a registry containing an instance of every non-abstract IMeasurement type in the Core assembly
    /// that has a public parameterless constructor.
    /// </summary>
    public static MeasurementRegistry CreateDefault()
    {
        var assembly = typeof(MeasurementRegistry).Assembly;
        var instances = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IMeasurement).IsAssignableFrom(t))
            .Where(t => t.GetConstructor(Type.EmptyTypes) is not null)
            .Select(t => (IMeasurement)Activator.CreateInstance(t)!)
            .ToList();

        return new MeasurementRegistry(instances);
    }
}
