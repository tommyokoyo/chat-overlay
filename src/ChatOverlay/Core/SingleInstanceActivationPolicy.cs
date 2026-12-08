using System.IO;

namespace ChatOverlay.Core;

internal static class SingleInstanceActivationPolicy
{
    public static bool IsSameApplicationInstance(string? expectedExecutable, string? candidateExecutable, int expectedSession, int candidateSession)
    {
        if (string.IsNullOrWhiteSpace(expectedExecutable)
            || string.IsNullOrWhiteSpace(candidateExecutable)
            || expectedSession != candidateSession)
            return false;

        try
        {
            return string.Equals(Path.GetFullPath(expectedExecutable), Path.GetFullPath(candidateExecutable), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}
