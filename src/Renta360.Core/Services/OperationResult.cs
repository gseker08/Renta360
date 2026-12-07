namespace Renta360.Core.Services;

public class OperationResult
{
    public List<string> Errors { get; } = new();
    public bool Succeeded => Errors.Count == 0;

    public static OperationResult Ok() => new();
    public static OperationResult Fail(params string[] errors)
    {
        var r = new OperationResult();
        r.Errors.AddRange(errors);
        return r;
    }
}
