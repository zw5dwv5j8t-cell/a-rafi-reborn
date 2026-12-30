using System.Threading;

namespace ARafiReborn;

// Only the framework thread can consume its own frame, once, before expiry.
internal sealed class StretchRenderGate
{
    private int owner;
    private long opened;

    internal void Arm(int thread, long now)
    {
        opened=now;
        Volatile.Write(ref owner,thread);
    }

    internal void Cancel() => Volatile.Write(ref owner,0);

    internal bool Take(int thread, long now)
    {
        if (thread<=0 || Interlocked.CompareExchange(ref owner,0,thread)!=thread) return false;
        return now-opened is >=0 and <250;
    }
}

internal static class RenderLookup
{
    // ScanText returns live addresses even when the scanner searches a copy.
    internal static string Validate(int matches, nint target, nint moduleBase, long textOffset, int size)
    {
        if (matches==0) return "Render signature not found.";
        if (matches!=1) return $"Render signature ambiguous ({matches} matches).";
        if (target==0) return "Render call could not be resolved.";
        var start=moduleBase+textOffset;
        if (moduleBase<=0 || textOffset<0 || start<moduleBase || size<=0 || target<start || target-start>=size)
            return "Render target outside live game code.";
        return "";
    }
}
