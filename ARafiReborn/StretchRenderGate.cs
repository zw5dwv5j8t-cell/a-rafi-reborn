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
