namespace FinTech.BuildingBlocks.Results;

/// <summary>
/// Lets generic code (e.g. a pipeline behavior) build a failed <see cref="Result"/> or
/// <see cref="Result{TValue}"/> without knowing which one it has, and without reflection.
/// </summary>
public interface IFailureFactory<TSelf>
    where TSelf : IFailureFactory<TSelf>
{
    static abstract TSelf FromError(Error error);
}
